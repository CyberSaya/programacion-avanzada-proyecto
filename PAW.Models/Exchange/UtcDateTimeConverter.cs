using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PAW.Models.Exchange;

/// <summary>
/// Escribe y lee fechas siempre como ISO 8601 en UTC con sufijo Z (ej. 2026-10-14T18:30:00Z).
/// System.Text.Json lo aplica también a DateTime? automáticamente.
/// </summary>
public class UtcDateTimeConverter : JsonConverter<DateTime>
{
    public const string Format = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        if (string.IsNullOrWhiteSpace(text))
            throw new JsonException("La fecha viene vacía.");

        if (!TryParseUtc(text, out var value))
            throw new JsonException($"La fecha '{text}' no es ISO 8601.");

        return value;
    }

    /// <summary>
    /// Lee una fecha ISO 8601 a UTC. El schema permite cualquier cantidad de decimales en los
    /// segundos (\.\d+), pero .NET solo soporta 7: los sobrantes se recortan para no rechazar
    /// un archivo válido de otro grupo (ej. 2026-10-14T18:30:00.123456789Z).
    /// </summary>
    public static bool TryParseUtc(string? text, out DateTime value)
    {
        value = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        text = LongFraction.Replace(text.Trim(), m => m.Groups[1].Value);

        if (!DateTime.TryParse(text, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed))
            return false;

        value = DateTime.SpecifyKind(parsed, DateTimeKind.Utc);
        return true;
    }

    private static readonly System.Text.RegularExpressions.Regex LongFraction =
        new(@"(\.\d{7})\d+", System.Text.RegularExpressions.RegexOptions.Compiled);

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(ToUtc(value).ToString(Format, CultureInfo.InvariantCulture));
    }

    /// <summary>Normaliza cualquier DateTime a UTC. Unspecified se asume UTC (así se guarda en BD).</summary>
    public static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
