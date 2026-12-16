using PAW.Architecture.Exchange;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.Web.Models;

public class DashboardViewModel
{
    public List<SourceInfo> Sources { get; set; } = new();
    public IReadOnlyList<MoodInfo> Moods { get; set; } = MoodCatalog.All;
    public string? ApiError { get; set; }

    /// <summary>Fuentes RSS agregadas por el Admin (solo se cargan si el usuario es Admin).</summary>
    public List<CustomSourceDTO> CustomSources { get; set; } = new();
    public string? CustomSourcesError { get; set; }
}

public class FavoritesViewModel
{
    public List<FavoriteDTO> Favorites { get; set; } = new();
    public List<FavoriteStat> Stats { get; set; } = new();
    public FavoriteFilter Filter { get; set; } = new();
    public List<SourceInfo> Sources { get; set; } = new();
    public string? Error { get; set; }
    public int TotalSaved => Stats.Sum(s => s.Total);
}

public class ImportViewModel
{
    public ExchangeValidationResult? Validation { get; set; }
    /// <summary>Token de la vista previa guardada en el servidor (para el botón "Guardar").</summary>
    public string? Token { get; set; }
    public string? FileName { get; set; }
    public ImportResult? Result { get; set; }
    public string? Error { get; set; }
}

/// <summary>Una tarjeta de media (partial _MediaCard).</summary>
public class MediaCardViewModel
{
    public ExportItem Item { get; set; } = new();
    public string SourceId { get; set; } = string.Empty;
    public string SourceName { get; set; } = string.Empty;
    public int? FavoriteId { get; set; }
    public string? Mood { get; set; }
    public string? Origin { get; set; }
    public DateTime? SavedAt { get; set; }
    public bool CanRemove { get; set; }
    public string? ReturnUrl { get; set; }
}

/// <summary>Petición del Modo Mood para guardar el mix completo en favoritos.</summary>
public class SaveMixRequest
{
    public string? Mood { get; set; }
    public DashboardExport Export { get; set; } = new();
}

/// <summary>Reglas para mostrar media de forma segura (también para archivos importados de otros grupos).</summary>
public static class MediaHelper
{
    /// <summary>Solo se aceptan enlaces http(s): un archivo importado podría traer "javascript:...".</summary>
    public static string? SafeUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? uri.ToString()
            : null;

    public static bool IsDirectVideo(string? url) =>
        SafeUrl(url) is { } u && new[] { ".mp4", ".webm", ".mov", ".m4v" }
            .Any(ext => new Uri(u).AbsolutePath.EndsWith(ext, StringComparison.OrdinalIgnoreCase));

    /// <summary>Devuelve la URL de embed para YouTube/Vimeo, o null si no es un video embebible.</summary>
    public static string? EmbedUrl(string? url)
    {
        if (SafeUrl(url) is not { } safe) return null;
        var uri = new Uri(safe);
        var host = uri.Host.Replace("www.", "");

        if (host is "youtube.com" or "youtube-nocookie.com" && uri.AbsolutePath.StartsWith("/embed/")) return safe;
        if (host == "youtube.com" && uri.AbsolutePath == "/watch")
        {
            var v = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query).TryGetValue("v", out var id) ? id.ToString() : null;
            return string.IsNullOrEmpty(v) ? null : $"https://www.youtube.com/embed/{v}";
        }
        if (host == "youtu.be") return $"https://www.youtube.com/embed{uri.AbsolutePath}";
        if (host == "player.vimeo.com") return safe;
        return null;
    }

    public static string? ImageSrc(ExportItem item) => SafeUrl(item.Thumbnail) ?? (item.MediaType is MediaTypes.Image or MediaTypes.Gif ? SafeUrl(item.Url) : null);

    public static string MediaTypeLabel(string mediaType) => mediaType switch
    {
        MediaTypes.Text => "Texto",
        MediaTypes.Image => "Imagen",
        MediaTypes.Gif => "GIF",
        MediaTypes.Video => "Video",
        MediaTypes.Audio => "Audio",
        _ => mediaType
    };

    public static string Icon(string mediaType) => mediaType switch
    {
        MediaTypes.Image => "🖼️",
        MediaTypes.Gif => "🎞️",
        MediaTypes.Video => "🎬",
        MediaTypes.Audio => "🎵",
        _ => "📝"
    };
}
