namespace AdlIran.Application.Abstractions;

public record StoredFile(string StoredName, string Url);

public interface IFileStorage
{
    /// <summary>
    /// Persists the stream and returns the stored name and its public URL.
    /// </summary>
    Task<StoredFile> SaveAsync(Stream content, string fileName, CancellationToken cancellationToken = default);

    /// <summary>Opens a previously stored file for reading, or null when it does not exist.</summary>
    Stream? OpenRead(string? storedName);
}
