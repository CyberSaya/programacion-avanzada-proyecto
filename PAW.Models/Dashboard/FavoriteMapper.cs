using System.Text.Json;
using PAW.Models.Exchange;

namespace PAW.Models.Dashboard;

/// <summary>
/// Convierte entre el formato común (ExportSource/ExportItem) y la entidad Favorite.
/// </summary>
public static class FavoriteMapper
{
    public static Favorite FromExportItem(ExportSource source, ExportItem item, string userId,
        string origin, string? mood = null)
    {
        return new Favorite
        {
            UserId = userId,
            SourceId = source.Id,
            SourceName = string.IsNullOrWhiteSpace(source.Name) ? source.Id : source.Name,
            SourceUrl = source.Url,
            ItemId = item.Id,
            Title = item.Title ?? string.Empty,
            MediaType = item.MediaType,
            Category = item.Category ?? source.Category ?? ExportCategories.Default,
            CreatedAt = UtcDateTimeConverter.ToUtc(item.CreatedAt),
            Url = item.Url,
            Thumbnail = item.Thumbnail,
            Description = item.Description,
            DataJson = item.Data is { ValueKind: JsonValueKind.Object } data ? data.GetRawText() : null,
            Mood = mood,
            Origin = origin,
            SavedAt = DateTime.UtcNow
        };
    }

    public static ExportItem ToExportItem(Favorite favorite)
    {
        return new ExportItem
        {
            Id = favorite.ItemId,
            Title = favorite.Title,
            MediaType = favorite.MediaType,
            CreatedAt = UtcDateTimeConverter.ToUtc(favorite.CreatedAt),
            Category = favorite.Category,
            Url = favorite.Url,
            Thumbnail = favorite.Thumbnail,
            Description = favorite.Description,
            Data = ParseData(favorite.DataJson)
        };
    }

    public static FavoriteDTO ToDto(Favorite favorite) => new()
    {
        Id = favorite.Id,
        SourceId = favorite.SourceId,
        SourceName = favorite.SourceName,
        SourceUrl = favorite.SourceUrl,
        Mood = favorite.Mood,
        Origin = favorite.Origin,
        SavedAt = UtcDateTimeConverter.ToUtc(favorite.SavedAt),
        Item = ToExportItem(favorite)
    };

    /// <summary>Agrupa favoritos por fuente y arma un archivo en el formato común.</summary>
    public static DashboardExport ToExport(IEnumerable<Favorite> favorites, string? exportedBy)
    {
        return new DashboardExport
        {
            ExportedAt = DateTime.UtcNow,
            ExportedBy = exportedBy,
            Sources = favorites
                .GroupBy(f => f.SourceId)
                .Select(g => new ExportSource
                {
                    Id = g.Key,
                    Name = g.First().SourceName,
                    Url = g.First().SourceUrl,
                    // Si todos los items de la fuente comparten categoría, se usa como categoría de la fuente.
                    Category = g.Select(f => f.Category).Distinct().Count() == 1 ? g.First().Category : null,
                    Items = g.Select(ToExportItem).ToList()
                })
                .ToList()
        };
    }

    private static JsonElement? ParseData(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
