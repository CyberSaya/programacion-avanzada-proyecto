using System.Text.Json.Serialization;

namespace PAW.Models.Dashboard;

/// <summary>
/// Tabla Sources del enunciado (Url, Name, Description, ComponentType, RequiresSecret).
/// Aquí se guardan las fuentes que agrega el Admin desde el dashboard. Las 12 fuentes
/// originales siguen en código (conectores), estas se suman a ellas.
/// Se agregan Category (el formato común la exige) y CreatedAt.
/// </summary>
public class CustomSource
{
    public int Id { get; set; }
    public string Url { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>'feed' para RSS/XML. Se deja como texto, igual que en el enunciado ('widget','api','feed').</summary>
    public string ComponentType { get; set; } = ComponentTypes.Feed;

    public bool RequiresSecret { get; set; }
    public string Category { get; set; } = "noticias";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Id con el que la fuente aparece en el dashboard y en los JSON exportados.</summary>
    public string SourceId => $"rss-{Id}";
}

public static class ComponentTypes
{
    public const string Feed = "feed";
}

/// <summary>
/// Tabla Settings ("Secrets/Settings" del enunciado). Guarda las API keys que el Admin
/// configura desde la página Configuración. El valor va cifrado (ASP.NET Data Protection).
/// </summary>
public class AppSetting
{
    public int Id { get; set; }

    /// <summary>Llave completa de configuración, siempre bajo "ApiKeys:" (ej. ApiKeys:Giphy).</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Valor cifrado. Nunca se devuelve en claro fuera de la API.</summary>
    public string Value { get; set; } = string.Empty;

    public string? Description { get; set; }
    public bool IsSecret { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? UpdatedBy { get; set; }
}

// ---------- DTOs entre PAW.Web y PAW.API ----------

public class CustomSourceDTO
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("sourceId")] public string SourceId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("url")] public string Url { get; set; } = string.Empty;
    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    [JsonPropertyName("componentType")] public string ComponentType { get; set; } = string.Empty;
    [JsonPropertyName("createdAt")] public DateTime CreatedAt { get; set; }
}

public class CustomSourceRequest
{
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("url")] public string Url { get; set; } = string.Empty;
    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonPropertyName("category")] public string Category { get; set; } = "noticias";
}

public class SettingDTO
{
    /// <summary>Nombre corto (ej. "Giphy"); la llave real es ApiKeys:{Name}.</summary>
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("key")] public string Key { get; set; } = string.Empty;
    [JsonPropertyName("description")] public string? Description { get; set; }

    /// <summary>"database", "config" (User Secrets / appsettings) o "missing".</summary>
    [JsonPropertyName("origin")] public string Origin { get; set; } = SettingOrigins.Missing;

    /// <summary>Valor enmascarado (••••1234). Nunca el valor real.</summary>
    [JsonPropertyName("masked")] public string? Masked { get; set; }

    [JsonPropertyName("usedBy")] public string? UsedBy { get; set; }
    [JsonPropertyName("updatedAt")] public DateTime? UpdatedAt { get; set; }
    [JsonPropertyName("updatedBy")] public string? UpdatedBy { get; set; }
    [JsonPropertyName("unreadable")] public bool Unreadable { get; set; }
}

public static class SettingOrigins
{
    public const string Database = "database";
    public const string Config = "config";
    public const string Missing = "missing";
}

public class SettingRequest
{
    [JsonPropertyName("value")] public string Value { get; set; } = string.Empty;
    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonPropertyName("updatedBy")] public string? UpdatedBy { get; set; }
}
