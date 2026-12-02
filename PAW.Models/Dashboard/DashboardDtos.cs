using System.Text.Json.Serialization;
using PAW.Models.Exchange;

namespace PAW.Models.Dashboard;

/// <summary>Metadatos de una de las 10 APIs que consume el dashboard.</summary>
public class SourceInfo
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("category")] public string Category { get; set; } = ExportCategories.Default;
    [JsonPropertyName("mediaType")] public string MediaType { get; set; } = MediaTypes.Text;
    [JsonPropertyName("url")] public string Url { get; set; } = string.Empty;
    [JsonPropertyName("description")] public string Description { get; set; } = string.Empty;
    [JsonPropertyName("icon")] public string Icon { get; set; } = "📦";
    [JsonPropertyName("searchHint")] public string? SearchHint { get; set; }
    [JsonPropertyName("requiresKey")] public bool RequiresKey { get; set; }
    [JsonPropertyName("isConfigured")] public bool IsConfigured { get; set; } = true;
}

/// <summary>Favorito como lo devuelve la API: el item en formato común + metadatos.</summary>
public class FavoriteDTO
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("sourceId")] public string SourceId { get; set; } = string.Empty;
    [JsonPropertyName("sourceName")] public string SourceName { get; set; } = string.Empty;
    [JsonPropertyName("sourceUrl")] public string? SourceUrl { get; set; }
    [JsonPropertyName("mood")] public string? Mood { get; set; }
    [JsonPropertyName("origin")] public string Origin { get; set; } = FavoriteOrigins.Api;
    [JsonPropertyName("savedAt")] public DateTime SavedAt { get; set; }
    [JsonPropertyName("item")] public ExportItem Item { get; set; } = new();
}

/// <summary>Petición para guardar un item en favoritos.</summary>
public class FavoriteRequest
{
    [JsonPropertyName("source")] public ExportSource Source { get; set; } = new();
    [JsonPropertyName("item")] public ExportItem Item { get; set; } = new();
    [JsonPropertyName("mood")] public string? Mood { get; set; }
}

/// <summary>Resultado de importar un archivo .json en favoritos.</summary>
public class ImportResult
{
    [JsonPropertyName("added")] public int Added { get; set; }
    [JsonPropertyName("replaced")] public int Replaced { get; set; }
    [JsonPropertyName("total")] public int Total => Added + Replaced;
    [JsonPropertyName("errors")] public List<string> Errors { get; set; } = new();
    [JsonPropertyName("warnings")] public List<string> Warnings { get; set; } = new();
}

/// <summary>Fila que devuelve el procedimiento almacenado dbo.sp_GetFavoriteStats.</summary>
public class FavoriteStat
{
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    [JsonPropertyName("mediaType")] public string MediaType { get; set; } = string.Empty;
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("lastSavedAt")] public DateTime? LastSavedAt { get; set; }
}

/// <summary>Filtros avanzados de favoritos (funcionalidad especial del grupo).</summary>
public class FavoriteFilter
{
    public string? Q { get; set; }
    public string? Category { get; set; }
    public string? MediaType { get; set; }
    public string? SourceId { get; set; }
    public string? Mood { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }

    /// <summary>saved_desc (default), saved_asc, created_desc, created_asc, title, source.</summary>
    public string? Sort { get; set; }

    /// <summary>Arma el query string para pasar el filtro a la API.</summary>
    public string ToQueryString()
    {
        var parts = new List<string>();
        void Add(string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                parts.Add($"{key}={Uri.EscapeDataString(value)}");
        }

        Add("q", Q);
        Add("category", Category);
        Add("mediaType", MediaType);
        Add("sourceId", SourceId);
        Add("mood", Mood);
        Add("from", From?.ToString("yyyy-MM-dd"));
        Add("to", To?.ToString("yyyy-MM-dd"));
        Add("sort", Sort);
        return parts.Count == 0 ? string.Empty : "?" + string.Join("&", parts);
    }

    public bool HasAny =>
        !string.IsNullOrWhiteSpace(Q) || !string.IsNullOrWhiteSpace(Category) ||
        !string.IsNullOrWhiteSpace(MediaType) || !string.IsNullOrWhiteSpace(SourceId) ||
        !string.IsNullOrWhiteSpace(Mood) || From.HasValue || To.HasValue;
}

/// <summary>Resultado del Modo Mood: el mood elegido y un mix en formato común.</summary>
public class MoodMix
{
    [JsonPropertyName("mood")] public MoodInfo Mood { get; set; } = new();
    [JsonPropertyName("export")] public DashboardExport Export { get; set; } = new();
    [JsonPropertyName("failedSources")] public List<string> FailedSources { get; set; } = new();
}
