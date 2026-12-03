namespace AdlIran.Application.Abstractions;

public interface IBaleMessenger
{
    bool IsEnabled { get; }

    bool AllowDemoCodes { get; }

    string? BotUsername { get; }

    Task<bool> SendMessageAsync(
        string chatId,
        string text,
        CancellationToken cancellationToken = default,
        string? replyMarkupJson = null);

    Task<bool> SendContactRequestAsync(string chatId, string text, CancellationToken cancellationToken = default);
}
