using System.Text.Json.Serialization;

namespace AdlIran.Application.Contracts;

public record BaleStatusDto(
    bool Enabled,
    bool Linked,
    DateTime? LinkedAt,
    string? BotUsername);

public record BaleLinkCodeDto(
    string Code,
    string? DeepLink,
    string? BotUsername,
    int ExpiresIn);

public record BaleStartResultDto(
    string Mode,
    string? Code,
    string? DeepLink,
    int ExpiresIn,
    string Message,
    string? BotUsername);

public sealed class BaleUpdateDto
{
    [JsonPropertyName("update_id")]
    public long UpdateId { get; set; }

    [JsonPropertyName("message")]
    public BaleMessageDto? Message { get; set; }
}

public sealed class BaleMessageDto
{
    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("chat")]
    public BaleChatDto? Chat { get; set; }

    [JsonPropertyName("from")]
    public BaleUserDto? From { get; set; }

    [JsonPropertyName("contact")]
    public BaleContactDto? Contact { get; set; }
}

public sealed class BaleContactDto
{
    [JsonPropertyName("phone_number")]
    public string? PhoneNumber { get; set; }

    [JsonPropertyName("user_id")]
    public long? UserId { get; set; }

    [JsonPropertyName("first_name")]
    public string? FirstName { get; set; }
}

public sealed class BaleChatDto
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }
}

public sealed class BaleUserDto
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("first_name")]
    public string? FirstName { get; set; }

    [JsonPropertyName("last_name")]
    public string? LastName { get; set; }
}
