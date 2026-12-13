using System.Diagnostics;
using System.Security.Claims;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Tenancy.Infrastructure.Persistence;
using CrateSync.Platform.Tenancy.Infrastructure.Persistence.Activity;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace CrateSync.Platform.Api.Activity;

public sealed class TenantActivityMiddleware(
    RequestDelegate next,
    TimeProvider clock,
    ILogger<TenantActivityMiddleware> logger)
{
    public async Task InvokeAsync(
        HttpContext context,
        ITenantContext tenantContext,
        IServiceScopeFactory scopeFactory)
    {
        var method = context.Request.Method;
        var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        var subject = context.User.FindFirstValue("sub")
            ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!tenantContext.HasTenant ||
            context.User.Identity?.IsAuthenticated != true ||
            !Guid.TryParse(subject, out var actorId) ||
            action is null ||
            context.Request.Path.StartsWithSegments("/api/tenants") ||
            context.Request.Path.StartsWithSegments("/api/platform") ||
            !(HttpMethods.IsPost(method) || HttpMethods.IsPut(method) ||
              HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method)))
        {
            await next(context);
            return;
        }

        var tenantId = tenantContext.TenantId;
        var operation = Limit($"{action.ControllerName}.{action.ActionName}", 200);
        var correlationId = Limit(Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier, 128);
        var failed = false;

        try
        {
            await next(context);
        }
        catch
        {
            failed = true;
            throw;
        }
        finally
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await using var scope = scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<TenancyDbContext>();
                db.Set<ActivityEntry>().Add(new ActivityEntry
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ActorId = actorId,
                    OccurredAtUtc = clock.GetUtcNow(),
                    Operation = operation,
                    Method = method,
                    StatusCode = failed ? 500 : context.Response.StatusCode,
                    CorrelationId = correlationId
                });
                await db.SaveChangesAsync(timeout.Token);
            }
            catch (Exception exception)
            {
                // A separate best-effort write must not change the business response.
                logger.LogWarning("Activity recording failed for {CorrelationId}: {ExceptionType}",
                    correlationId, exception.GetType().Name);
            }
        }
    }

    private static string Limit(string value, int length) =>
        value.Length <= length ? value : value[..length];
}
