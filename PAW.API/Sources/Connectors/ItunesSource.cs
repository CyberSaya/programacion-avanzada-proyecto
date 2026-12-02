using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Sources.Connectors;

/// <summary>
/// 10. iTunes Search — canciones con preview de audio de 30 segundos. Sin key.
/// Es la fuente que cubre el mediaType "audio": url es el archivo de preview reproducible.
/// </summary>
public class ItunesSource(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    : ContentSourceBase(httpClientFactory, configuration)
{
    public override SourceInfo Info => new()
    {
        Id = "itunes",
        Name = "iTunes Music",
        Category = "musica",
        MediaType = MediaTypes.Audio,
        Url = "https://itunes.apple.com/search",
        Icon = "🎵",
        Description = "Canciones con preview de audio de 30 segundos.",
        SearchHint = "Ej: Shakira, salsa, lofi"
    };

    public override async Task<ExportSource> FetchAsync(SourceQuery query, CancellationToken ct)
    {
        var limit = Clamp(query.Limit, 1, 30);
        var term = query.HasSearch ? query.SearchText : "top hits";
        var url = $"https://itunes.apple.com/search?term={Encode(term)}&media=music&entity=song&limit={limit}";

        using var doc = await GetJsonAsync(url, ct);

        var items = Array(doc.RootElement, "results")
            .Where(song => Str(song, "previewUrl") is not null && Num(song, "trackId").HasValue)
            .Select(song => new ExportItem
            {
                Id = ItemId(Num(song, "trackId")!.Value.ToString()),
                Title = $"{Str(song, "trackName")} — {Str(song, "artistName")}",
                MediaType = MediaTypes.Audio,
                CreatedAt = ParseUtc(Str(song, "releaseDate")) ?? Now(),
                Category = "musica",
                Url = Str(song, "previewUrl"),
                // La API da la portada en 100x100; la misma URL acepta otros tamaños.
                Thumbnail = Str(song, "artworkUrl100")?.Replace("100x100", "300x300"),
                Description = string.Join(" · ", new[] { Str(song, "collectionName"), Str(song, "primaryGenreName") }
                    .Where(p => !string.IsNullOrWhiteSpace(p))),
                Data = song.Clone()
            });

        return CreateSource(items);
    }
}
