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

    public static AppException Forbidden() => new(403);

    public static AppException NotFound() => new(404);
}
