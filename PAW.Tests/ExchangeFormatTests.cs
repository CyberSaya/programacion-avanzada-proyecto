using System.Text.Json;
using PAW.Architecture.Exchange;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.Tests;

/// <summary>
/// Pruebas del formato común v1.0: el validador debe aceptar y rechazar lo mismo que el
/// JSON Schema del Anexo A, y el export debe producir archivos que el validador acepte.
/// </summary>
public class ExchangeFormatTests
{
    // Ejemplo completo de la sección 7 del documento (debe pasar la validación).
    private const string DocumentExample = """
    {
      "version": "1.0",
      "exportedAt": "2026-10-14T22:00:00Z",
      "exportedBy": "Grupo de ejemplo",
      "sources": [
        {
          "id": "hacienda-tc", "name": "Tipo de cambio Hacienda",
          "url": "https://api.hacienda.go.cr/indicadores/tc", "category": "finanzas",
          "items": [ {
            "id": "tc-2026-10-14", "title": "Dólar: compra ₡449,11 / venta ₡454,48",
            "mediaType": "text", "createdAt": "2026-10-14T06:00:00Z",
            "url": "https://api.hacienda.go.cr/indicadores/tc", "thumbnail": null,
            "description": "Tipo de cambio de referencia del día",
            "data": { "dolar": { "venta": { "fecha": "2026-10-14", "valor": 454.48 } } }
          } ]
        },
        {
          "id": "giphy", "name": "GIPHY", "url": "https://api.giphy.com/v1/gifs/trending", "category": "gifs",
          "items": [ {
            "id": "giphy-abc123", "title": "Gato bailando", "mediaType": "gif",
            "createdAt": "2026-10-12T15:20:00Z", "url": "https://giphy.com/gifs/abc123",
            "thumbnail": "https://media.giphy.com/media/abc123/200w.gif", "description": null,
            "data": { "id": "abc123", "type": "gif", "rating": "g" }
          } ]
        },
        {
          "id": "reddit-memes", "name": "Reddit r/memes", "url": "https://www.reddit.com/r/memes/top.json", "category": "memes",
          "items": [ {
            "id": "reddit-1x2y3z", "title": "Cuando compila a la primera", "mediaType": "image",
            "createdAt": "2026-10-13T09:45:00Z", "category": "memes",
            "url": "https://www.reddit.com/r/memes/comments/1x2y3z", "thumbnail": "https://i.redd.it/1x2y3z.jpg",
            "description": null, "data": { "id": "1x2y3z", "subreddit": "memes", "ups": 15230 }
          } ]
        }
      ]
    }
    """;

    private static string MinimalWith(string itemJson) =>
        $$"""{ "version": "1.0", "sources": [ { "id": "test", "name": "Test", "items": [ {{itemJson}} ] } ] }""";

    [Fact]
    public void DocumentExample_IsValid()
    {
        var result = DashboardExportValidator.Validate(DocumentExample);

        Assert.True(result.IsValid, string.Join(" | ", result.Errors));
        Assert.NotNull(result.Export);
        Assert.Equal(3, result.Export!.Sources.Count);
        Assert.Equal(3, result.Export.TotalItems);
    }

    [Fact]
    public void OnlyRequiredFields_IsValid()
    {
        var json = MinimalWith("""{ "id": "1", "title": "Hola", "mediaType": "text", "createdAt": "2026-10-14T18:30:00Z" }""");
        Assert.True(DashboardExportValidator.Validate(json).IsValid);
    }

    [Fact]
    public void DataAsString_IsRejected()
    {
        var json = MinimalWith("""{ "id": "1", "title": "A", "mediaType": "text", "createdAt": "2026-10-14T18:30:00Z", "data": "{\"title\":\"A\"}" }""");
        var result = DashboardExportValidator.Validate(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("data"));
    }

    [Theory]
    [InlineData("14/10/2026")]
    [InlineData("2026-10-14T18:30:00")]        // sin Z
    [InlineData("2026-10-14T18:30:00-06:00")]  // hora local
    public void DateNotIsoUtc_IsRejected(string date)
    {
        var json = MinimalWith($$"""{ "id": "1", "title": "A", "mediaType": "text", "createdAt": "{{date}}" }""");
        Assert.False(DashboardExportValidator.Validate(json).IsValid);
    }

    [Fact]
    public void DateWithFraction_IsAccepted()
    {
        var json = MinimalWith("""{ "id": "1", "title": "A", "mediaType": "text", "createdAt": "2026-10-14T18:30:00.123Z" }""");
        Assert.True(DashboardExportValidator.Validate(json).IsValid);
    }

    [Fact]
    public void DateWithManyFractionDigits_IsReadCorrectly()
    {
        // El schema permite \.\d+ y .NET solo lee 7 decimales: no debe rechazarse un archivo válido.
        var json = MinimalWith("""{ "id": "1", "title": "A", "mediaType": "text", "createdAt": "2026-10-14T18:30:00.123456789012Z" }""");
        var result = DashboardExportValidator.Validate(json);

        Assert.True(result.IsValid, string.Join(" | ", result.Errors));
        Assert.Equal(new DateTime(2026, 10, 14, 18, 30, 0, DateTimeKind.Utc).AddTicks(1234567),
            result.Export!.Sources[0].Items[0].CreatedAt);
    }

    [Fact]
    public void TrailingCommasCommentsAndBom_AreTolerated()
    {
        var json = "﻿" + """
        {
          // archivo editado a mano por otro grupo
          "version": "1.0",
          "sources": [ { "id": "x", "name": "X", "items": [
            { "id": "1", "title": "A", "mediaType": "text", "createdAt": "2026-10-14T18:30:00Z", },
          ], }, ],
        }
        """;
        var result = DashboardExportValidator.Validate(json);

        Assert.True(result.IsValid, string.Join(" | ", result.Errors));
        Assert.Equal(1, result.Export!.TotalItems);
    }

    [Fact]
    public void LongTextsAndNulls_AreValid()
    {
        var longTitle = new string('a', 5000);
        var json = MinimalWith($$"""{ "id": "1", "title": "{{longTitle}}", "mediaType": "video", "createdAt": "2026-10-14T18:30:00Z", "url": null, "thumbnail": null, "description": null, "category": null, "data": null }""");
        Assert.True(DashboardExportValidator.Validate(json).IsValid);
    }

    [Theory]
    [InlineData("Imagen")]
    [InlineData("IMAGE")]
    [InlineData("picture")]
    public void MediaTypeOutsideList_IsRejected(string mediaType)
    {
        var json = MinimalWith($$"""{ "id": "1", "title": "A", "mediaType": "{{mediaType}}", "createdAt": "2026-10-14T18:30:00Z" }""");
        Assert.False(DashboardExportValidator.Validate(json).IsValid);
    }

    [Fact]
    public void CategoryOutsideList_IsRejected()
    {
        var json = MinimalWith("""{ "id": "1", "title": "A", "mediaType": "text", "createdAt": "2026-10-14T18:30:00Z", "category": "Noticias" }""");
        Assert.False(DashboardExportValidator.Validate(json).IsValid);
    }

    [Fact]
    public void MissingTitle_IsRejected()
    {
        var json = MinimalWith("""{ "id": "1", "mediaType": "text", "createdAt": "2026-10-14T18:30:00Z" }""");
        Assert.False(DashboardExportValidator.Validate(json).IsValid);
    }

    [Fact]
    public void OtherVersion_IsRejected()
    {
        var json = """{ "version": "2.0", "sources": [] }""";
        var result = DashboardExportValidator.Validate(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("2.0"));
    }

    [Fact]
    public void SourceIdWithUppercase_IsRejected()
    {
        var json = """{ "version": "1.0", "sources": [ { "id": "Reddit Memes", "name": "R", "items": [] } ] }""";
        Assert.False(DashboardExportValidator.Validate(json).IsValid);
    }

    [Fact]
    public void UnknownFields_AreIgnored()
    {
        var json = """
        { "version": "1.0", "campoNuevo": 1,
          "sources": [ { "id": "x", "name": "X", "otro": true,
            "items": [ { "id": "1", "title": "A", "mediaType": "text", "createdAt": "2026-10-14T18:30:00Z", "rating": 5 } ] } ] }
        """;
        Assert.True(DashboardExportValidator.Validate(json).IsValid);
    }

    [Fact]
    public void DuplicatedItemId_IsWarningNotError()
    {
        var item = """{ "id": "1", "title": "A", "mediaType": "text", "createdAt": "2026-10-14T18:30:00Z" }""";
        var json = $$"""{ "version": "1.0", "sources": [ { "id": "x", "name": "X", "items": [ {{item}}, {{item}} ] } ] }""";
        var result = DashboardExportValidator.Validate(json);

        Assert.True(result.IsValid);
        Assert.Single(result.Warnings);
    }

    [Fact]
    public void InvalidJson_IsRejected()
    {
        Assert.False(DashboardExportValidator.Validate("{ version: 1.0 ").IsValid);
        Assert.False(DashboardExportValidator.Validate("").IsValid);
    }

    [Fact]
    public void Export_WritesUtcDatesWithZ_EvenFromUnspecifiedKind()
    {
        var export = new DashboardExport
        {
            ExportedAt = new DateTime(2026, 11, 22, 10, 0, 0, DateTimeKind.Unspecified), // como viene de SQL Server
            Sources = { new ExportSource { Id = "x", Name = "X", Items = { new ExportItem
            {
                Id = "1", Title = "A", MediaType = MediaTypes.Text,
                CreatedAt = new DateTime(2026, 10, 14, 18, 30, 0, DateTimeKind.Unspecified)
            } } } }
        };

        var json = export.ToJson();

        Assert.Contains("\"2026-10-14T18:30:00Z\"", json);
        Assert.Contains("\"2026-11-22T10:00:00Z\"", json);
        Assert.True(DashboardExportValidator.Validate(json).IsValid);
    }

    [Fact]
    public void Export_KeepsAccentsReadable()
    {
        var export = new DashboardExport
        {
            Sources = { new ExportSource { Id = "x", Name = "Canción", Items = { new ExportItem
                { Id = "1", Title = "Año ñandú", MediaType = MediaTypes.Text, CreatedAt = DateTime.UtcNow } } } }
        };
        Assert.Contains("Año ñandú", export.ToJson());
    }

    [Fact]
    public void Favorite_RoundTrip_KeepsDataAsObject()
    {
        var source = new ExportSource { Id = "giphy", Name = "GIPHY", Category = "gifs" };
        using var doc = JsonDocument.Parse("""{ "id": "abc", "rating": "g" }""");
        var item = new ExportItem
        {
            Id = "giphy-abc", Title = "Gato", MediaType = MediaTypes.Gif,
            CreatedAt = new DateTime(2026, 10, 12, 15, 20, 0, DateTimeKind.Utc),
            Data = doc.RootElement.Clone()
        };

        var favorite = FavoriteMapper.FromExportItem(source, item, "user-1", FavoriteOrigins.Api);
        var export = FavoriteMapper.ToExport(new[] { favorite }, "Test");
        var json = export.ToJson();

        Assert.Equal("gifs", favorite.Category); // hereda la categoría de la fuente
        Assert.Contains("\"rating\": \"g\"", json);
        Assert.DoesNotContain("\"data\": \"", json); // data nunca como string
        Assert.True(DashboardExportValidator.Validate(json).IsValid);
    }

    [Fact]
    public void MoodCatalog_HasQueriesForAllTenSources()
    {
        var sourceIds = new[]
        {
            "giphy", "meme-api", "nasa-images", "open-library", "spaceflight-news",
            "hacker-news", "pixabay-videos", "cleveland-art", "jokeapi", "itunes"
        };

        foreach (var mood in MoodCatalog.All)
            foreach (var id in sourceIds)
                Assert.True(mood.Queries.ContainsKey(id), $"El mood {mood.Id} no tiene búsqueda para {id}");
    }
    //test cases for invalid documents
    [Fact]
    public void MissingVersion_IsRejected()
    {
        var json = """{ "sources": [] }""";
        var result = DashboardExportValidator.Validate(json);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void EmptyItemId_IsRejected()
    {
        var json = MinimalWith("""{ "id": "", "title": "A", "mediaType": "text", "createdAt": "2026-10-14T18:30:00Z" }""");
        var result = DashboardExportValidator.Validate(json);

        Assert.False(result.IsValid);
    }
}
