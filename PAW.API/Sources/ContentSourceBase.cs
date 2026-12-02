using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Sources;

/// <summary>
/// Código común a todos los conectores: llamada HTTP, manejo de errores, lectura de API keys
/// y helpers para leer JSON. Cada conector solo implementa la URL y el mapeo.
/// </summary>
public abstract class ContentSourceBase(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    : IContentSource
{
    /// <summary>Nombre del HttpClient registrado en Program.cs (timeout y User-Agent comunes).</summary>
    public const string HttpClientName = "content-sources";

    public abstract SourceInfo Info { get; }

    /// <summary>10 minutos por defecto; una fuente puede pedir más si sus términos lo exigen.</summary>
    public virtual TimeSpan CacheDuration => TimeSpan.FromMinutes(10);

    /// <summary>Cuánto se espera la respuesta. 12 s por defecto; una API lenta puede pedir más.</summary>
    public virtual TimeSpan Timeout => TimeSpan.FromSeconds(12);

    public abstract Task<ExportSource> FetchAsync(SourceQuery query, CancellationToken ct);

    // ---------- HTTP ----------

    protected async Task<JsonDocument> GetJsonAsync(string url, CancellationToken ct,
        Action<HttpRequestMessage>? configure = null, bool allowErrorStatus = false)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        configure?.Invoke(request);

        var client = httpClientFactory.CreateClient(HttpClientName);

        // Timeout propio de cada fuente (el HttpClient compartido tiene uno más largo como tope).
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, timeout.Token);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new ContentSourceException(Info.Id, $"{Info.Name} no respondió a tiempo.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ContentSourceException(Info.Id, $"No se pudo conectar con {Info.Name}.", ex);
        }

        using (response)
        {
            string body;
            try
            {
                body = await response.Content.ReadAsStringAsync(timeout.Token);
            }
            catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
            {
                throw new ContentSourceException(Info.Id, $"{Info.Name} no respondió a tiempo.", ex);
            }

            if (!response.IsSuccessStatusCode && !allowErrorStatus)
            {
                var status = (int)response.StatusCode;
                var hint = status is 401 or 403 ? " Revise la API key." : status == 429 ? " Se alcanzó el límite de consultas, intente de nuevo en un rato." : "";
                throw new ContentSourceException(Info.Id, $"{Info.Name} respondió {status}.{hint}", upstreamStatusCode: status);
            }

            try
            {
                return JsonDocument.Parse(body);
            }
            catch (JsonException ex)
            {
                throw new ContentSourceException(Info.Id, $"{Info.Name} devolvió una respuesta que no es JSON.", ex);
            }
        }
    }

    // ---------- Configuración ----------

    protected bool HasKey(string name) => !string.IsNullOrWhiteSpace(configuration[$"ApiKeys:{name}"]);

    protected string RequireKey(string name)
    {
        var key = configuration[$"ApiKeys:{name}"];
        if (string.IsNullOrWhiteSpace(key))
            throw new ContentSourceException(Info.Id,
                $"Falta la API key de {Info.Name}. Configúrela en ApiKeys:{name} (ver README).",
                isConfigurationError: true);
        return key;
    }

    protected string? ConfigValue(string name) => configuration[$"ApiKeys:{name}"];

    // ---------- Formato común ----------

    protected ExportSource CreateSource(IEnumerable<ExportItem> items) => new()
    {
        Id = Info.Id,
        Name = Info.Name,
        Url = Info.Url,
        Category = Info.Category,
        Items = items.ToList()
    };

    /// <summary>Id del item: prefijo de la fuente + id original (ej. giphy-abc123).</summary>
    protected string ItemId(string rawId) => $"{Info.Id}-{rawId}";

    protected static string Encode(string value) => Uri.EscapeDataString(value);

    protected static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(max, value));

    // ---------- Helpers para leer JSON ----------

    protected static string? Str(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    protected static long? Num(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt64(out var number)
            ? number
            : null;

    protected static bool Bool(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    /// <summary>Lee una ruta tipo "images.fixed_width.url".</summary>
    protected static JsonElement? Path(JsonElement element, string path)
    {
        var current = element;
        foreach (var part in path.Split('.'))
        {
            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(part, out current))
                return null;
        }
        return current;
    }

    protected static string? PathStr(JsonElement element, string path) =>
        Path(element, path) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    protected static IEnumerable<JsonElement> Array(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
            : Enumerable.Empty<JsonElement>();

    /// <summary>Convierte una fecha de la API a UTC. Si no se puede, devuelve null.</summary>
    protected static DateTime? ParseUtc(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return DateTime.TryParse(value, CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var date)
            ? DateTime.SpecifyKind(date, DateTimeKind.Utc)
            : null;
    }

    /// <summary>Hora actual en UTC sin fracciones de segundo. Se usa cuando la API no trae fecha.</summary>
    protected static DateTime Now() =>
        new(DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, DateTimeKind.Utc);

    protected static string? Truncate(string? text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Trim();
        return text.Length <= max ? text : text[..(max - 1)].TrimEnd() + "…";
    }

    /// <summary>Copia del elemento sin ciertas propiedades (ej. datos de analítica o highlights pesados).</summary>
    protected static JsonElement CloneWithout(JsonElement element, params string[] propertiesToRemove)
    {
        if (JsonNode.Parse(element.GetRawText()) is not JsonObject node)
            return element.Clone();

        foreach (var property in propertiesToRemove)
            node.Remove(property);

        using var doc = JsonDocument.Parse(node.ToJsonString());
        return doc.RootElement.Clone();
    }
}
