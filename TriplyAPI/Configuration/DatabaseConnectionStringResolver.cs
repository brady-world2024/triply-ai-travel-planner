using Microsoft.Extensions.Configuration;
using Npgsql;

namespace TriplyApi.Configuration;

public static class DatabaseConnectionStringResolver
{
    public static string Resolve(IConfiguration configuration)
    {
        var explicitConnectionString = configuration.GetConnectionString("TriplyDb");
        if (!string.IsNullOrWhiteSpace(explicitConnectionString))
        {
            return explicitConnectionString;
        }

        var host = FirstNonEmpty(
            configuration["Database:Host"],
            configuration["POSTGRES_HOST"],
            "localhost"
        );
        var port = configuration.GetValue<int?>("Database:Port")
            ?? configuration.GetValue<int?>("POSTGRES_PORT")
            ?? 5432;
        var database = FirstNonEmpty(
            configuration["Database:Name"],
            configuration["POSTGRES_DB"],
            "triply"
        );
        var username = FirstNonEmpty(
            configuration["Database:Username"],
            configuration["POSTGRES_USER"],
            "triply"
        );
        var password = FirstNonEmpty(
            configuration["Database:Password"],
            configuration["POSTGRES_PASSWORD"],
            configuration["DB_PASSWORD"]
        );

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Missing database password. Set TRIPLY_POSTGRES_PASSWORD, TRIPLY_Database__Password, or TRIPLY_ConnectionStrings__TriplyDb."
            );
        }

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = host,
            Port = port,
            Database = database,
            Username = username,
            Password = password
        };

        return builder.ConnectionString;
    }

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return string.Empty;
    }
}
