using DiTakel.Application.Modules.Dashboard;
using Microsoft.Extensions.DependencyInjection;

namespace DiTakel.Infrastructure.Modules.Dashboard;

public static class DashboardModule
{
    public static IServiceCollection AddDashboardModule(this IServiceCollection services)
    {
        services.AddScoped<IDashboardReader, DashboardReader>();
        return services;
    }
}
