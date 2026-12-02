using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Sources.Connectors;

/// <summary>
/// 8. Cleveland Museum of Art — obras de arte de dominio público (CC0) con imagen. Sin key.
/// Reemplaza al Art Institute of Chicago, que en noviembre 2026 bloqueaba sus imágenes.
/// </summary>
public class ClevelandArtSource(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    : ContentSourceBase(httpClientFactory, configuration)
{
    public override SourceInfo Info => new()
    {
        Id = "cleveland-art",
        Name = "Cleveland Museum of Art",
        Category = "imagenes",
        MediaType = MediaTypes.Image,
        Url = "https://openaccess-api.clevelandart.org/api/artworks/",
        Icon = "🖼️",
        Description = "Obras de arte de dominio público, con imagen.",
        SearchHint = "Ej: monet, cat, night"
    };

    public override async Task<ExportSource> FetchAsync(SourceQuery query, CancellationToken ct)
    {
        var limit = Clamp(query.Limit, 1, 30);
        // has_image=1 y cc0=1: solo obras con imagen y de dominio público.
        // Sin búsqueda se salta a una posición al azar para que el contenido cambie.
        var url = $"https://openaccess-api.clevelandart.org/api/artworks/?has_image=1&cc0=1&limit={limit}";
        url += query.HasSearch
            ? $"&q={Encode(query.SearchText)}"
            : $"&skip={Random.Shared.Next(0, 3000)}";

        using var doc = await GetJsonAsync(url, ct);

        var items = Array(doc.RootElement, "data")
            .Where(art => PathStr(art, "images.web.url") is not null && Num(art, "id").HasValue)
            .Select(art =>
            {
                var artist = Array(art, "creators").Select(c => Str(c, "description")).FirstOrDefault(d => !string.IsNullOrWhiteSpace(d));
                return new ExportItem
                {
                    Id = ItemId(Num(art, "id")!.Value.ToString()),
                    Title = Str(art, "title") ?? "Obra sin título",
                    MediaType = MediaTypes.Image,
                    CreatedAt = Now(), // la fecha de la obra es texto libre ("c. 1890", "305–30 BCE"), va en description
                    Category = "imagenes",
                    Url = Str(art, "url"),
                    Thumbnail = PathStr(art, "images.web.url"),
                    Description = string.Join(" · ", new[] { artist, Str(art, "creation_date") }
                        .Where(p => !string.IsNullOrWhiteSpace(p))),
                    // La respuesta trae mucho texto (procedencia, exposiciones): se quitan los campos más pesados.
                    Data = CloneWithout(art, "provenance", "exhibitions", "citations", "fun_fact", "digital_description", "wall_description")
                };
            });

        return CreateSource(items);
    }
}
