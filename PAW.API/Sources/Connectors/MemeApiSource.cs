using System.Text.Json;
using System.Text.RegularExpressions;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Sources.Connectors;

/// <summary>2. Meme API — memes de Reddit (meme-api.com). Sin key. La búsqueda es el nombre de un subreddit.</summary>
public class MemeApiSource(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    : ContentSourceBase(httpClientFactory, configuration)
{
    private static readonly Regex SubredditPattern = new("^[A-Za-z0-9_]{2,21}$", RegexOptions.Compiled);

    public override SourceInfo Info => new()
    {
        Id = "meme-api",
        Name = "Meme API (Reddit)",
        Category = "memes",
        MediaType = MediaTypes.Image,
        Url = "https://meme-api.com/gimme",
        Icon = "😂",
        Description = "Memes populares de subreddits.",
        SearchHint = "Nombre de subreddit: memes, ProgrammerHumor, aww"
    };

    public override async Task<ExportSource> FetchAsync(SourceQuery query, CancellationToken ct)
    {
        var subreddit = query.HasSearch && SubredditPattern.IsMatch(query.SearchText) ? query.SearchText : "memes";
        var count = Clamp(query.Limit, 2, 50); // con count = 1 la API cambia el formato de respuesta

        using var doc = await GetJsonAsync($"https://meme-api.com/gimme/{subreddit}/{count}", ct);

        // Normalmente viene { count, memes: [...] }, pero por si acaso se acepta un meme suelto.
        var memes = doc.RootElement.TryGetProperty("memes", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().ToList()
            : new List<JsonElement> { doc.RootElement };

        var items = memes
            .Where(m => !Bool(m, "nsfw") && !Bool(m, "spoiler") && Str(m, "url") is not null)
            .Select(m =>
            {
                var postLink = Str(m, "postLink") ?? Str(m, "url")!;
                var rawId = postLink.TrimEnd('/').Split('/').Last();
                var imageUrl = Str(m, "url")!;
                var previews = Array(m, "preview").Select(p => p.GetString()).Where(p => p is not null).ToList();

                return new ExportItem
                {
                    Id = ItemId(rawId),
                    Title = Str(m, "title") ?? "Meme",
                    MediaType = imageUrl.EndsWith(".gif", StringComparison.OrdinalIgnoreCase) ? MediaTypes.Gif : MediaTypes.Image,
                    CreatedAt = Now(), // la API no trae fecha de publicación
                    Category = "memes",
                    Url = postLink,
                    // Se usa una vista previa mediana para no cargar imágenes de 4K en la grilla.
                    Thumbnail = previews.Count >= 3 ? previews[2] : previews.LastOrDefault() ?? imageUrl,
                    Description = $"r/{Str(m, "subreddit")} · {Num(m, "ups") ?? 0:N0} votos · u/{Str(m, "author")}",
                    Data = m.Clone()
                };
            });

        return CreateSource(items);
    }
}
