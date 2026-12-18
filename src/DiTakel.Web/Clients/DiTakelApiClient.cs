using System.Net.Http.Json;
using DiTakel.Contracts.V1.Auth;
using DiTakel.Contracts.V1.Admin;
using DiTakel.Contracts.V1.Common;

namespace DiTakel.Web.Clients;

public sealed class DiTakelApiClient(HttpClient http)
{
    public Task<AdminUserPage?> AdminUsersAsync(string bearer, string? q, int page, int pageSize, CancellationToken ct) =>
        GetAsync<AdminUserPage>(Query("admin/users", ("q", q), ("page", Q(page)), ("pageSize", Q(pageSize))), bearer, ct);
    public Task<ManagedUserResult?> AdminCreateUserAsync(string bearer, CreateManagedUser body, CancellationToken ct) => PostAsync<CreateManagedUser, ManagedUserResult>("admin/users", body, bearer, ct);
    public Task<ManagedUserResult?> AdminUpdateUserAsync(string bearer, long id, UpdateManagedUser body, CancellationToken ct) => PutAsync<UpdateManagedUser, ManagedUserResult>($"admin/users/{N(id)}", body, bearer, ct);
    public Task<IReadOnlyList<AdminRoleAccess>?> AdminRolesAsync(string bearer, CancellationToken ct) => GetAsync<IReadOnlyList<AdminRoleAccess>>("admin/roles", bearer, ct);
    public Task<bool> AdminUpdateRoleAsync(string bearer, string roleCode, UpdateRoleAccess body, CancellationToken ct) =>
        SendSuccessAsync(HttpMethod.Put, $"admin/roles/{Uri.EscapeDataString(roleCode)}/permissions", bearer, body, ct);
    public Task<OtpResponse?> RequestOtpAsync(OtpRequest request, CancellationToken ct) =>
        ReadAsync<OtpResponse>(http.PostAsJsonAsync("auth/otp/request", request, ct), ct);
    public Task<AuthSession?> VerifyOtpAsync(OtpVerify request, CancellationToken ct) =>
        ReadAsync<AuthSession>(http.PostAsJsonAsync("auth/otp/verify", request, ct), ct);
    public Task<Actor?> MeAsync(string bearer, CancellationToken ct) => ReadAsync<Actor>(SendAsync(HttpMethod.Get, "auth/me", bearer, null, ct), ct);
    public Task<Dashboard?> DashboardAsync(string bearer, CancellationToken ct) => GetAsync<Dashboard>("dashboard", bearer, ct);
    public Task<ProductPage?> DealerCatalogAsync(string bearer, string? q, int page, int pageSize, CancellationToken ct) =>
        GetAsync<ProductPage>(Query("dealer/catalog", ("q", q), ("page", Q(page)), ("pageSize", Q(pageSize))), bearer, ct);
    public Task<OrderCreated?> DealerCreateOrderAsync(string bearer, CreateOrder body, CancellationToken ct) => PostAsync<CreateOrder, OrderCreated>("dealer/orders", body, bearer, ct);
    public Task<OrderPage?> DealerOrdersAsync(string bearer, string? q, int page, int pageSize, string? status, DateOnly? from, DateOnly? to, CancellationToken ct) =>
        GetAsync<OrderPage>(Query("dealer/orders", ("q", q), ("page", Q(page)), ("pageSize", Q(pageSize)), ("status", status), ("from", from?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)), ("to", to?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))), bearer, ct);
    public Task<OrderDetail?> DealerOrderDetailAsync(string bearer, long id, CancellationToken ct) => GetAsync<OrderDetail>($"dealer/orders/{N(id)}", bearer, ct);
    public Task<Tracking?> DealerTrackingAsync(string bearer, long id, CancellationToken ct) => GetAsync<Tracking>($"dealer/orders/{N(id)}/tracking", bearer, ct);
    public Task<OrderPage?> SalesInboxAsync(string bearer, string? q, int page, int pageSize, CancellationToken ct) =>
        GetAsync<OrderPage>(Query("sales/inbox", ("q", q), ("page", Q(page)), ("pageSize", Q(pageSize))), bearer, ct);
    public Task<OrderPage?> SalesOrdersAsync(string bearer, string? q, int page, int pageSize, string? status, DateOnly? from, DateOnly? to, CancellationToken ct) =>
        GetAsync<OrderPage>(Query("sales/orders", ("q", q), ("page", Q(page)), ("pageSize", Q(pageSize)), ("status", status), ("from", from?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)), ("to", to?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))), bearer, ct);
    public Task<OrderDetail?> SalesOrderDetailAsync(string bearer, long id, CancellationToken ct) => GetAsync<OrderDetail>($"sales/orders/{N(id)}", bearer, ct);
    public Task<OrderDetail?> SalesProcessAsync(string bearer, long id, Command body, CancellationToken ct) => PostAsync<Command, OrderDetail>($"sales/orders/{N(id)}/process", body, bearer, ct);
    public Task<OrderDetail?> SalesHandoffAsync(string bearer, long id, Command body, CancellationToken ct) => PostAsync<Command, OrderDetail>($"sales/orders/{N(id)}/handoff", body, bearer, ct);
    public Task<OrderDetail?> SalesRejectAsync(string bearer, long id, Reject body, CancellationToken ct) => PostAsync<Reject, OrderDetail>($"sales/orders/{N(id)}/reject", body, bearer, ct);
    public Task<OrderPage?> WarehouseQueueAsync(string bearer, string? q, int page, int pageSize, CancellationToken ct) =>
        GetAsync<OrderPage>(Query("warehouse/queue", ("q", q), ("page", Q(page)), ("pageSize", Q(pageSize))), bearer, ct);
    public Task<OrderPage?> WarehouseShipmentsAsync(string bearer, string? q, int page, int pageSize, string? status, CancellationToken ct) =>
        GetAsync<OrderPage>(Query("warehouse/shipments", ("q", q), ("page", Q(page)), ("pageSize", Q(pageSize)), ("status", status)), bearer, ct);
    public Task<OrderDetail?> WarehouseOrderDetailAsync(string bearer, long id, CancellationToken ct) => GetAsync<OrderDetail>($"warehouse/orders/{N(id)}", bearer, ct);
    public Task<OrderDetail?> WarehousePackAsync(string bearer, long id, Command body, CancellationToken ct) => PostAsync<Command, OrderDetail>($"warehouse/orders/{N(id)}/pack", body, bearer, ct);
    public Task<OrderDetail?> WarehouseShipAsync(string bearer, long id, Ship body, CancellationToken ct) => PostAsync<Ship, OrderDetail>($"warehouse/orders/{N(id)}/ship", body, bearer, ct);
    public Task<OrderDetail?> WarehouseDeliverAsync(string bearer, long id, Command body, CancellationToken ct) => PostAsync<Command, OrderDetail>($"warehouse/orders/{N(id)}/deliver", body, bearer, ct);
    public async Task<bool> LogoutAsync(string bearer, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Post, "auth/logout", bearer, null, ct);
        return response.IsSuccessStatusCode;
    }
    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string bearer, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearer);
        return await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
    }
    private Task<T?> GetAsync<T>(string path, string bearer, CancellationToken ct) => ReadAsync<T>(SendAsync(HttpMethod.Get, path, bearer, null, ct), ct);
    private Task<TResponse?> PostAsync<TRequest, TResponse>(string path, TRequest body, string bearer, CancellationToken ct) =>
        ReadAsync<TResponse>(SendAsync(HttpMethod.Post, path, bearer, body, ct), ct);
    private Task<TResponse?> PutAsync<TRequest, TResponse>(string path, TRequest body, string bearer, CancellationToken ct) =>
        ReadAsync<TResponse>(SendAsync(HttpMethod.Put, path, bearer, body, ct), ct);
    private async Task<bool> SendSuccessAsync(HttpMethod method, string path, string bearer, object body, CancellationToken ct)
    {
        using var response = await SendAsync(method, path, bearer, body, ct);
        return response.IsSuccessStatusCode;
    }
    private static string N(long value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static string Q(int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static string Query(string path, params (string Name, string? Value)[] values) =>
        path + "?" + string.Join("&", values.Where(x => x.Value is not null).Select(x => Uri.EscapeDataString(x.Name) + "=" + Uri.EscapeDataString(x.Value!)));
    private static async Task<T?> ReadAsync<T>(Task<HttpResponseMessage> pending, CancellationToken ct)
    {
        using var response = await pending;
        if (!response.IsSuccessStatusCode) return default;
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct);
    }
}
