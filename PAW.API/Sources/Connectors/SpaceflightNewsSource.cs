using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Sources.Connectors;

/// <summary>5. Spaceflight News API — noticias del espacio, ordenadas por fecha. Sin key.</summary>
public class SpaceflightNewsSource(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    : ContentSourceBase(httpClientFactory, configuration)
{
    public override SourceInfo Info => new()
    {
        Id = "spaceflight-news",
        Name = "Spaceflight News",
        Category = "noticias",
        MediaType = MediaTypes.Text,
        Url = "https://api.spaceflightnewsapi.net/v4/articles/",
        Icon = "🚀",
        Description = "Noticias recientes de exploración espacial.",
        SearchHint = "Ej: SpaceX, Artemis, Mars"
    };

    public override async Task<ExportSource> FetchAsync(SourceQuery query, CancellationToken ct)
    {
        var limit = Clamp(query.Limit, 1, 30);
        var url = $"https://api.spaceflightnewsapi.net/v4/articles/?limit={limit}&ordering=-published_at";
        if (query.HasSearch) url += $"&search={Encode(query.SearchText)}";

        using var doc = await GetJsonAsync(url, ct);

        var items = Array(doc.RootElement, "results").Select(article => new ExportItem
        {
            Id = ItemId((Num(article, "id") ?? 0).ToString()),
            Title = Str(article, "title") ?? "Noticia",
            MediaType = MediaTypes.Text,
            CreatedAt = ParseUtc(Str(article, "published_at")) ?? Now(),
            Category = "noticias",
            Url = Str(article, "url"),
            Thumbnail = Str(article, "image_url"),
            Description = Truncate($"{Str(article, "news_site")}: {Str(article, "summary")}", 280),
            Data = article.Clone()
        });

        return CreateSource(items);
    }
}
