using DiTakel.Contracts.V1.Auth;
using DiTakel.Web.Clients;
using DiTakel.Web.Security;
using DiTakel.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace DiTakel.Web.Controllers;

[Route("dashboard")]
public sealed class HomeController(DiTakelApiClient api) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (HttpContext.Items["DiTakel.Actor"] is not Actor actor) return RedirectToAction("Login", "Auth");
        if (actor.Role == "WAREHOUSE") return LocalRedirect("/warehouse/dashboard"); // T08: warehouse has its own dashboard. Shared file: review.
        var ticket = HttpContext.Items["DiTakel.Ticket"] as SessionTicketVault.Ticket;
        var dashboard = ticket?.AccessToken is { } bearer ? await api.DashboardAsync(bearer, ct) : null;
        return View(new HomeDashboardViewModel(actor, dashboard));
    }
}
