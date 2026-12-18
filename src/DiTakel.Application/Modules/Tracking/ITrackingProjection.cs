using TrackingDto = DiTakel.Contracts.V1.Common.Tracking;

namespace DiTakel.Application.Modules.Tracking;

/// <summary>
/// Builds the <see cref="TrackingDto"/> view of one order: status, shipment facts and chronological history.
/// Shared with Andry's DealerTracking (T06). The projection does no authorization:
/// callers must already have confirmed the order is inside their scope (dealer ownership, warehouse status scope).
/// History exposes status, time and note only; no user id, phone or audit detail (docs/03).
/// </summary>
public interface ITrackingProjection
{
    Task<TrackingDto?> ForOrderAsync(long orderId, CancellationToken ct);
}
