using System.Threading;
using System.Threading.Tasks;
using TriplyApi.Models;

namespace TriplyApi.Services;

public interface ITravelAdvisorService
{
    Task<TravelResponse> GetAdviceAsync(TravelRequest req, CancellationToken ct);
}