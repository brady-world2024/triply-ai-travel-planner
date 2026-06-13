using Microsoft.Extensions.Options;

namespace TriplyApi.Integrations.Common;

public static class ExternalHttpClientBuilderExtensions
{
    public static IHttpClientBuilder AddExternalProviderResilience<TOptions>(
        this IHttpClientBuilder builder,
        string provider
    )
        where TOptions : ExternalProviderOptions
    {
        return builder.AddPolicyHandler((serviceProvider, _) =>
            ExternalHttpPolicyFactory.Create(
                provider,
                serviceProvider.GetRequiredService<IOptions<TOptions>>().Value,
                serviceProvider.GetRequiredService<ILoggerFactory>()
            ));
    }
}
