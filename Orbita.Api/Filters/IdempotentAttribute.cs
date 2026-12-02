using Microsoft.AspNetCore.Mvc;

namespace Orbita.Api.Filters;

[AttributeUsage(AttributeTargets.Method)]
public sealed class IdempotentAttribute : TypeFilterAttribute
{
    public IdempotentAttribute(string operation) : base(typeof(IdempotencyFilter))
        => Arguments = [operation];
}
