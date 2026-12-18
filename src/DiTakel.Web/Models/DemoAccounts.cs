namespace DiTakel.Web.Models;

/// <summary>
/// PLACEHOLDER by Farrel (login belongs to Dicky, T03; he can delete or replace this freely).
/// Demo accounts shown on the login page, like the team prototype. Fictional seed users from docs/06-DEMO-ACCOUNTS.md
/// (database/003_seed_demo.sql). Listing phone numbers is account enumeration (group SR-24), so the panel is shown
/// only where the OTP simulation itself is allowed: Development AND Simulation:Enabled (SR-23).
/// </summary>
public static class DemoAccounts
{
    public sealed record DemoAccount(string Name, string Role, string Phone);

    public static readonly IReadOnlyList<DemoAccount> All =
    [
        new("Dealer Demo A", "Dealer", "+12025550101"),
        new("Dealer Demo B", "Dealer", "+12025550102"),
        new("Sales Demo A", "Admin Penjualan", "+12025550103"),
        new("Sales Demo B", "Admin Penjualan", "+12025550104"),
        new("Gudang Demo A", "Petugas Gudang", "+12025550105"),
        new("Gudang Demo B", "Petugas Gudang", "+12025550106"),
        new("Admin Demo", "Admin Sistem", "+12025550107"),
    ];

    public static bool Visible(bool isDevelopment, bool simulationEnabled) => isDevelopment && simulationEnabled;
}
