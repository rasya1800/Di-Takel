using DiTakel.Contracts.V1.Common;
using DashboardContract = DiTakel.Contracts.V1.Common.Dashboard;

namespace DiTakel.Application.Modules.Dashboard;

/// <summary>Role-scoped dashboard query. Role and dealer scope come from the verified API session.</summary>
public interface IDashboardReader
{
    Task<DashboardContract> ReadAsync(string role, long? dealerId, CancellationToken ct);
}
