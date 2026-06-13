using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using TriplyApi.Errors;
using TriplyApi.Integrations.Common;
using TriplyApi.Integrations.TripGeneration;
using TriplyApi.Models;
using TriplyApi.Observability;
using TriplyApi.Services.TripGeneration;

namespace TriplyApi.Services
{
    public sealed class TravelAdvisorService : ITravelAdvisorService
    {
        private sealed record PlanningRules(
            string StartTime,
            string EndTime,
            string PaceGuidance,
            string ItemCountGuidance,
            string BufferGuidance,
            string TransportGuidance,
            string ThemeGuidance,
            string TripLengthGuidance,
            string SpatialGuidance,
            string DurationGuidance,
            string AdviceGuidance,
            int MaxOutputTokens
        );

        private readonly ITripGenerationOrchestrator _tripGenerationOrchestrator;
        private readonly ILogger<TravelAdvisorService> _log;
        private readonly TriplyMetrics _metrics;

        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        };

        public TravelAdvisorService(
            ITripGenerationOrchestrator tripGenerationOrchestrator,
            ILogger<TravelAdvisorService> log,
            TriplyMetrics metrics
        )
        {
            _tripGenerationOrchestrator = tripGenerationOrchestrator;
            _log = log;
            _metrics = metrics;
        }

        private static PlanningRules BuildRules(TravelRequest request)
        {
            var dayCount = Math.Max(1, (request.ReturnTime.Date - request.DepartTime.Date).Days + 1);

            var (startTime, endTime, paceGuidance, itemCountGuidance, bufferGuidance) = request.Preference switch
            {
                Preference.CompactTravel => (
                    "08:00",
                    "21:30",
                    "Keep the pace efficient and full, but still physically plausible for a real traveler.",
                    dayCount <= 2
                        ? "Target roughly 7 to 10 meaningful schedule items per day."
                        : "Target roughly 6 to 9 meaningful schedule items per day.",
                    "Keep buffers short but realistic. Nearby stops can be tight; long area changes must clearly cost time."
                ),
                Preference.RelaxedTravel => (
                    "09:30",
                    "19:30",
                    "Keep the pace easy, breathable, and intentionally unhurried, with fewer area changes and proper breaks.",
                    dayCount <= 2
                        ? "Target roughly 4 to 6 meaningful schedule items per day."
                        : "Target roughly 4 to 7 meaningful schedule items per day.",
                    "Leave space between heavier stops and include genuine downtime when the day would otherwise feel crowded."
                ),
                _ => (
                    "09:00",
                    "20:30",
                    "Balance highlights, meals, movement, and rest so the day feels productive without becoming rushed.",
                    dayCount <= 2
                        ? "Target roughly 5 to 8 meaningful schedule items per day."
                        : "Target roughly 5 to 7 meaningful schedule items per day.",
                    "Use moderate buffers and avoid stacking too many heavy visits back-to-back without a lighter stop."
                )
            };

            var transportGuidance = request.LocalTravel switch
            {
                LocalTravel.SelfDriving =>
                    "Prefer car for cross-area moves. It is acceptable to cover more distance than transit users, but still avoid wasteful zig-zagging. Include parking only when genuinely useful.",
                LocalTravel.PublicTransportation =>
                    "Prefer walk, bus, train, ferry, or cableCar. Keep the day near realistic transit corridors and avoid car-only assumptions or parking guidance.",
                LocalTravel.Taxi =>
                    "Prefer taxi for medium or long hops and walking inside local clusters. Avoid plans that require many complex transit transfers.",
                _ =>
                    "Choose transport modes that are realistic for the local context and the requested pace."
            };

            var themeGuidance = request.Theme switch
            {
                Theme.CultureTravel =>
                    "Prioritize museums, heritage streets, architecture, monuments, and culturally meaningful food experiences. Give major institutions enough time.",
                Theme.NatureTravel =>
                    "Prioritize parks, gardens, coastlines, trails, and viewpoints. Put daylight-sensitive outdoor items earlier in the day or before sunset when sensible.",
                Theme.AdventureTravel =>
                    "Prioritize active experiences and use fewer but longer activity blocks when the activity naturally takes time.",
                Theme.BusinessTravel =>
                    "Keep the plan punctual, efficient, and low-friction. Favor practical meals, short detours, and easy-to-reach locations.",
                Theme.ShoppingTravel =>
                    "Prioritize shopping streets, markets, and malls clustered by district and balanced with meals and recovery time.",
                _ =>
                    "Prioritize scenic, comfortable, and broadly appealing experiences with a good balance of highlights, food, and atmosphere."
            };

            var tripLengthGuidance = dayCount switch
            {
                1 =>
                    "Because this is a one-day trip, focus on one primary geographic cluster plus at most one secondary cluster. Do not waste the day on too many transfers.",
                <= 3 =>
                    "Because this is a short multi-day trip, give each day a distinct area focus or theme focus and avoid repeating the same headline stop style too often.",
                _ =>
                    "Because this is a longer trip, spread major highlights across days, alternate heavier and lighter days, and avoid treating every day as maximum intensity."
            };

            const string spatialGuidance =
                "Plan by geographic logic first. Cluster consecutive stops in the same district, waterfront, park system, or transit corridor whenever possible. Avoid backtracking across the city unless the payoff clearly justifies it.";

            const string durationGuidance =
                "Choose durationMinutes scientifically by stop type. Do not default everything to 90 or 120 minutes. Typical ranges: breakfast or coffee 30-45, lunch or dinner 45-90, bar 60-120, major museum/palace/castle 90-180, small landmark/viewpoint/church/square 20-60, park/garden/neighborhood walk 45-150, trail/beach/mountain/outdoor excursion 90-240, shopping 45-120, tour/show/experience 60-180, hotel/rest blocks only when they truly serve the requested pace.";

            const string adviceGuidance =
                "The top-level advice field should briefly explain why the itinerary fits the user's pace, theme, transport style, and day structure.";

            var maxOutputTokens = Math.Clamp(1600 + dayCount * 450, 2400, 6000);

            return new PlanningRules(
                startTime,
                endTime,
                paceGuidance,
                itemCountGuidance,
                bufferGuidance,
                transportGuidance,
                themeGuidance,
                tripLengthGuidance,
                spatialGuidance,
                durationGuidance,
                adviceGuidance,
                maxOutputTokens
            );
        }

        public async Task<TravelResponse> GetAdviceAsync(TravelRequest req, CancellationToken ct)
        {
            using var activity = TriplyTelemetry.ActivitySource.StartActivity(
                "trip.generation.request",
                ActivityKind.Internal
            );
            activity?.SetTag("trip.destination", req.Destination);
            activity?.SetTag("trip.preference", req.Preference.ToString());
            activity?.SetTag("trip.theme", req.Theme.ToString());
            activity?.SetTag("trip.local_travel", req.LocalTravel.ToString());
            var rules = BuildRules(req);
            var requestedDayCount = Math.Max(1, (req.ReturnTime.Date - req.DepartTime.Date).Days + 1);
            activity?.SetTag("trip.requested_day_count", requestedDayCount);

            var systemPrompt = """
You are a senior travel itinerary planner.
You plan like a practical operations expert, not a generic list writer.

Return ONLY valid JSON that conforms to the provided JSON schema.
Do not include markdown, code fences, explanations, or extra text.

Hard rules:
- Date range must match the request exactly (one day plan per date).
- Each day schedule must be sorted by time ascending.
- time must be 24-hour format "HH:mm".
- durationMinutes must be an integer (minutes).
- category and transportMode must use ONLY the allowed enum values.
- transportMode must be consistent with the user's localTravel preference.
- If you are not confident about address/lat/lng, output null (do NOT fabricate).
- place.name should be a real place concept (museum/park/cafe/area) relevant to the destination.
- You MUST output place.placeType for each schedule item using ONLY the allowed enum values.
- You MUST output place.canonicalName as the best normalized name for external search; if unsure output null.
- Allowed category values (camelCase): food, landmark, transport, hotel, nature, shopping, activity, rest, other.
- Allowed transportMode values (camelCase): none, walk, bus, taxi, train, car, ferry, cableCar, flight.
- Allowed placeType values (camelCase):
  restaurant, cafe, bar, foodCourt,
  museum, monument, church, cathedral, temple, palace, castle, bridge, tower, square,
  park, garden, lake, mountain, beach, viewpoint, trail,
  mall, market, shoppingStreet,
  show, experience, tour,
  station, airport, port,
  neighborhood, district, area,
  hotel, rest, other.
- Strict mapping rules:
  category=food => placeType in [restaurant,cafe,bar,foodCourt]
  category=landmark => placeType in [museum,monument,church,cathedral,temple,palace,castle,bridge,tower,square]
  category=nature => placeType in [park,garden,lake,mountain,beach,viewpoint,trail]
  category=shopping => placeType in [mall,market,shoppingStreet]
  category=activity => placeType in [show,experience,tour]
  category=transport => placeType in [station,airport,port]
  category=hotel => placeType=hotel
  category=rest => placeType=rest
  category=other => placeType in [neighborhood,district,area,other]
- Broad areas like CBD/Old Town/Waterfront must be category=other and placeType=neighborhood/district/area (NOT landmark).
- place.name should prefer real proper nouns when possible.
- Build each day by geographic clustering first. Nearby stops should stay together; avoid zig-zagging across the city.
- Do not force every stop into 90-minute or 120-minute blocks. Choose realistic stay durations for the actual activity.
- Match transfer logic to distance and transport mode. Walking is for close clusters, not unrealistic long hops.
- If a stop is far away, the transfer and the number of remaining stops that day must reflect that cost.
- Respect the user's pace preference. relaxed travel must feel lighter; compact travel may be fuller but still executable.
- Respect theme and day structure. Outdoor and nature items should follow daylight logic when sensible; nightlife belongs later when relevant.
- Rest items should be intentional, not filler.
- The itinerary must feel executable by a real traveler in the requested destination.
""";

            string userPrompt = $"""
Destination: {req.Destination}
Date range: {req.DepartTime:yyyy-MM-dd} to {req.ReturnTime:yyyy-MM-dd}
Trip length: {requestedDayCount} day(s)
Preference: {req.Preference} ({rules.PaceGuidance})
Theme: {req.Theme}
Local travel: {req.LocalTravel}

Planning requirements:
- Produce one DayPlan per date in the range.
- Daily operating window should generally fit between {rules.StartTime} and {rules.EndTime} local time unless a special case makes a slight adjustment clearly better.
- {rules.ItemCountGuidance}
- Each day schedule sorted by time ascending.
- Time format must be 24-hour HH:mm.
- durationMinutes must be an integer minutes.
- {rules.BufferGuidance}
- Transport rule: {rules.TransportGuidance}
- Theme rule: {rules.ThemeGuidance}
- Trip-length rule: {rules.TripLengthGuidance}
- Spatial rule: {rules.SpatialGuidance}
- Duration rule: {rules.DurationGuidance}
- Advice rule: {rules.AdviceGuidance}

Execution quality requirements:
- Prefer a logical morning -> midday -> afternoon -> evening flow.
- Avoid scheduling remote districts back-to-back without a good reason.
- If the user is self-driving, longer area changes can be acceptable, but parking guidance should appear only when useful.
- If the user uses public transportation, keep the day near realistic transit corridors and avoid car-only assumptions.
- If the user uses taxi, use taxi for bigger hops and walking inside clusters.
- Keep meal timing sensible. Breakfast belongs in the morning, lunch near midday, dinner in the evening.
- Do not repeat the same style of stop too many times in one day unless it strongly fits the theme.

For each schedule item include:
- time (HH:mm)
- title
- category: food/landmark/transport/hotel/nature/shopping/activity/rest/other
- transportMode: none/walk/bus/taxi/train/car/ferry/cableCar/flight
- transfer: short instruction
- durationMinutes: integer
- place fields:
  - name (required)
  - canonicalName (optional, can be null)
  - placeType (required by rules; if unsure use other)
  - area (optional)
  - address (optional)
  - lat (optional, can be null)
  - lng (optional, can be null)
  - mapQuery (optional)
- parking: only if SelfDriving and relevant, else null
- notes: optional

Return JSON only.
""";

            const string schema = /* language=json */ """
{
  "type": "object",
  "additionalProperties": false,
  "properties": {
    "advice": { "type": "string" },
    "itinerary": {
      "type": "array",
      "minItems": 1,
      "items": {
        "type": "object",
        "additionalProperties": false,
        "properties": {
          "day": { "type": "integer" },
          "date": {
            "type": "string",
            "pattern": "^\\d{4}-\\d{2}-\\d{2}$"
          },
          "summary": { "type": ["string", "null"] },
          "schedule": {
            "type": "array",
            "minItems": 1,
            "items": {
              "type": "object",
              "additionalProperties": false,
              "properties": {
                "time": {
                  "type": "string",
                  "pattern": "^([01][0-9]|2[0-3]):[0-5][0-9]$"
                },
                "title": { "type": "string" },
                "category": {
                  "type": "string",
                  "enum": ["food","landmark","transport","hotel","nature","shopping","activity","rest","other"]
                },
                "transportMode": {
                  "type": "string",
                  "enum": ["none","walk","bus","taxi","train","car","ferry","cableCar","flight"]
                },
                "transfer": { "type": "string" },
                "durationMinutes": {
                  "type": "integer",
                  "minimum": 15
                },
                "place": {
                  "type": "object",
                  "additionalProperties": false,
                  "properties": {
                    "name": { "type": "string" },
                    "canonicalName": { "type": ["string","null"] },
                    "placeType": {
                      "type": ["string","null"],
                      "enum": ["restaurant","cafe","bar","foodCourt","museum","monument","church","cathedral","temple","palace","castle","bridge","tower","square","park","garden","lake","mountain","beach","viewpoint","trail","mall","market","shoppingStreet","show","experience","tour","station","airport","port","neighborhood","district","area","hotel","rest","other",null]
                    },
                    "area": { "type": ["string","null"] },
                    "address": { "type": ["string","null"] },
                    "lat": { "type": ["number","null"] },
                    "lng": { "type": ["number","null"] },
                    "mapQuery": { "type": ["string","null"] }
                  },
                  "required": ["name"]
                },
                "parking": { "type": ["string","null"] },
                "notes": { "type": ["string","null"] }
              },
              "required": ["time","title","category","transportMode","transfer","durationMinutes","place"]
            }
          }
        },
        "required": ["day","date","schedule"]
      }
    }
  },
  "required": ["advice","itinerary"]
}
""";

            TripGenerationExecutionResult<TravelResponse> execution;
            var generationSw = Stopwatch.StartNew();
            try
            {
                execution = await _tripGenerationOrchestrator.ExecuteAsync(
                    new StructuredTripGenerationRequest
                    {
                        JsonSchemaName = "travelPlan",
                        JsonSchema = schema,
                        Temperature = 0.35f,
                        MaxOutputTokens = rules.MaxOutputTokens,
                        Messages =
                        [
                            new StructuredTripGenerationMessage
                            {
                                Role = "system",
                                Content = systemPrompt
                            },
                            new StructuredTripGenerationMessage
                            {
                                Role = "user",
                                Content = userPrompt
                            }
                        ]
                    },
                    completion => ParseAndNormalize(completion, req),
                    ct
                );
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                generationSw.Stop();
                activity?.SetStatus(ActivityStatusCode.Error, "request_cancelled");
                _metrics.RecordTripGenerationRequest(
                    "cancelled",
                    null,
                    false,
                    "request_cancelled",
                    generationSw.Elapsed.TotalMilliseconds
                );
                throw;
            }
            catch (ExternalServiceException ex)
            {
                generationSw.Stop();
                activity?.SetStatus(ActivityStatusCode.Error, ex.Category.ToString());
                activity?.SetTag("error.category", ex.Category.ToString());
                activity?.SetTag("ai.provider", ex.Provider);
                _metrics.RecordTripGenerationRequest(
                    "failure",
                    ex.Provider,
                    string.Equals(
                        ex.Provider,
                        TripGenerationProviderNames.Gemini,
                        StringComparison.OrdinalIgnoreCase
                    ),
                    TriplyMetrics.NormalizeTagValue(ex.Category.ToString()),
                    generationSw.Elapsed.TotalMilliseconds
                );
                throw new TripGenerationUnavailableException(ex);
            }

            var parsed = execution.Value;
            var actualDayCount = parsed.Itinerary.Count;
            var itemCount = parsed.Itinerary.Sum(day => day.Schedule?.Count ?? 0);
            generationSw.Stop();
            activity?.SetTag("ai.provider", execution.ProviderName);
            activity?.SetTag("trip.fallback_used", execution.FallbackUsed);
            activity?.SetTag("trip.actual_day_count", actualDayCount);
            activity?.SetTag("trip.item_count", itemCount);
            activity?.SetStatus(ActivityStatusCode.Ok);
            _metrics.RecordTripGenerationRequest(
                "success",
                execution.ProviderName,
                execution.FallbackUsed,
                null,
                generationSw.Elapsed.TotalMilliseconds,
                actualDayCount,
                itemCount
            );
            _log.LogInformation(
                "TravelAdvisorCompleted Provider={Provider} Model={Model} FallbackUsed={FallbackUsed} DayCount={DayCount} ItemCount={ItemCount}",
                execution.ProviderName,
                execution.Model,
                execution.FallbackUsed,
                actualDayCount,
                itemCount
            );

            return parsed;
        }

        private static TravelResponse ParseAndNormalize(
            StructuredTripGenerationResult completion,
            TravelRequest request
        )
        {
            var json = completion.Content;
            TravelResponse? parsed;
            try
            {
                parsed = JsonSerializer.Deserialize<TravelResponse>(json, JsonOpts);
            }
            catch (JsonException ex)
            {
                throw BuildResponseParseFailure(
                    completion.ProviderName,
                    $"{completion.ProviderName} returned invalid itinerary JSON.",
                    ex
                );
            }

            if (parsed is null)
            {
                throw BuildResponseParseFailure(
                    completion.ProviderName,
                    $"{completion.ProviderName} returned an empty itinerary payload."
                );
            }

            return NormalizeResponse(parsed, request);
        }

        private static ExternalServiceException BuildResponseParseFailure(
            string providerName,
            string message,
            Exception? innerException = null
        )
        {
            return new ExternalServiceException(
                providerName,
                "structured_trip_generation",
                ExternalFailureCategory.ResponseParseFailed,
                message,
                innerException
            );
        }

        private static TravelResponse NormalizeResponse(TravelResponse response, TravelRequest request)
        {
            response.Advice = string.IsNullOrWhiteSpace(response.Advice)
                ? BuildFallbackAdvice(request)
                : response.Advice.Trim();

            if (response.Itinerary is null || response.Itinerary.Count == 0)
            {
                response.Itinerary = new List<DayPlan>();
                return response;
            }

            var expectedDates = Enumerable
                .Range(0, Math.Max(1, (request.ReturnTime.Date - request.DepartTime.Date).Days + 1))
                .Select(offset => request.DepartTime.Date.AddDays(offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                .ToList();

            response.Itinerary = response.Itinerary
                .OrderBy(day => NormalizeDateSortKey(day.Date))
                .ToList();

            for (var dayIndex = 0; dayIndex < response.Itinerary.Count; dayIndex++)
            {
                var day = response.Itinerary[dayIndex];
                day.Day = dayIndex + 1;
                day.Date = NormalizeDateValue(day.Date, expectedDates, dayIndex);
                day.Summary = string.IsNullOrWhiteSpace(day.Summary) ? null : day.Summary.Trim();
                day.Schedule ??= new List<ScheduleItem>();
                day.Schedule = day.Schedule
                    .Where(item => item is not null)
                    .OrderBy(item => NormalizeTimeSortKey(item.Time))
                    .ToList();

                foreach (var item in day.Schedule)
                {
                    item.Time = NormalizeTimeValue(item.Time);
                    item.Title = string.IsNullOrWhiteSpace(item.Title) ? "Planned stop" : item.Title.Trim();
                    item.Transfer = string.IsNullOrWhiteSpace(item.Transfer)
                        ? BuildFallbackTransfer(item.TransportMode, item.Place?.Area)
                        : item.Transfer.Trim();
                    item.DurationMinutes = item.DurationMinutes <= 0 ? 60 : item.DurationMinutes;
                    item.Parking = string.IsNullOrWhiteSpace(item.Parking) ? null : item.Parking.Trim();
                    item.Notes = string.IsNullOrWhiteSpace(item.Notes) ? null : item.Notes.Trim();
                    item.Place ??= new PlaceInfo();
                    item.Place.Name = string.IsNullOrWhiteSpace(item.Place.Name)
                        ? item.Title
                        : item.Place.Name.Trim();
                    item.Place.CanonicalName = string.IsNullOrWhiteSpace(item.Place.CanonicalName)
                        ? null
                        : item.Place.CanonicalName.Trim();
                    item.Place.Area = string.IsNullOrWhiteSpace(item.Place.Area) ? null : item.Place.Area.Trim();
                    item.Place.Address = string.IsNullOrWhiteSpace(item.Place.Address) ? null : item.Place.Address.Trim();
                    item.Place.MapQuery = string.IsNullOrWhiteSpace(item.Place.MapQuery) ? null : item.Place.MapQuery.Trim();
                }
            }

            return response;
        }

        private static string BuildFallbackAdvice(TravelRequest request)
        {
            return $"A {request.Preference} {request.Theme} itinerary in {request.Destination} with transfers matched to {request.LocalTravel}.";
        }

        private static string NormalizeDateSortKey(string? value)
        {
            if (
                DateOnly.TryParseExact(
                    value,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var parsed
                )
            )
            {
                return parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }

            return "9999-12-31";
        }

        private static string NormalizeDateValue(string? value, IReadOnlyList<string> expectedDates, int index)
        {
            if (
                DateOnly.TryParseExact(
                    value,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var parsed
                )
            )
            {
                return parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }

            return index >= 0 && index < expectedDates.Count
                ? expectedDates[index]
                : DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private static string NormalizeTimeSortKey(string? value)
        {
            if (
                TimeOnly.TryParseExact(
                    value,
                    "HH:mm",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var parsed
                )
            )
            {
                return parsed.ToString("HH:mm", CultureInfo.InvariantCulture);
            }

            return "99:99";
        }

        private static string NormalizeTimeValue(string? value)
        {
            if (
                TimeOnly.TryParseExact(
                    value,
                    "HH:mm",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var parsed
                )
            )
            {
                return parsed.ToString("HH:mm", CultureInfo.InvariantCulture);
            }

            return "12:00";
        }

        private static string BuildFallbackTransfer(TransportMode mode, string? area)
        {
            var areaText = string.IsNullOrWhiteSpace(area) ? "the next stop" : area.Trim();

            return mode switch
            {
                TransportMode.Walk => $"Walk within {areaText}.",
                TransportMode.Bus => $"Take a short bus ride toward {areaText}.",
                TransportMode.Train => $"Use a train connection toward {areaText}.",
                TransportMode.Taxi => $"Take a taxi to {areaText}.",
                TransportMode.Car => $"Drive to {areaText}.",
                TransportMode.Ferry => $"Take a ferry connection toward {areaText}.",
                TransportMode.CableCar => $"Use the cable car toward {areaText}.",
                TransportMode.Flight => $"Fly toward {areaText}.",
                _ => $"Continue to {areaText}."
            };
        }
    }
}
