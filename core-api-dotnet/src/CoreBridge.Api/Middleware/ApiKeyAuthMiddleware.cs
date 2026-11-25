using CoreBridge.Application.Authentication;

namespace CoreBridge.Api.Middleware;

public sealed class ApiKeyAuthMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(
        HttpContext context,
        IApiKeyAuthenticator authenticator,
        IRequestIdentityAccessor identityAccessor)
    {
        if (context.Request.Headers.TryGetValue("X-Api-Key", out var values) && values.Count == 1)
        {
            var result = await authenticator.AuthenticateAsync(values[0]!, context.RequestAborted);
            if (result.Identity is not null)
            {
                identityAccessor.Current = result.Identity;
                await next(context);
                return;
            }

            await RejectAsync(context, result.Error ?? "invalid_api_key");
            return;
        }

        await RejectAsync(context, "invalid_api_key");
    }

    private static async Task RejectAsync(HttpContext context, string error)
    {
        context.Response.StatusCode = error == "invalid_api_key"
            ? StatusCodes.Status401Unauthorized
            : StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new { error });
    }
}
