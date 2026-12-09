using AdlIran.Application.Common;

namespace AdlIran.Api.Middleware;

public class AppExceptionMiddleware(RequestDelegate next, ILogger<AppExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (AppException exception)
        {
            if (context.Response.HasStarted)
            {
                throw;
            }

            logger.LogWarning("Request rejected: {Method} {Path} → {Status} {Message}", context.Request.Method,
                context.Request.Path, exception.StatusCode, exception.Message);

            context.Response.Clear();
            context.Response.StatusCode = exception.StatusCode;

            if (!string.IsNullOrWhiteSpace(exception.Message))
            {
                await context.Response.WriteAsJsonAsync(new { message = exception.Message });
            }
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unhandled exception while processing {Method} {Path}",
                context.Request.Method, context.Request.Path);
            throw;
        }
    }
}
