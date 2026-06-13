using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;
using TriplyApi.Configuration;

namespace TriplyApi.Observability;

public sealed class PostgresReadinessHealthCheck : IHealthCheck
{
    private readonly IConfiguration _configuration;

    public PostgresReadinessHealthCheck(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var connectionString = DatabaseConnectionStringResolver.Resolve(_configuration);
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "select 1";
            await command.ExecuteScalarAsync(cancellationToken);

            return HealthCheckResult.Healthy("PostgreSQL connection is ready.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL readiness check failed.", ex);
        }
    }
}
