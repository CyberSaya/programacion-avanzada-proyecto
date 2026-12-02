namespace PAW.Models.Dashboard;

/// <summary>
/// Favorito guardado por un usuario. Es un ExportItem "aplanado" a columnas para poder
/// filtrar y ordenar en SQL, más la respuesta original (data) guardada como JSON.
/// La llave natural es (UserId, SourceId, ItemId): así se cumple la regla 5 del contrato
/// (mismo id de fuente + item se reemplaza, no se duplica).
/// </summary>
public class Favorite
{
    // Largos máximos de las columnas que forman el índice único (UserId 450 + SourceId + ItemId
    // debe caber en los 1700 bytes que permite SQL Server). El resto de textos no tiene límite.
    public const int MaxSourceIdLength = 100;
    public const int MaxItemIdLength = 250;

    public int Id { get; set; }

    /// <summary>Id del usuario de ASP.NET Identity (AspNetUsers.Id).</summary>
    public string UserId { get; set; } = string.Empty;

    // ----- Datos de la fuente -----
    public string SourceId { get; set; } = string.Empty;
    public string SourceName { get; set; } = string.Empty;
    public string? SourceUrl { get; set; }

    // ----- Datos del item (formato común) -----
    public string ItemId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string MediaType { get; set; } = string.Empty;

    /// <summary>Categoría resuelta: la del item o, si no trae, la de la fuente.</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Fecha del contenido, en UTC.</summary>
    public DateTime CreatedAt { get; set; }
    public string? Url { get; set; }
    public string? Thumbnail { get; set; }
    public string? Description { get; set; }

    /// <summary>Objeto data original serializado. Se vuelve a exportar como objeto, nunca como string.</summary>
    public string? DataJson { get; set; }

    // ----- Metadatos propios del dashboard -----
    /// <summary>Mood desde el que se guardó (Modo Mood), si aplica.</summary>
    public string? Mood { get; set; }

    /// <summary>De dónde vino: api, import o mood.</summary>
    public string Origin { get; set; } = FavoriteOrigins.Api;

    /// <summary>Cuándo se guardó, en UTC.</summary>
    public DateTime SavedAt { get; set; }
}

public static class FavoriteOrigins
{
    public const string Api = "api";
    public const string Import = "import";
    public const string Mood = "mood";

    public static readonly string[] All = { Api, Import, Mood };
}
