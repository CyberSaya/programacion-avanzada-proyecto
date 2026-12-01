using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using APW.Architecture;
using PAW.Models.Exchange;

namespace PAW.Architecture.Readers;

public class RssNewsReader : SourceReaderBase
{
    private const int MaxItems = 10;
    private static readonly XNamespace Media = "http://search.yahoo.com/mrss/";

    public RssNewsReader(IRestProvider rest) : base(rest) { }

    public override string Id => "bbc-mundo";
    public override string Name => "BBC Mundo";
    public override string Category => "noticias";
    public override string Url => "https://feeds.bbci.co.uk/mundo/rss.xml";

    protected override List<ExportItem> Parse(string raw)
    {
        // DtdProcessing.Prohibit: protege contra XML malicioso (importante cuando
        // el Admin pueda agregar fuentes de terceros).
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
        using var reader = XmlReader.Create(new StringReader(raw), settings);
        var doc = XDocument.Load(reader);

        var items = new List<ExportItem>();

        foreach (var node in doc.Descendants("item").Take(MaxItems))
        {
            string title = Clean((string?)node.Element("title"));
            string? link = ((string?)node.Element("link"))?.Trim();
            string? guid = ((string?)node.Element("guid"))?.Trim();
            string? pubDate = (string?)node.Element("pubDate");
            string? rawDescription = (string?)node.Element("description");
            string? thumbnail = (string?)node.Element(Media + "thumbnail")?.Attribute("url");

            string? id = !string.IsNullOrWhiteSpace(guid) ? guid : link;
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(id))
                continue; 

            // El RSS trae fechas tipo "Fri, 28 Nov 2026 10:00:00 GMT"; el formato pide ISO UTC.
            DateTime createdAt = DateTimeOffset.TryParse(
                    pubDate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
                ? ToUtc(parsed)
                : DateTime.UtcNow;

            string description = Clean(rawDescription);

            items.Add(new ExportItem
            {
                Id = id,
                Title = title,
                MediaType = MediaTypes.Text,
                CreatedAt = createdAt,
                Category = Category,
                Url = SafeUrl(link),
                Thumbnail = SafeUrl(thumbnail),
                Description = description.Length > 0 ? description : null,
                // Lo original del item, como objeto (nunca como string).
                Data = ToElement(new
                {
                    title,
                    link,
                    guid,
                    pubDate,
                    description = rawDescription,
                    thumbnail
                })
            });
        }

        return items;
    }

    /// Quita etiquetas HTML y decodifica entidades 
    private static string Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        string noTags = Regex.Replace(text, "<.*?>", string.Empty);
        return WebUtility.HtmlDecode(noTags).Trim();
    }
}