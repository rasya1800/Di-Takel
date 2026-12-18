using DiTakel.Application.Modules.Fulfillment;
using DiTakel.Application.Modules.Tracking;
using DiTakel.Infrastructure.Modules.Tracking;
using Microsoft.Extensions.DependencyInjection;

namespace DiTakel.Infrastructure.Modules.Fulfillment;

public static class FulfillmentModule
{
    /// <summary>Registers the warehouse (T08) use cases and the shared tracking projection.</summary>
    public static IServiceCollection AddFulfillmentModule(this IServiceCollection services)
    {
        services.AddScoped<ITrackingProjection, TrackingProjection>();
        services.AddScoped<IWarehouseOrders, WarehouseOrderService>();
        return services;
    }
}
