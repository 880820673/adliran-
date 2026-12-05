using AdlIran.Application.Abstractions;

namespace AdlIran.Infrastructure.Storage;

public class PrivateFileStorage : IPrivateFileStorage
{
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png"];

    private readonly string _root;

    public PrivateFileStorage(string root)
    {
        _root = root;
        Directory.CreateDirectory(_root);
    }

    public async Task<StoredPrivateFile> SaveAsync(Stream content, string fileName, CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            extension = ".jpg";
        }

        var storedName = $"{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(_root, storedName);

        await using (var stream = File.Create(path))
        {
            await content.CopyToAsync(stream, cancellationToken);
        }

        return new StoredPrivateFile(storedName);
    }

    public bool Exists(string? storedName) =>
        !string.IsNullOrWhiteSpace(storedName) && File.Exists(PathFor(storedName));

    public Stream? OpenRead(string? storedName)
    {
        if (string.IsNullOrWhiteSpace(storedName))
        {
            return null;
        }

        var path = PathFor(storedName);
        return File.Exists(path) ? File.OpenRead(path) : null;
    }

    public string ContentTypeOf(string? storedName) =>
        Path.GetExtension(storedName ?? string.Empty).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            _ => "image/jpeg"
        };

    public void Delete(string? storedName)
    {
        if (string.IsNullOrWhiteSpace(storedName))
        {
            return;
        }

        var path = PathFor(storedName);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private string PathFor(string storedName)
    {
        var name = Path.GetFileName(storedName);
        if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(name), "N", out _))
        {
            return Path.Combine(_root, "__invalid__");
        }

        return Path.Combine(_root, name);
    }
}
