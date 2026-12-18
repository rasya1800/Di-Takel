using System.Globalization;
using System.Net.Http.Json;
using DiTakel.Contracts.V1.Common;

namespace DiTakel.Web.Areas.Warehouse.Clients;

public sealed record ApiResult<T>(int Status, T? Value, Problem? Problem)
{
    public bool Ok => Status is >= 200 and < 300 && Value is not null;
    public string? Code => Problem?.Code;
}

/// <summary>
/// Warehouse calls that keep the HTTP status and Problem code, so the pages can tell 404 from
/// 409 STALE_VERSION / INVALID_TRANSITION / DUPLICATE_TRACKING (UX spec, UAT-10).
/// </summary>
/// <remarks>
/// Uses the same configured HttpClient as the shared <see cref="DiTakel.Web.Clients.DiTakelApiClient"/> (fixed HTTPS base address,
/// BFF key, no redirects, 15 s timeout, no retry). TEMPORARY: the shared client returns null on every error.
/// Once Dicky's client exposes status + Problem, delete this class and call the shared one.
/// </remarks>
public sealed class WarehouseApi(HttpClient http)
{
    public const string ClientName = nameof(DiTakel.Web.Clients.DiTakelApiClient);

    public Task<ApiResult<Dashboard>> DashboardAsync(string bearer, CancellationToken ct) =>
        SendAsync<Dashboard>(HttpMethod.Get, "dashboard", bearer, null, ct);

    public Task<ApiResult<DiTakel.Contracts.V1.Warehouse.WarehouseOrderPage>> QueueAsync(string bearer, string? q, string? status, int page, CancellationToken ct) =>
        SendAsync<DiTakel.Contracts.V1.Warehouse.WarehouseOrderPage>(HttpMethod.Get, Query("warehouse/queue", ("q", q), ("status", status), ("page", N(page)), ("pageSize", "20")), bearer, null, ct);

    public Task<ApiResult<DiTakel.Contracts.V1.Warehouse.WarehouseOrderPage>> ShipmentsAsync(string bearer, string? q, string? status, int page, CancellationToken ct) =>
        SendAsync<DiTakel.Contracts.V1.Warehouse.WarehouseOrderPage>(HttpMethod.Get, Query("warehouse/shipments", ("q", q), ("status", status), ("page", N(page)), ("pageSize", "20")), bearer, null, ct);

    public Task<ApiResult<OrderDetail>> DetailAsync(string bearer, long id, CancellationToken ct) =>
        SendAsync<OrderDetail>(HttpMethod.Get, $"warehouse/orders/{N(id)}", bearer, null, ct);

    public Task<ApiResult<OrderDetail>> PackAsync(string bearer, long id, Command body, CancellationToken ct) =>
        SendAsync<OrderDetail>(HttpMethod.Post, $"warehouse/orders/{N(id)}/pack", bearer, body, ct);

    public Task<ApiResult<OrderDetail>> ShipAsync(string bearer, long id, Ship body, CancellationToken ct) =>
        SendAsync<OrderDetail>(HttpMethod.Post, $"warehouse/orders/{N(id)}/ship", bearer, body, ct);

    public Task<ApiResult<OrderDetail>> DeliverAsync(string bearer, long id, DiTakel.Contracts.V1.Warehouse.Deliver body, CancellationToken ct) =>
        SendAsync<OrderDetail>(HttpMethod.Post, $"warehouse/orders/{N(id)}/deliver", bearer, body, ct);

    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, string bearer, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body, body.GetType()) };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearer);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        var status = (int)response.StatusCode;
        if (response.IsSuccessStatusCode) return new ApiResult<T>(status, await response.Content.ReadFromJsonAsync<T>(ct), null);
        Problem? problem = null;
        try { problem = await response.Content.ReadFromJsonAsync<Problem>(ct); }
        catch (System.Text.Json.JsonException) { }
        catch (NotSupportedException) { }
        return new ApiResult<T>(status, default, problem);
    }

    private static string N(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Query(string path, params (string Name, string? Value)[] values) =>
        path + "?" + string.Join("&", values.Where(x => !string.IsNullOrEmpty(x.Value)).Select(x => Uri.EscapeDataString(x.Name) + "=" + Uri.EscapeDataString(x.Value!)));
}
