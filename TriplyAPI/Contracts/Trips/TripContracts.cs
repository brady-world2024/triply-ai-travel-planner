using System.Globalization;
using TriplyApi.Models;
using TriplyApi.Storage;

namespace TriplyApi.Contracts.Trips;

public sealed record TripCreatedResponse(
    Guid TripId,
    string ShareUrl,
    string Destination,
    string? DepartDate,
    string? ReturnDate,
    string Advice,
    IReadOnlyList<TripDayPlanResponse> Itinerary
);

public sealed record OwnerTripDetailResponse(
    Guid TripId,
    string Destination,
    string? DepartDate,
    string? ReturnDate,
    string CreatedAt,
    string? ShareUrl,
    string Advice,
    IReadOnlyList<TripDayPlanResponse> Itinerary
);

public sealed record SharedTripDetailResponse(
    string Destination,
    string? DepartDate,
    string? ReturnDate,
    string Advice,
    IReadOnlyList<TripDayPlanResponse> Itinerary
);

public sealed record OwnerTripListItemResponse(
    Guid Id,
    string Destination,
    string? DepartDate,
    string? ReturnDate,
    string CreatedAt,
    string? ShareUrl
);

public sealed record TripDayPlanResponse(
    int Day,
    string Date,
    string? Summary,
    IReadOnlyList<TripScheduleItemResponse> Schedule
);

public sealed record TripScheduleItemResponse(
    string Time,
    string Title,
    EventCategory Category,
    TransportMode TransportMode,
    string Transfer,
    int DurationMinutes,
    TripPlaceResponse Place,
    string? Parking,
    string? Notes
);

public sealed record TripPlaceResponse(
    string Name,
    string? CanonicalName,
    PlaceType? PlaceType,
    string? Area,
    string? Address,
    double? Lat,
    double? Lng,
    string? MapQuery
);

public static class TripContractMapper
{
    public static TripCreatedResponse ToCreatedResponse(
        CreatedTripRecord createdTrip,
        TravelRequest request,
        TravelResponse response,
        string appBaseUrl
    )
    {
        return new TripCreatedResponse(
            createdTrip.TripId,
            BuildPublicShareUrl(appBaseUrl, createdTrip.ShareToken),
            request.Destination,
            ToDateString(request.DepartTime),
            ToDateString(request.ReturnTime),
            response.Advice,
            MapItinerary(response.Itinerary)
        );
    }

    public static OwnerTripDetailResponse ToOwnerDetailResponse(StoredTrip trip, string appBaseUrl)
    {
        return new OwnerTripDetailResponse(
            trip.Id,
            trip.Destination,
            ToDateString(trip.DepartDate),
            ToDateString(trip.ReturnDate),
            ToTimestampString(trip.CreatedAt),
            BuildPublicShareUrlOrNull(appBaseUrl, trip.ShareToken),
            trip.Response.Advice,
            MapItinerary(trip.Response.Itinerary)
        );
    }

    public static SharedTripDetailResponse ToSharedDetailResponse(StoredTrip trip)
    {
        return new SharedTripDetailResponse(
            trip.Destination,
            ToDateString(trip.DepartDate),
            ToDateString(trip.ReturnDate),
            trip.Response.Advice,
            MapItinerary(trip.Response.Itinerary)
        );
    }

    public static IReadOnlyList<OwnerTripListItemResponse> ToOwnerListResponse(
        IEnumerable<StoredTripSummary> trips,
        string appBaseUrl
    )
    {
        return trips
            .Select(trip => new OwnerTripListItemResponse(
                trip.Id,
                trip.Destination,
                ToDateString(trip.DepartDate),
                ToDateString(trip.ReturnDate),
                ToTimestampString(trip.CreatedAt),
                BuildPublicShareUrlOrNull(appBaseUrl, trip.ShareToken)
            ))
            .ToArray();
    }

    public static string BuildPublicShareUrl(string appBaseUrl, string shareToken)
    {
        var normalizedBaseUrl = NormalizeAppBaseUrl(appBaseUrl);
        return $"{normalizedBaseUrl}/share/{Uri.EscapeDataString(shareToken)}";
    }

    public static string? BuildPublicShareUrlOrNull(string appBaseUrl, string? shareToken)
    {
        return string.IsNullOrWhiteSpace(shareToken)
            ? null
            : BuildPublicShareUrl(appBaseUrl, shareToken);
    }

    private static IReadOnlyList<TripDayPlanResponse> MapItinerary(IEnumerable<DayPlan>? itinerary)
    {
        return itinerary?.Select(MapDayPlan).ToArray() ?? [];
    }

    private static TripDayPlanResponse MapDayPlan(DayPlan dayPlan)
    {
        return new TripDayPlanResponse(
            dayPlan.Day,
            dayPlan.Date,
            dayPlan.Summary,
            dayPlan.Schedule?.Select(MapScheduleItem).ToArray() ?? []
        );
    }

    private static TripScheduleItemResponse MapScheduleItem(ScheduleItem item)
    {
        var place = item.Place ?? new PlaceInfo();
        return new TripScheduleItemResponse(
            item.Time,
            item.Title,
            item.Category,
            item.TransportMode,
            item.Transfer,
            item.DurationMinutes,
            new TripPlaceResponse(
                place.Name,
                place.CanonicalName,
                place.PlaceType,
                place.Area,
                place.Address,
                place.Lat,
                place.Lng,
                place.MapQuery
            ),
            item.Parking,
            item.Notes
        );
    }

    private static string NormalizeAppBaseUrl(string appBaseUrl)
    {
        return string.IsNullOrWhiteSpace(appBaseUrl)
            ? "http://localhost:3000"
            : appBaseUrl.TrimEnd('/');
    }

    private static string? ToDateString(DateTime? value)
    {
        return value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static string ToTimestampString(DateTime value)
    {
        var normalized = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

        return normalized.ToString("O", CultureInfo.InvariantCulture);
    }
}
