using DiTakel.Contracts.V1.Auth;
using DiTakel.Contracts.V1.Common;

namespace DiTakel.Web.Models;

public sealed record HomeDashboardViewModel(Actor Actor, Dashboard? Dashboard);
