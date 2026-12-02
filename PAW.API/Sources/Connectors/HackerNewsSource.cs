using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Sources.Connectors;

/// <summary>6. Hacker News (API de búsqueda de Algolia) — noticias de tecnología. Sin key.</summary>
public class HackerNewsSource(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    : ContentSourceBase(httpClientFactory, configuration)
{
    public override SourceInfo Info => new()
    {
        Id = "hacker-news",
        Name = "Hacker News",
        Category = "tecnologia",
        MediaType = MediaTypes.Text,
        Url = "https://hn.algolia.com/api/v1/search",
        Icon = "💻",
        Description = "Portada de Hacker News o búsqueda de historias.",
        SearchHint = "Ej: dotnet, AI, security"
    };

    public override async Task<ExportSource> FetchAsync(SourceQuery query, CancellationToken ct)
    {
        var limit = Clamp(query.Limit, 1, 30);
        var url = query.HasSearch
            ? $"https://hn.algolia.com/api/v1/search?query={Encode(query.SearchText)}&tags=story&hitsPerPage={limit}"
            : $"https://hn.algolia.com/api/v1/search?tags=front_page&hitsPerPage={limit}";

        using var doc = await GetJsonAsync(url, ct);

        var items = Array(doc.RootElement, "hits")
            .Where(hit => Str(hit, "objectID") is not null && Str(hit, "title") is not null)
            .Select(hit =>
            {
                var id = Str(hit, "objectID")!;
                return new ExportItem
                {
                    Id = ItemId(id),
                    Title = Str(hit, "title")!,
                    MediaType = MediaTypes.Text,
                    CreatedAt = ParseUtc(Str(hit, "created_at")) ?? Now(),
                    Category = "tecnologia",
                    // Las historias tipo "Ask HN" no tienen url externa: se enlaza al hilo.
                    Url = Str(hit, "url") ?? $"https://news.ycombinator.com/item?id={id}",
                    Thumbnail = null,
                    Description = $"{Num(hit, "points") ?? 0} puntos · {Num(hit, "num_comments") ?? 0} comentarios · por {Str(hit, "author")}",
                    // _highlightResult duplica todo el texto con marcas de búsqueda: no aporta.
                    Data = CloneWithout(hit, "_highlightResult")
                };
            });

        return CreateSource(items);
    }
}
