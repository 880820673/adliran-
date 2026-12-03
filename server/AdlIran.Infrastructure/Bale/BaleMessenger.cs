using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AdlIran.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AdlIran.Infrastructure.Bale;

public class BaleMessenger(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<BaleMessenger> logger) : IBaleMessenger
{
    private readonly string? _token = configuration["Bale:Token"];
    private readonly string _apiBase = (configuration["Bale:ApiBase"] ?? "https://tapi.bale.ai").TrimEnd('/');

    public bool IsEnabled => !string.IsNullOrWhiteSpace(_token);

    public bool AllowDemoCodes =>
        !bool.TryParse(configuration["Bale:AllowDemoCodes"], out var allow) || allow;

    public string? BotUsername
    {
        get
        {
            var value = configuration["Bale:BotUsername"]?.Trim();
            return string.IsNullOrWhiteSpace(value) ? null : value.TrimStart('@');
        }
    }

    public async Task<bool> SendMessageAsync(
        string chatId,
        string text,
        CancellationToken cancellationToken = default,
        string? replyMarkupJson = null)
    {
        if (!IsEnabled || string.IsNullOrWhiteSpace(chatId) || string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        try
        {
            var client = httpClientFactory.CreateClient("bale");
            var url = $"{_apiBase}/bot{_token}/sendMessage";

            var payload = new Dictionary<string, object?>
            {
                ["chat_id"] = chatId,
                ["text"] = text
            };

            if (!string.IsNullOrWhiteSpace(replyMarkupJson))
            {
                using var markup = JsonDocument.Parse(replyMarkupJson);
                payload["reply_markup"] = markup.RootElement.Clone();
            }

            using var response = await client.PostAsJsonAsync(url, payload, cancellationToken);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Bale sendMessage failed with HTTP {Status}: {Body}", (int)response.StatusCode, body);
                return false;
            }

            using var document = JsonDocument.Parse(body);
            var ok = document.RootElement.TryGetProperty("ok", out var okProperty)
                     && okProperty.ValueKind == JsonValueKind.True;

            if (!ok)
            {
                var description = document.RootElement.TryGetProperty("description", out var descriptionProperty)
                    ? descriptionProperty.GetString()
                    : body;
                logger.LogWarning("Bale sendMessage rejected: {Description}", description);
            }

            return ok;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Bale sendMessage threw an exception.");
            return false;
        }
    }

    public Task<bool> SendContactRequestAsync(string chatId, string text, CancellationToken cancellationToken = default)
    {
        const string markup =
            "{\"keyboard\":[[{\"text\":\"ارسال شمارهٔ من\",\"request_contact\":true}]],\"resize_keyboard\":true,\"one_time_keyboard\":true}";

        return SendMessageAsync(chatId, text, cancellationToken, markup);
    }

    public Task<bool> SendWebAppButtonAsync(
        string chatId,
        string text,
        string buttonText,
        string url,
        CancellationToken cancellationToken = default)
    {
        var markup = JsonSerializer.Serialize(new
        {
            inline_keyboard = new[]
            {
                new[]
                {
                    new { text = buttonText, web_app = new { url } }
                }
            }
        });

        return SendMessageAsync(chatId, text, cancellationToken, markup);
    }

    public bool TryValidateWebAppData(string initData, out long baleUserId)
    {
        baleUserId = 0;

        if (!IsEnabled || string.IsNullOrWhiteSpace(initData))
        {
            return false;
        }

        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in initData.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = part.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var key = Uri.UnescapeDataString(part[..separator]);
            var value = Uri.UnescapeDataString(part[(separator + 1)..]);
            fields[key] = value;
        }

        if (!fields.TryGetValue("hash", out var hash)
            || !fields.TryGetValue("user", out var userJson)
            || !fields.TryGetValue("auth_date", out var authDateValue)
            || !long.TryParse(authDateValue, out var authDate))
        {
            return false;
        }

        var authAge = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(authDate);
        if (authAge > TimeSpan.FromHours(1) || authAge < TimeSpan.FromMinutes(-5))
        {
            return false;
        }

        var dataCheckString = string.Join(
            '\n',
            fields
                .Where(pair => !string.Equals(pair.Key, "hash", StringComparison.Ordinal))
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => $"{pair.Key}={pair.Value}"));

        using var tokenHmac = new HMACSHA256(Encoding.UTF8.GetBytes(_token!));
        var secretKey = tokenHmac.ComputeHash(Encoding.UTF8.GetBytes("WebAppData"));

        using var dataHmac = new HMACSHA256(secretKey);
        var computedHash = Convert.ToHexString(dataHmac.ComputeHash(Encoding.UTF8.GetBytes(dataCheckString)));

        var expectedBytes = Encoding.ASCII.GetBytes(computedHash);
        var actualBytes = Encoding.ASCII.GetBytes(hash.ToUpperInvariant());
        if (!CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(userJson);
            if (!document.RootElement.TryGetProperty("id", out var idProperty)
                || !idProperty.TryGetInt64(out var id)
                || id <= 0)
            {
                return false;
            }

            baleUserId = id;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
