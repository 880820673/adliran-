using AdlIran.Application.Abstractions;

namespace AdlIran.Infrastructure.Storage;

public class LocalFileStorage : IFileStorage
{
    private readonly string _uploadsRoot;

    public LocalFileStorage(string uploadsRoot)
    {
        _uploadsRoot = uploadsRoot;
        Directory.CreateDirectory(_uploadsRoot);
    }

    public async Task<StoredFile> SaveAsync(Stream content, string fileName, CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var storedName = $"{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(_uploadsRoot, storedName);

        await using (var stream = File.Create(path))
        {
            await content.CopyToAsync(stream, cancellationToken);
        }

        return new StoredFile(storedName, $"/uploads/{storedName}");
    }

    public Stream? OpenRead(string? storedName)
    {
        if (string.IsNullOrWhiteSpace(storedName))
        {
            return null;
        }

        var name = Path.GetFileName(storedName);
        if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(name), "N", out _))
        {
            return null;
        }

        var path = Path.Combine(_uploadsRoot, name);
        return File.Exists(path) ? File.OpenRead(path) : null;
    }
}
