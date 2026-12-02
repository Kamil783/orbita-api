using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using Orbita.Api.Extensions;
using Orbita.Application.Abstractions;
using Orbita.Application.Models.Results;

namespace Orbita.Api.Filters;

public sealed class IdempotencyFilter(string operation, IIdempotencyStore store,
    IUnitOfWork unitOfWork, IOptions<JsonOptions> options) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var headers = context.HttpContext.Request.Headers;
        if (!headers.TryGetValue("Idempotency-Key", out var keys))
        {
            await next();
            return;
        }
        if (keys.Count != 1 || string.IsNullOrWhiteSpace(keys[0]) || keys[0]!.Length > 128
            || keys[0]!.Any(c => c < 33 || c > 126))
        {
            context.Result = Result.Fail("Idempotency-Key must contain 1 to 128 printable ASCII characters without spaces.",
                ErrorType.Validation).ToActionResult(context.HttpContext);
            return;
        }
        var user = context.HttpContext.User;
        if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub"), out var userId))
        {
            context.Result = new UnauthorizedResult();
            return;
        }
        var key = keys[0]!;
        var arguments = context.ActionArguments.Where(x => x.Value is not CancellationToken)
            .ToDictionary(x => x.Key, x => x.Value);
        var element = JsonSerializer.SerializeToElement(arguments, options.Value.JsonSerializerOptions);
        using var canonical = new MemoryStream();
        using (var writer = new Utf8JsonWriter(canonical)) WriteCanonical(writer, element);
        var hash = Convert.ToHexString(SHA256.HashData(canonical.ToArray()));
        IActionResult? failedAction = null;
        var result = await unitOfWork.ExecuteAsync(async ct =>
        {
            var claim = await store.BeginAsync(userId, operation, key, hash, ct);
            if (!claim.IsNew)
            {
                if (claim.PayloadHash != hash)
                    return Result<CachedResponse>.Conflict("This Idempotency-Key was already used with a different request.");
                if (claim.StatusCode is null || claim.Body is null)
                    throw new InvalidOperationException("An incomplete idempotency result was committed.");
                return Result<CachedResponse>.Ok(new(claim.StatusCode.Value, claim.Body));
            }
            var executed = await next();
            if (executed.Exception is not null && !executed.ExceptionHandled)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(executed.Exception).Throw();
            var status = executed.Result switch
            {
                ObjectResult value => value.StatusCode ?? 200,
                StatusCodeResult value => value.StatusCode,
                ContentResult value => value.StatusCode ?? 200,
                _ => 500
            };
            if (status is < 200 or >= 300)
            {
                failedAction = executed.Result;
                return Result<CachedResponse>.Fail("The command failed; its idempotency reservation is rolled back.");
            }
            var body = executed.Result switch
            {
                ObjectResult value => JsonSerializer.Serialize(value.Value, options.Value.JsonSerializerOptions),
                ContentResult value => value.Content ?? "",
                _ => ""
            };
            await store.CompleteAsync(userId, operation, key, status, body, ct);
            return Result<CachedResponse>.Ok(new(status, body));
        }, context.HttpContext.RequestAborted);
        context.Result = failedAction ?? (result.IsSuccess
            ? new ContentResult { StatusCode = result.Value!.StatusCode, Content = result.Value.Body, ContentType = "application/json; charset=utf-8" }
            : result.ToActionResult(context.HttpContext));
    }

    private sealed record CachedResponse(int StatusCode, string Body);

    private static void WriteCanonical(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject().OrderBy(x => x.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(property.Name);
                    WriteCanonical(writer, property.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray()) WriteCanonical(writer, item);
                writer.WriteEndArray();
                break;
            case JsonValueKind.Number when element.TryGetDecimal(out var number):
                writer.WriteRawValue(number.ToString("G29", CultureInfo.InvariantCulture));
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }
}
