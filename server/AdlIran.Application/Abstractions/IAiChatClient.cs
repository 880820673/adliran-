namespace AdlIran.Application.Abstractions;

public record AiChatMessage(string Role, string Content);

public interface IAiChatClient
{
    bool IsEnabled { get; }

    Task<string?> CompleteAsync(
        IReadOnlyList<AiChatMessage> messages,
        CancellationToken cancellationToken = default);
}
