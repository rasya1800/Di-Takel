using DiTakel.Web.Models;

namespace DiTakel.UnitTests.Warehouse;

/// <summary>Demo-account panel must never render outside the local simulation (group SR-23, SR-24).</summary>
public sealed class DemoAccountsTests
{
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]   // Development but simulation off
    [InlineData(false, true, false)]   // simulation flag outside Development (the hosts also refuse to start)
    [InlineData(false, false, false)]
    public void PanelOnlyInDevelopmentWithSimulation(bool isDevelopment, bool simulation, bool visible) =>
        Assert.Equal(visible, DemoAccounts.Visible(isDevelopment, simulation));

    [Fact]
    public void FictionalAccountsIncludeTwoPerBusinessRoleAndOneAdminBootstrap()
    {
        Assert.All(DemoAccounts.All.GroupBy(a => a.Role), g => Assert.Equal(g.Key == "Admin Sistem" ? 1 : 2, g.Count()));
        Assert.All(DemoAccounts.All, a => Assert.StartsWith("+1202555010", a.Phone, StringComparison.Ordinal));
    }
}
