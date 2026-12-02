namespace PAW.API.Sources;

/// <summary>
/// Excepción personalizada: una API externa falló (no responde, devuelve error o falta su key).
/// La API la traduce a un ProblemDetails 502/503 con un mensaje claro para el usuario.
/// </summary>
public class ContentSourceException : Exception
{
    public string SourceId { get; }
    public int? UpstreamStatusCode { get; }

    /// <summary>True cuando el problema es de configuración (falta API key), no de la API externa.</summary>
    public bool IsConfigurationError { get; }

    public ContentSourceException(string sourceId, string message, Exception? inner = null,
        int? upstreamStatusCode = null, bool isConfigurationError = false)
        : base(message, inner)
    {
        SourceId = sourceId;
        UpstreamStatusCode = upstreamStatusCode;
        IsConfigurationError = isConfigurationError;
    }
}
