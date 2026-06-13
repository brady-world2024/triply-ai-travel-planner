using System;
using System.Threading;
using System.Threading.Tasks;
using TriplyApi.Models;

namespace TriplyApi.Storage;

public interface ITripStore
{
    Task<CreatedTripRecord> SaveAsync(
        string userId,
        TravelRequest request,
        TravelResponse response,
        CancellationToken ct
    );

    Task<StoredTrip?> GetAsync(string userId, Guid id, CancellationToken ct);

    Task<StoredTrip?> GetByShareTokenAsync(string shareToken, CancellationToken ct);

    Task<IReadOnlyList<StoredTripSummary>> ListAsync(string userId, int take, CancellationToken ct);
}

public sealed record CreatedTripRecord(Guid TripId, string ShareToken);

public sealed record StoredTrip(
    Guid Id,
    string UserId,
    string Destination,
    DateTime? DepartDate,
    DateTime? ReturnDate,
    DateTime CreatedAt,
    DateTime? ExpiresAt,
    string? ShareToken,
    TravelResponse Response
);

public sealed record StoredTripSummary(
    Guid Id,
    string Destination,
    DateTime? DepartDate,
    DateTime? ReturnDate,
    DateTime CreatedAt,
    string? ShareToken
);
