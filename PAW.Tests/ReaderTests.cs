using APW.Architecture;
using PAW.Architecture.Exchange;
using PAW.Architecture.Readers;
using PAW.Models.Exchange;

namespace PAW.Tests;

/// <summary>
/// Pruebas de los lectores de Keilyn: BBC Mundo (RSS/XML) y Open-Meteo (JSON).
/// Se usa un IRestProvider falso que devuelve respuestas de ejemplo, así no se depende de internet.
/// </summary>
public class ReaderTests
{
    private const string BbcRss = """
        <?xml version="1.0" encoding="UTF-8"?>
        <rss version="2.0" xmlns:media="http://search.yahoo.com/mrss/">
          <channel>
            <title>BBC News Mundo</title>
            <item>
              <title><![CDATA[Costa Rica &amp; el café: una historia]]></title>
              <description><![CDATA[<p>El café <b>marcó</b> la historia del país.</p>]]></description>
              <link>https://www.bbc.com/mundo/articles/abc123</link>
              <guid isPermaLink="true">https://www.bbc.com/mundo/articles/abc123</guid>
              <pubDate>Sat, 28 Nov 2026 10:00:00 GMT</pubDate>
              <media:thumbnail width="240" height="135" url="https://ichef.bbci.co.uk/x.jpg"/>
            </item>
            <item>
              <title>Enlace peligroso</title>
              <link>javascript:alert(1)</link>
              <guid>https://www.bbc.com/mundo/articles/def456</guid>
              <pubDate>Sat, 28 Nov 2026 11:30:00 GMT</pubDate>
            </item>
            <item>
              <title></title>
              <guid>sin-titulo</guid>
            </item>
          </channel>
        </rss>
        """;

    private const string OpenMeteoJson = """
        {"latitude":9.93,"longitude":-84.08,"current_units":{"temperature_2m":"°C"},
         "current":{"time":"2026-11-28T14:00","interval":900,"temperature_2m":24.5,
                    "relative_humidity_2m":78,"wind_speed_10m":12.3,"weather_code":2}}
        """;

    [Fact]
    public async Task RssReader_ReadsXml_IntoValidCommonFormat()
    {
        var source = await new RssNewsReader(new FakeRest(BbcRss)).ReadAsync();
        var json = new DashboardExport { Sources = { source } }.ToJson();

        Assert.True(DashboardExportValidator.Validate(json).IsValid);
        Assert.Equal("bbc-mundo", source.Id);
        Assert.Equal(2, source.Items.Count); // el item sin título se descarta

        var first = source.Items[0];
        Assert.Equal("Costa Rica & el café: una historia", first.Title); // entidades HTML decodificadas
        Assert.Equal("El café marcó la historia del país.", first.Description); // etiquetas HTML removidas
        Assert.Equal(new DateTime(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc), first.CreatedAt);
        Assert.Equal("https://ichef.bbci.co.uk/x.jpg", first.Thumbnail);
    }

    [Fact]
    public async Task RssReader_DropsDangerousLinks()
    {
        var source = await new RssNewsReader(new FakeRest(BbcRss)).ReadAsync();
        Assert.Null(source.Items[1].Url); // "javascript:" no pasa
    }

    [Fact]
    public async Task RssReader_RejectsDtd()
    {
        // Protección contra XML malicioso (ataques con entidades externas).
        const string evil = """<?xml version="1.0"?><!DOCTYPE x [<!ENTITY a "boom">]><rss><channel><item><title>&a;</title><guid>1</guid></item></channel></rss>""";
        await Assert.ThrowsAnyAsync<System.Xml.XmlException>(() => new RssNewsReader(new FakeRest(evil)).ReadAsync());
    }

    [Fact]
    public async Task OpenMeteoReader_ReadsJson_IntoValidCommonFormat()
    {
        var source = await new OpenMeteoReader(new FakeRest(OpenMeteoJson)).ReadAsync();
        var json = new DashboardExport { Sources = { source } }.ToJson();

        Assert.True(DashboardExportValidator.Validate(json).IsValid);
        var item = Assert.Single(source.Items);
        Assert.Equal("San José: 24.5 °C, parcialmente nublado", item.Title);
        Assert.Contains("\"createdAt\": \"2026-11-28T14:00:00Z\"", json);
    }

    private sealed class FakeRest(string body) : IRestProvider
    {
        public Task<string> GetAsync(string endpoint, string? id) => Task.FromResult(body);
        public Task<string> PostAsync(string endpoint, string content) => throw new NotSupportedException();
        public Task<string> PutAsync(string endpoint, string id, string content) => throw new NotSupportedException();
        public Task<string> DeleteAsync(string endpoint, string id) => throw new NotSupportedException();
    }
}
