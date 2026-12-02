using System.Net.Http.Headers;
using APW.Architecture;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registro del RestProvider con IHttpClientFactory.</summary>
public static class RestProviderServiceExtensions
{
    /// <summary>
    /// Registra IRestProvider y su HttpClient con nombre. Cada HttpClient sale de la fábrica, que
    /// reutiliza las conexiones; en <paramref name="configure"/> se ponen headers comunes y timeout.
    /// </summary>
    public static IServiceCollection AddRestProvider(this IServiceCollection services, Action<HttpClient>? configure = null)
    {
        services.AddHttpClient(RestProvider.HttpClientName, client =>
        {
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            configure?.Invoke(client);
        });
        services.AddScoped<IRestProvider, RestProvider>();
        return services;
    }
}
