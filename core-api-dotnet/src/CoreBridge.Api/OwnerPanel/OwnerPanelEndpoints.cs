using CoreBridge.Application.Authentication;
using CoreBridge.Application.OwnerPanel;
using CoreBridge.Application.Rbac;
using CoreBridge.Domain.Entities;

namespace CoreBridge.Api.OwnerPanel;

public static class OwnerPanelEndpoints
{
    public const string LoginRateLimitPolicy = "owner-login";

    public static void MapOwnerPanelEndpoints(this WebApplication app)
    {
        app.MapPost("/owner/session", async (
                OwnerLoginRequest request,
                IOwnerPanelSessionService sessions,
                OwnerPanelOptions options,
                HttpContext context,
                CancellationToken cancellationToken) =>
            {
                var result = await sessions.CreateSessionAsync(request.ApiKey, cancellationToken);
                if (!result.Success || result.Session is null)
                {
                    var status = result.Error == "invalid_api_key"
                        ? StatusCodes.Status401Unauthorized
                        : StatusCodes.Status403Forbidden;
                    return Results.Json(new { error = result.Error }, statusCode: status);
                }

                var session = result.Session;
                context.Response.Cookies.Append(options.CookieName, session.SessionToken, new CookieOptions
                {
                    HttpOnly = true,
                    SameSite = SameSiteMode.Strict,
                    Path = "/owner",
                    Expires = session.ExpiresAt,
                    Secure = context.Request.IsHttps || options.ForceSecureCookie
                });
                return Results.Ok(new
                {
                    session.ExpiresAt,
                    session.CsrfToken,
                    session.Prefix,
                    session.RoleCode
                });
            })
            .RequireRateLimiting(LoginRateLimitPolicy);

        app.MapGet("/owner/api/session", async (
                HttpContext context,
                IRequestIdentityAccessor accessor,
                IOwnerPanelSessionService sessions,
                OwnerPanelOptions options,
                CancellationToken cancellationToken) =>
            {
                var session = context.Items["OwnerPanelSession"] as OwnerPanelSession;
                var csrfToken = session is null
                    ? null
                    : await sessions.RefreshCsrfAsync(context.Request.Cookies[options.CookieName]!, cancellationToken);
                var identity = accessor.Current;
                return Results.Ok(new
                {
                    Prefix = session?.ApiKey?.Prefix ?? string.Empty,
                    RoleCode = identity?.RoleCode ?? string.Empty,
                    ExpiresAt = session?.ExpiresAt ?? default,
                    CsrfToken = csrfToken ?? string.Empty
                });
            });

        app.MapDelete("/owner/api/session", async (
                HttpContext context,
                IOwnerPanelSessionService sessions,
                OwnerPanelOptions options,
                CancellationToken cancellationToken) =>
            {
                var sessionToken = context.Request.Cookies[options.CookieName];
                if (!string.IsNullOrEmpty(sessionToken))
                    await sessions.RevokeAsync(sessionToken, cancellationToken);

                context.Response.Cookies.Delete(options.CookieName, new CookieOptions { Path = "/owner" });
                return Results.Ok(new { revoked = true });
            });

        app.MapGet("/owner/api/rbac/matrix", (IRbacAdminService rbac, CancellationToken cancellationToken) =>
            GuardAsync(async () => Results.Ok(await rbac.GetMatrixAsync(cancellationToken))));

        app.MapGet("/owner/api/rbac/api-keys", (IRbacAdminService rbac, CancellationToken cancellationToken) =>
            GuardAsync(async () => Results.Ok((await rbac.GetMatrixAsync(cancellationToken)).ApiKeys)));

        app.MapPost("/owner/api/rbac/roles", (CreateRoleRequest request, IRbacAdminService rbac, CancellationToken cancellationToken) =>
            GuardAsync(async () => Results.Ok(await rbac.CreateCustomRoleAsync(request.Code, request.Name, request.Description, request.Reason, cancellationToken))));

        app.MapPut("/owner/api/rbac/roles/{roleCode}/permissions/{permissionCode}", (string roleCode, string permissionCode, SetGrantRequest request, IRbacAdminService rbac, CancellationToken cancellationToken) =>
            GuardAsync(async () =>
            {
                await rbac.SetPermissionGrantAsync(roleCode, permissionCode, request.Granted, request.Reason, cancellationToken);
                return Results.Ok(new { granted = request.Granted });
            }));

        app.MapPut("/owner/api/rbac/roles/{roleCode}/active", (string roleCode, SetRoleActiveRequest request, IRbacAdminService rbac, CancellationToken cancellationToken) =>
            GuardAsync(async () =>
            {
                await rbac.SetRoleActiveAsync(roleCode, request.IsActive, request.Reason, cancellationToken);
                return Results.Ok(new { isActive = request.IsActive });
            }));

        app.MapPut("/owner/api/rbac/api-keys/{keyId:guid}/role", (Guid keyId, AssignRoleRequest request, IRbacAdminService rbac, CancellationToken cancellationToken) =>
            GuardAsync(async () =>
            {
                await rbac.AssignApiKeyRoleAsync(keyId, request.RoleCode, request.Reason, cancellationToken);
                return Results.Ok(new { assigned = request.RoleCode });
            }));
    }

    private static async Task<IResult> GuardAsync(Func<Task<IResult>> action)
    {
        try
        {
            return await action();
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status403Forbidden);
        }
    }
}

public sealed record OwnerLoginRequest(string ApiKey);
public sealed record CreateRoleRequest(string Code, string Name, string? Description, string Reason);
public sealed record SetGrantRequest(bool Granted, string Reason);
public sealed record SetRoleActiveRequest(bool IsActive, string Reason);
public sealed record AssignRoleRequest(string RoleCode, string Reason);
