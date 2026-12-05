namespace AdlIran.Application.Abstractions;

public record StoredPrivateFile(string StoredName);

/// <summary>
/// ذخیره‌سازی فایل‌های حساس (تصاویر کارت ملی و چهره) خارج از پوشهٔ عمومی سایت.
/// </summary>
public interface IPrivateFileStorage
{
    Task<StoredPrivateFile> SaveAsync(Stream content, string fileName, CancellationToken cancellationToken = default);

    bool Exists(string? storedName);

    Stream? OpenRead(string? storedName);

    string ContentTypeOf(string? storedName);

    void Delete(string? storedName);
}
