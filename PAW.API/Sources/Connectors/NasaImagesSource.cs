using System.Text.Json;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Sources.Connectors;

/// <summary>
/// 3. NASA Image and Video Library — fotos oficiales de la NASA con búsqueda. Sin key.
/// Reemplaza a NASA APOD, que en noviembre 2026 devolvía el logo de la NASA en lugar de las fotos.
/// </summary>
public class NasaImagesSource(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    : ContentSourceBase(httpClientFactory, configuration)
{
    // Temas para variar el contenido cuando el usuario no busca nada.
    private static readonly string[] DefaultTopics = { "nebula", "galaxy", "aurora", "mars", "saturn", "earth from space", "astronaut" };

    public override SourceInfo Info => new()
    {
        Id = "nasa-images",
        Name = "NASA Image Library",
        Category = "ciencia",
        MediaType = MediaTypes.Image,
        Url = "https://images-api.nasa.gov/search",
        Icon = "🔭",
        Description = "Fotos oficiales de la NASA: espacio, planetas y misiones.",
        SearchHint = "Ej: nebula, moon, apollo"
    };

    /// <summary>La búsqueda de la NASA a veces tarda más de 12 s.</summary>
    public override TimeSpan Timeout => TimeSpan.FromSeconds(25);

    public override async Task<ExportSource> FetchAsync(SourceQuery query, CancellationToken ct)
    {
        var limit = Clamp(query.Limit, 1, 30);
        var q = query.HasSearch ? query.SearchText : DefaultTopics[Random.Shared.Next(DefaultTopics.Length)];
        // Se piden de más porque algunos resultados no traen imagen.
        var url = $"https://images-api.nasa.gov/search?q={Encode(q)}&media_type=image&page_size={limit * 2}";

        using var doc = await GetJsonAsync(url, ct);
        var items = Path(doc.RootElement, "collection.items") is { ValueKind: JsonValueKind.Array } list
            ? list.EnumerateArray()
            : Enumerable.Empty<JsonElement>();

        var result = items
            .Select(Map)
            .Where(i => i is not null)
            .Select(i => i!)
            .Take(limit);

        return CreateSource(result);
    }

    private ExportItem? Map(JsonElement item)
    {
        var data = Array(item, "data").FirstOrDefault();
        var nasaId = Str(data, "nasa_id");
        if (nasaId is null) return null;

        var links = Array(item, "links").ToList();
        string? Link(string rel) => links.Where(l => Str(l, "rel") == rel).Select(l => Str(l, "href")).FirstOrDefault();
        var image = Link("alternate") ?? Link("preview"); // ~medium.jpg, o ~thumb.jpg si no hay
        if (image is null) return null;

        return new ExportItem
        {
            Id = ItemId(nasaId),
            Title = Str(data, "title") ?? nasaId,
            MediaType = MediaTypes.Image,
            CreatedAt = ParseUtc(Str(data, "date_created")) ?? Now(),
            Category = "ciencia",
            Url = $"https://images.nasa.gov/details/{Uri.EscapeDataString(nasaId)}",
            Thumbnail = image,
            Description = Truncate(Str(data, "description"), 280),
            // Se guarda data + links (el href de la colección no aporta nada al usuario).
            Data = CloneWithout(item, "href")
        };
    }
}
