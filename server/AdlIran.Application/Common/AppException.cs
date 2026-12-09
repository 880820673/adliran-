namespace AdlIran.Application.Common;

/// <summary>
/// Carries an HTTP-independent failure from the application layer to the presentation layer.
/// </summary>
public class AppException(int statusCode, string? message = null) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public static class AppErrors
{
    public static AppException BadRequest(string message) => new(400, message);

    public static AppException Unauthorized(string message) => new(401, message);

    public static AppException Forbidden(string? message = null) => new(403, message ?? "دسترسی به این مورد مجاز نیست.");

    public static AppException NotFound(string? message = null) => new(404, message ?? "مورد درخواستی یافت نشد.");
}
