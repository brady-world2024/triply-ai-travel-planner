using Microsoft.Extensions.Logging.Abstractions;
using TriplyApi.Integrations.Common;
using TriplyApi.Integrations.TripGeneration;
using TriplyApi.Models;
using TriplyApi.Observability;
using TriplyApi.Services;
using TriplyApi.Services.TripGeneration;

namespace TriplyApi.Tests;

public sealed class TravelAdvisorServiceTests
{
    [Fact]
    public async Task GeminiFallbackResult_IsNormalizedIntoCanonicalTravelResponse()
    {
        var orchestrator = new FakeTripGenerationOrchestrator(
            new TripGenerationExecutionResult<TravelResponse>
            {
                Value = new TravelResponse
                {
                    Advice = "Fallback advice",
                    Itinerary =
                    [
                        new DayPlan
                        {
                            Day = 1,
                            Date = "2030-03-20",
                            Schedule =
                            [
                                new ScheduleItem
                                {
                                    Time = "09:00",
                                    Title = "Museum visit",
                                    Category = EventCategory.Landmark,
                                    TransportMode = TransportMode.Walk,
                                    Transfer = "Walk nearby.",
                                    DurationMinutes = 90,
                                    Place = new PlaceInfo
                                    {
                                        Name = "Te Papa Museum",
                                        CanonicalName = "Museum of New Zealand Te Papa Tongarewa",
                                        PlaceType = PlaceType.Museum
                                    }
                                }
                            ]
                        }
                    ]
                },
                ProviderName = TripGenerationProviderNames.Gemini,
                Model = "gemini-2.5-flash",
                FallbackUsed = true
            }
        );
        var sut = new TravelAdvisorService(
            orchestrator,
            NullLogger<TravelAdvisorService>.Instance,
            new TriplyMetrics()
        );

        var result = await sut.GetAdviceAsync(
            new TravelRequest
            {
                Destination = "Wellington",
                DepartTime = new DateTime(2030, 3, 20),
                ReturnTime = new DateTime(2030, 3, 20),
                Preference = Preference.CompactTravel,
                Theme = Theme.LeisureTravel,
                LocalTravel = LocalTravel.SelfDriving
            },
            CancellationToken.None
        );

        Assert.Equal("Fallback advice", result.Advice);
        Assert.Single(result.Itinerary);
        Assert.Single(result.Itinerary[0].Schedule);
        Assert.Equal("Te Papa Museum", result.Itinerary[0].Schedule[0].Place.Name);
        Assert.Equal(PlaceType.Museum, result.Itinerary[0].Schedule[0].Place.PlaceType);
        Assert.True(orchestrator.WasCalled);
    }

    [Fact]
    public async Task ProviderParseFailure_IsConvertedIntoControlledUnavailableException()
    {
        var orchestrator = new FakeTripGenerationOrchestrator(
            new ExternalServiceException(
                TripGenerationProviderNames.Gemini,
                "structured_trip_generation",
                ExternalFailureCategory.ResponseParseFailed,
                "Gemini returned invalid itinerary JSON."
            )
        );
        var sut = new TravelAdvisorService(
            orchestrator,
            NullLogger<TravelAdvisorService>.Instance,
            new TriplyMetrics()
        );

        var ex = await Assert.ThrowsAsync<TriplyApi.Errors.TripGenerationUnavailableException>(() =>
            sut.GetAdviceAsync(
                new TravelRequest
                {
                    Destination = "Wellington",
                    DepartTime = new DateTime(2030, 3, 20),
                    ReturnTime = new DateTime(2030, 3, 20),
                    Preference = Preference.CompactTravel,
                    Theme = Theme.LeisureTravel,
                    LocalTravel = LocalTravel.SelfDriving
                },
                CancellationToken.None
            ));

        Assert.NotNull(ex.ExternalFailure);
        Assert.Equal(TripGenerationProviderNames.Gemini, ex.ExternalFailure!.Provider);
        Assert.Equal(ExternalFailureCategory.ResponseParseFailed, ex.ExternalFailure.Category);
    }

    private sealed class FakeTripGenerationOrchestrator : ITripGenerationOrchestrator
    {
        private readonly TripGenerationExecutionResult<TravelResponse>? _result;
        private readonly ExternalServiceException? _failure;

        public FakeTripGenerationOrchestrator(TripGenerationExecutionResult<TravelResponse> result)
        {
            _result = result;
        }

        public FakeTripGenerationOrchestrator(ExternalServiceException failure)
        {
            _failure = failure;
        }

        public bool WasCalled { get; private set; }

        public Task<TripGenerationExecutionResult<T>> ExecuteAsync<T>(
            StructuredTripGenerationRequest request,
            Func<StructuredTripGenerationResult, T> materialize,
            CancellationToken ct
        )
        {
            WasCalled = true;

            if (_failure is not null)
            {
                throw _failure;
            }

            return Task.FromResult((TripGenerationExecutionResult<T>)(object)_result!);
        }
    }
}
