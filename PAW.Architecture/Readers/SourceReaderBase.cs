using System.Text.Json;
using APW.Architecture;
using PAW.Models.Exchange;

namespace PAW.Architecture.Readers;


/// Base de todos los lectores. Hace lo común (llamar a la URL y armar la fuente);
/// cada lector hijo solo implementa Parse(), que sabe leer su formato (JSON, XML...).
/// 
public abstract class SourceReaderBase : ISourceReader
{
    private readonly IRestProvider _rest;

    protected SourceReaderBase(IRestProvider rest)
    {
        _rest = rest;
    }

    public abstract string Id { get; }
    public abstract string Name { get; }
    public abstract string Url { get; }
    public abstract string Category { get; }

    public async Task<ExportSource> ReadAsync()
    {
        string raw = await _rest.GetAsync(Url, null);

        return new ExportSource
        {
            Id = Id,
            Name = Name,
            Url = Url,
            Category = Category,
            Items = Parse(raw)
        };
    }

    /// Convierte la respuesta cruda de la API en items del formato común.
    protected abstract List<ExportItem> Parse(string raw);

    /// Las fechas del formato siempre van en UTC (terminan en Z).
    protected static DateTime ToUtc(DateTimeOffset date) =>
        DateTime.SpecifyKind(date.UtcDateTime, DateTimeKind.Utc);

    /// Convierte un objeto a JsonElement para guardarlo en "data" (nunca como string).
    protected static JsonElement ToElement(object value) =>
        JsonSerializer.SerializeToElement(value);

    /// Solo deja pasar enlaces http/https; evita enlaces peligrosos como javascript:.
    protected static string? SafeUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? value
            : null;
}