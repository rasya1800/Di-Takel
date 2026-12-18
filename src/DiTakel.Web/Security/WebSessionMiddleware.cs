using System.Security.Claims;
using System.Security.Cryptography;
using DiTakel.Contracts.V1.Auth;
using DiTakel.Web.Clients;

namespace DiTakel.Web.Security;

public sealed class WebSessionMiddleware(RequestDelegate next)
{
    public const string CookieName = "__Host-DiTakel.Session";
    public async Task InvokeAsync(HttpContext context, SessionTicketVault vault, DiTakelApiClient api)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (context.Request.Cookies.TryGetValue(CookieName, out var reference) && vault.Get(reference) is { } ticket)
        {
            if (ticket.AccessToken is not null)
            {
                Actor? actor;
                try { actor = await api.MeAsync(ticket.AccessToken, context.RequestAborted); }
                catch (HttpRequestException) { actor = null; }
                catch (TaskCanceledException) { actor = null; }
                if (actor is null)
                {
                    vault.Remove(reference); context.Response.Cookies.Delete(CookieName, CookieOptions());
                    if (!context.Request.Path.StartsWithSegments("/auth")) { context.Response.Redirect("/auth/login"); return; }
                }
                else
                {
                    var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, actor.UserId.ToString(System.Globalization.CultureInfo.InvariantCulture)), new(ClaimTypes.Name, actor.DisplayName), new(ClaimTypes.Role, actor.Role) };
                    claims.AddRange(actor.Permissions.Select(permission => new Claim("permission", permission)));
                    context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "DiTakel.ServerTicket"));
                    context.Items["DiTakel.Actor"] = actor;
                }
            }
            context.Items["DiTakel.Ticket"] = ticket;
            context.Items["DiTakel.SessionReference"] = reference;
        }
        await next(context);
    }
    public static Microsoft.AspNetCore.Http.CookieOptions CookieOptions() => new() { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/", IsEssential = true };
    public static string NewBinding() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
