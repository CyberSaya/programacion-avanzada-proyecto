using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Sources.Connectors;

/// <summary>4. Open Library — libros (Internet Archive). Sin key.</summary>
public class OpenLibrarySource(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    : ContentSourceBase(httpClientFactory, configuration)
{
    public override SourceInfo Info => new()
    {
        Id = "open-library",
        Name = "Open Library",
        Category = "libros",
        MediaType = MediaTypes.Text,
        Url = "https://openlibrary.org/search.json",
        Icon = "📚",
        Description = "Libros con portada, autor y año.",
        SearchHint = "Ej: Gabriel García Márquez, ciencia, python"
    };

    public override async Task<ExportSource> FetchAsync(SourceQuery query, CancellationToken ct)
    {
        var limit = Clamp(query.Limit, 1, 30);
        var q = query.HasSearch ? query.SearchText : "fiction";
        // Se piden el doble porque luego se priorizan los libros que tienen portada.
        var url = $"https://openlibrary.org/search.json?q={Encode(q)}&limit={limit * 2}" +
                  "&fields=key,title,author_name,first_publish_year,cover_i,edition_count";

        using var doc = await GetJsonAsync(url, ct);

        var items = Array(doc.RootElement, "docs")
            .Where(b => Str(b, "key") is not null && Str(b, "title") is not null)
            .OrderByDescending(b => Num(b, "cover_i").HasValue)
            .Take(limit)
            .Select(book =>
            {
                var key = Str(book, "key")!;                       // "/works/OL45804W"
                var author = Array(book, "author_name").Select(a => a.GetString()).FirstOrDefault();
                var year = Num(book, "first_publish_year");
                var cover = Num(book, "cover_i");

                return new ExportItem
                {
                    Id = ItemId(key.Split('/').Last()),
                    Title = Str(book, "title")!,
                    MediaType = MediaTypes.Text,
                    // La API solo da el año de primera publicación: se usa el 1 de enero de ese año.
                    CreatedAt = year is >= 1 and <= 9999 ? new DateTime((int)year, 1, 1, 0, 0, 0, DateTimeKind.Utc) : Now(),
                    Category = "libros",
                    Url = $"https://openlibrary.org{key}",
                    Thumbnail = cover.HasValue ? $"https://covers.openlibrary.org/b/id/{cover}-M.jpg" : null,
                    Description = string.Join(" · ", new[]
                    {
                        author is null ? null : $"Autor: {author}",
                        year is null ? null : $"Publicado en {year}",
                        Num(book, "edition_count") is { } editions ? $"{editions} ediciones" : null
                    }.Where(p => p is not null)),
                    Data = book.Clone()
                };
            });

        return CreateSource(items);
    }
}
