using CoreBridge.Application.Authentication;
using CoreBridge.Application.OwnerPanel;
using CoreBridge.Domain;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Authentication;

namespace CoreBridge.Api.Middleware;

public sealed class OwnerPanelAuthMiddleware(RequestDelegate next)
{
    private static readonly HashSet<string> MutatingMethods = new(StringComparer.OrdinalIgnoreCase) { "POST", "PUT", "DELETE", "PATCH" };

    public async Task InvokeAsync(
        HttpContext context,
        IOwnerPanelSessionService sessionService,
        IRequestIdentityAccessor identityAccessor,
        OwnerPanelOptions options,
        TimeProvider timeProvider)
    {
        var sessionToken = context.Request.Cookies[options.CookieName];
        var session = sessionToken is null
            ? null
            : await sessionService.ResolveAsync(sessionToken, context.RequestAborted);

        if (session is null)
        {
            await RejectAsync(context, StatusCodes.Status401Unauthorized, "invalid_session");
            return;
        }

        var key = session.ApiKey;
        var now = timeProvider.GetUtcNow();
        var keyValid = key is not null
            && key.RevokedAt is null
            && (key.ExpiresAt is null || key.ExpiresAt > now)
            && key.Audience == ApiKeyAudience.Platform
            && key.TenantId == PlatformIds.PlatformTenantId
            && key.RoleDefinition is not null;
        if (!keyValid)
        {
            await RejectAsync(context, StatusCodes.Status403Forbidden, "forbidden");
            return;
        }

        if (MutatingMethods.Contains(context.Request.Method))
        {
            var csrf = context.Request.Headers["X-CSRF-Token"].ToString();
            if (string.IsNullOrWhiteSpace(csrf) || ApiKeyHasher.Hash(csrf) != session.CsrfTokenHash)
            {
                await RejectAsync(context, StatusCodes.Status403Forbidden, "csrf_token_required");
                return;
            }
        }

        context.Items["OwnerPanelSession"] = session;
        identityAccessor.Current = new RequestIdentity(key!.Id, key.RoleId, key.RoleDefinition!.Code, key.Audience, key.TenantId);
        await next(context);
    }

    private static async Task RejectAsync(HttpContext context, int statusCode, string error)
    {
        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsJsonAsync(new { error });
    }
}
