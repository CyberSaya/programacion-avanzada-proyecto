using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Sources.Connectors;

/// <summary>1. GIPHY — GIFs animados. Requiere API key gratuita (developers.giphy.com).</summary>
public class GiphySource(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    : ContentSourceBase(httpClientFactory, configuration)
{
    public override SourceInfo Info => new()
    {
        Id = "giphy",
        Name = "GIPHY",
        Category = "gifs",
        MediaType = MediaTypes.Gif,
        Url = "https://api.giphy.com/v1/gifs",
        Icon = "🎞️",
        Description = "GIFs en tendencia o por búsqueda.",
        SearchHint = "Ej: cat, happy, dance",
        RequiresKey = true,
        IsConfigured = HasKey("Giphy")
    };

    public override async Task<ExportSource> FetchAsync(SourceQuery query, CancellationToken ct)
    {
        var key = RequireKey("Giphy");
        var limit = Clamp(query.Limit, 1, 30);
        var url = query.HasSearch
            ? $"https://api.giphy.com/v1/gifs/search?api_key={key}&q={Encode(query.SearchText)}&limit={limit}&rating=g&lang=es"
            : $"https://api.giphy.com/v1/gifs/trending?api_key={key}&limit={limit}&rating=g";

        using var doc = await GetJsonAsync(url, ct);

        var items = Array(doc.RootElement, "data")
            .Select(gif =>
            {
                var id = Str(gif, "id") ?? Guid.NewGuid().ToString("N");
                var title = Str(gif, "title");
                return new ExportItem
                {
                    Id = ItemId(id),
                    Title = string.IsNullOrWhiteSpace(title) ? "GIF sin título" : title.Trim(),
                    MediaType = MediaTypes.Gif,
                    // GIPHY usa "2013-03-21 20:08:58" o "0000-00-00 00:00:00" cuando no hay fecha.
                    CreatedAt = ParseUtc(Str(gif, "import_datetime")) ?? ParseUtc(Str(gif, "trending_datetime")) ?? Now(),
                    Category = "gifs",
                    Url = Str(gif, "url"),
                    Thumbnail = PathStr(gif, "images.fixed_width.url") ?? PathStr(gif, "images.original.url"),
                    Description = Str(gif, "username") is { Length: > 0 } user ? $"Por @{user}" : null,
                    // Se quitan los datos de analítica (URLs de tracking que no aportan al contenido).
                    Data = CloneWithout(gif, "analytics", "analytics_response_payload")
                };
            });

        return CreateSource(items);
    }
}
