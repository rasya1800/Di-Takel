using DiTakel.Application.Modules.Fulfillment;
using DiTakel.Application.Modules.Identity;
using DiTakel.Contracts.V1.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace DiTakel.Api.Modules.Fulfillment;

/// <summary>
/// Server-side WAREHOUSE role check for every warehouse operation (SEC-07, spec 07 SR-AZ-01).
/// Done here instead of an [Authorize(Policy)] so a refused attempt can be audited first (spec 07 BR-15 / checklist 4.2).
/// The user is already authenticated by the global fallback policy; the role comes from the live DB session, never from the request.
/// </summary>
public sealed class WarehouseRoleFilter(ICurrentActor actor, IWarehouseOrders orders) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var http = context.HttpContext;
        var path = http.Request.Path.Value ?? "";
        var permission = (http.Request.Method, path) switch
        {
            ("GET", var route) when route.EndsWith("/queue", StringComparison.Ordinal) => "warehouse.queue.view",
            ("GET", var route) when route.EndsWith("/shipments", StringComparison.Ordinal) => "warehouse.shipments.view",
            ("GET", var route) when route.Contains("/orders/", StringComparison.Ordinal) => "warehouse.queue.view",
            ("POST", var route) when route.EndsWith("/pack", StringComparison.Ordinal) => "warehouse.orders.pack",
            ("POST", var route) when route.EndsWith("/ship", StringComparison.Ordinal) => "warehouse.orders.ship",
            ("POST", var route) when route.EndsWith("/deliver", StringComparison.Ordinal) => "warehouse.orders.deliver",
            _ => null
        };
        if (actor.Role == "WAREHOUSE" && permission is not null && http.User.HasClaim("permission", permission))
        {
            await next();
            return;
        }
        var id = context.RouteData.Values.TryGetValue("id", out var value) ? value?.ToString() : null;
        await orders.AuditAccessDeniedAsync(new WarehouseActor(actor.UserId, http.TraceIdentifier),
            http.Request.Method + " " + context.ActionDescriptor.AttributeRouteInfo?.Template, id, http.RequestAborted);
        context.Result = new ObjectResult(new Problem("about:blank", "Akses ditolak", 403, "FORBIDDEN", http.TraceIdentifier)) { StatusCode = 403 };
    }
}
