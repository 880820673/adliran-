namespace AdlIran.Application.Abstractions;

public record AiChatMessage(string Role, string Content);

public record AiAttachment(string FileName, string ContentType, byte[] Content);

public record AiTokenUsage(int PromptTokens, int CompletionTokens, int TotalTokens);

public record AiCompletionResult(string Text, AiTokenUsage? Usage, string? Model = null);

public interface IAiChatClient
{
    bool IsEnabled { get; }

    Task<AiCompletionResult?> CompleteAsync(
        IReadOnlyList<AiChatMessage> messages,
        CancellationToken cancellationToken = default);

    Task<AiCompletionResult?> CompleteWithAttachmentsAsync(
        IReadOnlyList<AiChatMessage> messages,
        IReadOnlyList<AiAttachment> attachments,
        int maxTokens,
        CancellationToken cancellationToken = default);
}
