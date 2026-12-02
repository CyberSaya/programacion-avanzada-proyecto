using System.Globalization;
using System.Text.Json;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Sources.Connectors;

/// <summary>
/// 7. Pixabay Videos — videos libres de uso. Requiere API key gratuita (pixabay.com/api/docs).
/// Reemplaza a Pexels, que pausó la entrega de keys nuevas en noviembre 2026.
/// Decisión de formato: url es el archivo .mp4 reproducible (así cualquier grupo lo puede
/// reproducir sin conocer la API) y la página de Pixabay queda en data.pageURL.
/// </summary>
public class PixabayVideosSource(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    : ContentSourceBase(httpClientFactory, configuration)
{
    public override SourceInfo Info => new()
    {
        Id = "pixabay-videos",
        Name = "Pixabay Videos",
        Category = "videos",
        MediaType = MediaTypes.Video,
        Url = "https://pixabay.com/api/videos/",
        Icon = "🎬",
        Description = "Videos cortos libres de uso.",
        SearchHint = "Ej: beach, coffee, city",
        RequiresKey = true,
        IsConfigured = HasKey("Pixabay")
    };

    /// <summary>Los términos de Pixabay piden guardar las respuestas en caché 24 horas.</summary>
    public override TimeSpan CacheDuration => TimeSpan.FromHours(24);

    public override async Task<ExportSource> FetchAsync(SourceQuery query, CancellationToken ct)
    {
        var key = RequireKey("Pixabay");
        var limit = Clamp(query.Limit, 3, 30); // la API exige per_page entre 3 y 200
        var q = query.HasSearch ? query.SearchText : "nature";
        var url = $"https://pixabay.com/api/videos/?key={Encode(key)}&q={Encode(q)}&per_page={limit}&safesearch=true&video_type=film";

        using var doc = await GetJsonAsync(url, ct);

        var items = Array(doc.RootElement, "hits")
            .Select(video => (video, file: PickFile(video)))
            .Where(x => x.file is not null)
            .Select(x =>
            {
                var (video, file) = x;
                var id = (Num(video, "id") ?? 0).ToString();
                var author = Str(video, "user") ?? "Pixabay";

                return new ExportItem
                {
                    Id = ItemId(id),
                    Title = TitleFromTags(Str(video, "tags")) ?? $"Video de {author}",
                    MediaType = MediaTypes.Video,
                    CreatedAt = Now(), // Pixabay no expone fecha de publicación
                    Category = "videos",
                    Url = file.Value.Url,
                    Thumbnail = file.Value.Thumbnail,
                    Description = $"{Num(video, "duration") ?? 0} s · Video de {author} en Pixabay",
                    Data = video.Clone()
                };
            });

        return CreateSource(items);
    }

    /// <summary>Elige la versión más liviana que tenga URL (tiny ≈ 960x540, luego small, medium).</summary>
    private static (string Url, string? Thumbnail)? PickFile(JsonElement video)
    {
        foreach (var size in new[] { "tiny", "small", "medium" })
        {
            var link = PathStr(video, $"videos.{size}.url");
            if (!string.IsNullOrWhiteSpace(link))
                return (link, PathStr(video, $"videos.{size}.thumbnail"));
        }
        return null;
    }

    /// <summary>"ocean, waves, beach" → "Ocean, waves, beach".</summary>
    private static string? TitleFromTags(string? tags)
    {
        if (string.IsNullOrWhiteSpace(tags)) return null;
        var text = tags.Trim();
        return CultureInfo.InvariantCulture.TextInfo.ToUpper(text[0]) + text[1..];
    }
}
