using System.Security.Claims;
using System.Text.Encodings.Web;
using DiTakel.Application.Modules.Identity;
using DiTakel.Contracts.V1.Common;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace DiTakel.Api.Security;

public sealed class OpaqueBearerHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    ISimulationAuth auth) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.Ordinal)) return AuthenticateResult.NoResult();
        var actor = await auth.GetActorAsync(header[7..], Context.RequestAborted);
        if (actor is null) return AuthenticateResult.Fail("Invalid session.");
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, actor.UserId.ToString(System.Globalization.CultureInfo.InvariantCulture)), new(ClaimTypes.Name, actor.DisplayName), new(ClaimTypes.Role, actor.Role) };
        claims.AddRange(actor.Permissions.Select(permission => new Claim("permission", permission)));
        if (actor.DealerId is long dealerId) claims.Add(new Claim("dealer_id", dealerId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name));
    }

    protected override async Task HandleChallengeAsync(Microsoft.AspNetCore.Authentication.AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.ContentType = "application/problem+json";
        Response.Headers.CacheControl = "no-store";
        await Response.WriteAsJsonAsync(new Problem("about:blank", "Autentikasi diperlukan", 401, "UNAUTHENTICATED", Context.TraceIdentifier), Context.RequestAborted);
    }

    protected override async Task HandleForbiddenAsync(Microsoft.AspNetCore.Authentication.AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        Response.ContentType = "application/problem+json";
        Response.Headers.CacheControl = "no-store";
        await Response.WriteAsJsonAsync(new Problem("about:blank", "Akses ditolak", 403, "FORBIDDEN", Context.TraceIdentifier), Context.RequestAborted);
    }
}

public sealed class BffKeyMiddleware(RequestDelegate next, IConfiguration configuration)
{
    private readonly byte[] _expected = System.Text.Encoding.UTF8.GetBytes(configuration["Security:BffKey"] ?? "");
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/api/v1")) context.Response.Headers.CacheControl = "no-store";
        if (context.Request.Path.StartsWithSegments("/api/v1") || context.Request.Path.StartsWithSegments("/health/ready"))
        {
            var given = System.Text.Encoding.UTF8.GetBytes(context.Request.Headers["X-DiTakel-Bff-Key"].ToString());
            if (given.Length != _expected.Length || !System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(given, _expected))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/problem+json"; context.Response.Headers.CacheControl = "no-store";
                await context.Response.WriteAsJsonAsync(new Problem("about:blank", "Autentikasi layanan diperlukan", 401, "UNAUTHENTICATED", context.TraceIdentifier));
                return;
            }
        }
        await next(context);
    }
}

public sealed class LocalHostGuardMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var host = context.Request.Host.Host;
        var allowedHost = host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            System.Net.IPAddress.TryParse(host, out var ip) && System.Net.IPAddress.IsLoopback(ip);
        if (context.Connection.RemoteIpAddress is not { } remote || !System.Net.IPAddress.IsLoopback(remote) || !allowedHost || !context.Request.IsHttps)
        { context.Response.StatusCode = StatusCodes.Status404NotFound; return; }
        await next(context);
    }
}

public sealed class SafeErrorMiddleware(RequestDelegate next, ILogger<SafeErrorMiddleware> logger)
{
    private static readonly Action<ILogger, string, string, Exception?> UnhandledRequest = LoggerMessage.Define<string, string>(
        LogLevel.Error, new EventId(1000, "UnhandledRequest"), "Unhandled request failure. TraceId={TraceId}; ExceptionType={ExceptionType}");

    public async Task InvokeAsync(HttpContext context)
    {
        try { await next(context); }
        catch (DiTakel.Infrastructure.Modules.Identity.AuthRequestException ex)
        {
            context.Response.StatusCode = ex.Status; context.Response.ContentType = "application/problem+json";
            context.Response.Headers.CacheControl = "no-store";
            if (ex.RetryAfterSeconds is int seconds) context.Response.Headers.RetryAfter = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
            await context.Response.WriteAsJsonAsync(new Problem("about:blank", ex.Code == "RATE_LIMIT" ? "Permintaan terlalu sering" : "Permintaan tidak valid",
                ex.Status, ex.Code, context.TraceIdentifier));
        }
        catch (Exception ex)
        {
            UnhandledRequest(logger, context.TraceIdentifier, ex.GetType().Name, null);
            context.Response.Clear(); context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/problem+json"; context.Response.Headers.CacheControl = "no-store";
            await context.Response.WriteAsJsonAsync(new Problem("about:blank", "Kesalahan internal", 500, "INTERNAL_ERROR", context.TraceIdentifier));
        }
    }
}
