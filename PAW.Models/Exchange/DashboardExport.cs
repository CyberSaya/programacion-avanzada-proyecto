using System.Text.Json;
using System.Text.Json.Serialization;

namespace PAW.Models.Exchange;

// Formato común de intercambio del Dashboard PAW, versión 1.0 (Anexo B del documento acordado).
// Serializar/deserializar con DashboardExport.JsonOptions.
// Cambios respecto al anexo (no alteran el formato que se escribe):
//  - UtcDateTimeConverter: TODAS las fechas salen en ISO 8601 UTC con Z (regla 2), aunque vengan
//    de SQL Server con DateTimeKind.Unspecified.
//  - Lectura tolerante: se aceptan comas finales y comentarios en archivos de otros grupos.
public class DashboardExport
{
    public const string CurrentVersion = "1.0";

    [JsonPropertyName("version")]
    public string Version { get; set; } = CurrentVersion;

    [JsonPropertyName("exportedAt")]
    public DateTime? ExportedAt { get; set; }

    [JsonPropertyName("exportedBy")]
    public string? ExportedBy { get; set; }

    [JsonPropertyName("sources")]
    public List<ExportSource> Sources { get; set; } = new();

    public static readonly JsonSerializerOptions JsonOptions = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            // Al LEER se toleran comas finales y comentarios (no cambian los datos); al escribir nunca se generan.
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip
        };
        options.Converters.Add(new UtcDateTimeConverter());
        return options;
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static DashboardExport? FromJson(string json) =>
        JsonSerializer.Deserialize<DashboardExport>(json, JsonOptions);

    /// <summary>Total de items en todas las fuentes.</summary>
    [JsonIgnore]
    public int TotalItems => Sources.Sum(s => s.Items.Count);
}

public class ExportSource
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("url")]
    public string? Url { get; set; }

    /// <summary>Valores permitidos: ver ExportCategories.</summary>
    [JsonPropertyName("category")]
    public string? Category { get; set; }

    [JsonPropertyName("items")]
    public List<ExportItem> Items { get; set; } = new();
}

public class ExportItem
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    /// <summary>Valores permitidos: ver MediaTypes.</summary>
    [JsonPropertyName("mediaType")]
    public string MediaType { get; set; } = MediaTypes.Text;

    /// <summary>Siempre en UTC. Se serializa como ISO 8601 terminando en Z.</summary>
    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; }

    [JsonPropertyName("category")]
    public string? Category { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("thumbnail")]
    public string? Thumbnail { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    /// <summary>Respuesta original de la API, como objeto JSON (nunca como string).</summary>
    [JsonPropertyName("data")]
    public JsonElement? Data { get; set; }
}

public static class MediaTypes
{
    public const string Text = "text";
    public const string Image = "image";
    public const string Gif = "gif";
    public const string Video = "video";
    public const string Audio = "audio";

    public static readonly string[] All = { Text, Image, Gif, Video, Audio };
}

public static class ExportCategories
{
    public static readonly string[] All =
    {
        "noticias", "memes", "gifs", "imagenes", "videos", "musica", "libros",
        "clima", "deportes", "tecnologia", "entretenimiento", "finanzas", "ciencia", "otros"
    };

    public const string Default = "otros";
}
