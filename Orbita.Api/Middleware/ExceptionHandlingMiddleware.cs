using Orbita.Api.Factories;
using Orbita.Application.Abstractions;
using Orbita.Application.Exceptions;
using System.Text.Json;

namespace Orbita.Api.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext httpContext)
    {
        try
        {
            await _next(httpContext);
        }
        catch (Exception ex) when (IsAbortedRequest(httpContext, ex))
        {
            HandleAbortedRequest(httpContext);
        }
        catch (TaskBoardBusyException ex)
        {
            // The UnitOfWork has already rolled back before this exception reaches the HTTP boundary.
            _logger.LogWarning("Task board busy on {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
            if (httpContext.Response.HasStarted) throw;
            await WriteExceptionAsync(httpContext, ex);
        }
        catch (Exception ex)
        {
            LogUnhandledException(httpContext, ex);
            // A started response cannot be replaced with a JSON error. Preserve the original exception.
            if (httpContext.Response.HasStarted) throw;
            await WriteExceptionAsync(httpContext, ex);
        }
    }

    private static bool IsAbortedRequest(HttpContext ctx, Exception ex)
        => ctx.RequestAborted.IsCancellationRequested && (ex is OperationCanceledException or IOException);

    private void HandleAbortedRequest(HttpContext ctx)
    {
        _logger.LogInformation("Request aborted on {Method} {Path}", ctx.Request.Method, ctx.Request.Path);
        if (!ctx.Response.HasStarted)
            ctx.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
    }

    private void LogUnhandledException(HttpContext ctx, Exception ex)
    {
        _logger.LogError(ex, "Unhandled exception on {Method} {Path}", ctx.Request.Method, ctx.Request.Path);
        try
        {
            ctx.RequestServices.GetService<IAppLogger>()?.LogError(
                $"Unhandled exception on {ctx.Request.Method} {ctx.Request.Path}", ex,
                source: "ExceptionHandlingMiddleware");
        }
        catch
        {
            // Failure of the secondary log sink must not hide the original request failure.
        }
    }

    private async Task WriteExceptionAsync(HttpContext ctx, Exception ex)
    {
        var env = ctx.RequestServices.GetRequiredService<IHostEnvironment>();
        var (status, body) = ErrorResponseFactory.FromException(ex, ctx, env.IsDevelopment());
        ctx.Response.ContentType = "application/json";
        ctx.Response.StatusCode = status;
        try
        {
            await ctx.Response.WriteAsync(JsonSerializer.Serialize(body, JsonOptions), ctx.RequestAborted);
        }
        catch (Exception writeError) when (IsAbortedRequest(ctx, writeError))
        {
            // The client may disconnect while the error response itself is being written.
            HandleAbortedRequest(ctx);
        }
    }
}
