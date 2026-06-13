using System.Threading;

namespace TriplyApi.Observability;

public sealed class AuthMetrics
{
    private long _unauthorizedCount;
    private long _forbiddenCount;

    public long UnauthorizedCount => Interlocked.Read(ref _unauthorizedCount);
    public long ForbiddenCount => Interlocked.Read(ref _forbiddenCount);

    public long IncrementUnauthorized() => Interlocked.Increment(ref _unauthorizedCount);
    public long IncrementForbidden() => Interlocked.Increment(ref _forbiddenCount);
}

