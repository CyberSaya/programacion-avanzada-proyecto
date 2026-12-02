using System.Text.Json;
using System.Text.RegularExpressions;
using PAW.Models.Exchange;

namespace PAW.Architecture.Exchange;

/// <summary>Resultado de validar un archivo contra el formato común v1.0.</summary>
public class ExchangeValidationResult
{
    public bool IsValid => Errors.Count == 0;
    public List<string> Errors { get; } = new();
    public List<string> Warnings { get; } = new();

    /// <summary>El archivo ya deserializado. Solo viene cuando IsValid es true.</summary>
    public DashboardExport? Export { get; set; }
}

/// <summary>
/// Valida un archivo JSON aplicando las mismas reglas del JSON Schema del Anexo A
/// (wwwroot/schema/dashboard-export.schema.json), sin paquetes externos.
/// Se valida el JSON crudo (JsonDocument) y no el objeto deserializado, porque al
/// deserializar se pierden errores importantes: data como string, fechas sin Z, etc.
/// Regla 4: los campos desconocidos se ignoran, no generan error.
/// </summary>
public static class DashboardExportValidator
{
    private const int MaxErrors = 50;

    private static readonly Regex IsoUtcDate =
        new(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?Z$", RegexOptions.Compiled);

    private static readonly Regex SourceIdPattern = new(@"^[a-z0-9-]+$", RegexOptions.Compiled);

    public static ExchangeValidationResult Validate(string? json)
    {
        var result = new ExchangeValidationResult();

        if (string.IsNullOrWhiteSpace(json))
        {
            result.Errors.Add("El archivo está vacío.");
            return result;
        }

        JsonDocument document;
        try
        {
            // Mismo criterio que DashboardExport.JsonOptions: comas finales y comentarios no son errores.
            document = JsonDocument.Parse(json.TrimStart('\uFEFF'), new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip
            });
        }
        catch (JsonException ex)
        {
            result.Errors.Add($"No es un JSON válido: {ex.Message}");
            return result;
        }

        using (document)
        {
            ValidateRoot(document.RootElement, result);
        }

        if (result.IsValid)
        {
            try
            {
                result.Export = DashboardExport.FromJson(json.TrimStart('\uFEFF'));
            }
            catch (JsonException ex)
            {
                result.Errors.Add($"No se pudo leer el archivo: {ex.Message}");
            }
        }

        return result;
    }

    private static void ValidateRoot(JsonElement root, ExchangeValidationResult r)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            r.Errors.Add("La raíz del archivo debe ser un objeto { ... }.");
            return;
        }

        // version: obligatorio, const "1.0"
        if (!root.TryGetProperty("version", out var version))
            r.Errors.Add("Falta el campo obligatorio 'version'.");
        else if (version.ValueKind != JsonValueKind.String)
            r.Errors.Add("'version' debe ser texto, por ejemplo \"1.0\".");
        else if (version.GetString() != DashboardExport.CurrentVersion)
            r.Errors.Add($"Versión '{version.GetString()}' no soportada. Este dashboard lee la versión {DashboardExport.CurrentVersion}.");

        OptionalDate(root, "exportedAt", "exportedAt", r);
        OptionalString(root, "exportedBy", "exportedBy", r);

        if (!root.TryGetProperty("sources", out var sources))
        {
            r.Errors.Add("Falta el campo obligatorio 'sources'.");
            return;
        }
        if (sources.ValueKind != JsonValueKind.Array)
        {
            r.Errors.Add("'sources' debe ser una lista [ ... ].");
            return;
        }

        var i = 0;
        foreach (var source in sources.EnumerateArray())
        {
            ValidateSource(source, $"sources[{i}]", r);
            if (r.Errors.Count >= MaxErrors)
            {
                r.Errors.Add($"Se detuvo la validación después de {MaxErrors} errores.");
                return;
            }
            i++;
        }
    }

    private static void ValidateSource(JsonElement source, string path, ExchangeValidationResult r)
    {
        if (source.ValueKind != JsonValueKind.Object)
        {
            r.Errors.Add($"{path} debe ser un objeto.");
            return;
        }

        var sourceId = RequiredString(source, "id", path, r);
        if (sourceId is not null && !SourceIdPattern.IsMatch(sourceId))
            r.Errors.Add($"{path}.id '{sourceId}' solo puede tener minúsculas, números y guiones (ej. reddit-memes).");

        var name = RequiredString(source, "name", path, r);
        if (name is not null && name.Length == 0)
            r.Errors.Add($"{path}.name no puede estar vacío.");

        OptionalString(source, "url", $"{path}.url", r);
        OptionalEnum(source, "category", $"{path}.category", ExportCategories.All, r);

        if (!source.TryGetProperty("items", out var items))
        {
            r.Errors.Add($"Falta el campo obligatorio '{path}.items'.");
            return;
        }
        if (items.ValueKind != JsonValueKind.Array)
        {
            r.Errors.Add($"{path}.items debe ser una lista.");
            return;
        }

        var seen = new HashSet<string>();
        var i = 0;
        foreach (var item in items.EnumerateArray())
        {
            var itemPath = $"{path}.items[{i}]";
            var itemId = ValidateItem(item, itemPath, r);
            if (itemId is not null && !seen.Add(itemId))
                r.Warnings.Add($"{itemPath}: el id '{itemId}' está repetido en la fuente '{sourceId}'. Se queda el último (regla 5).");
            if (r.Errors.Count >= MaxErrors) return;
            i++;
        }
    }

    private static string? ValidateItem(JsonElement item, string path, ExchangeValidationResult r)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            r.Errors.Add($"{path} debe ser un objeto.");
            return null;
        }

        var id = RequiredString(item, "id", path, r);
        if (id is not null && id.Length == 0)
            r.Errors.Add($"{path}.id no puede estar vacío.");

        RequiredString(item, "title", path, r);

        var mediaType = RequiredString(item, "mediaType", path, r);
        if (mediaType is not null && !MediaTypes.All.Contains(mediaType))
            r.Errors.Add($"{path}.mediaType '{mediaType}' no es válido. Usar: {string.Join(", ", MediaTypes.All)}.");

        var createdAt = RequiredString(item, "createdAt", path, r);
        if (createdAt is not null && !IsoUtcDate.IsMatch(createdAt))
            r.Errors.Add($"{path}.createdAt '{createdAt}' debe ser ISO 8601 UTC terminando en Z (ej. 2026-10-14T18:30:00Z).");

        OptionalEnum(item, "category", $"{path}.category", ExportCategories.All, r);
        OptionalString(item, "url", $"{path}.url", r);
        OptionalString(item, "thumbnail", $"{path}.thumbnail", r);
        OptionalString(item, "description", $"{path}.description", r);

        if (item.TryGetProperty("data", out var data))
        {
            if (data.ValueKind == JsonValueKind.String)
                r.Errors.Add($"{path}.data viene como texto. Debe ser un objeto {{ ... }}, nunca un string con JSON adentro (regla 1).");
            else if (data.ValueKind is not (JsonValueKind.Object or JsonValueKind.Null))
                r.Errors.Add($"{path}.data debe ser un objeto o null.");
        }

        return id;
    }

    // ---------- Helpers ----------

    private static string? RequiredString(JsonElement parent, string name, string path, ExchangeValidationResult r)
    {
        if (!parent.TryGetProperty(name, out var value))
        {
            r.Errors.Add($"Falta el campo obligatorio '{path}.{name}'.");
            return null;
        }
        if (value.ValueKind != JsonValueKind.String)
        {
            r.Errors.Add($"{path}.{name} debe ser texto.");
            return null;
        }
        return value.GetString();
    }

    private static void OptionalString(JsonElement parent, string name, string path, ExchangeValidationResult r)
    {
        if (parent.TryGetProperty(name, out var value) &&
            value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
            r.Errors.Add($"{path} debe ser texto o null.");
    }

    private static void OptionalDate(JsonElement parent, string name, string path, ExchangeValidationResult r)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null) return;

        if (value.ValueKind != JsonValueKind.String)
            r.Errors.Add($"{path} debe ser una fecha ISO 8601 UTC o null.");
        else if (!IsoUtcDate.IsMatch(value.GetString()!))
            r.Errors.Add($"{path} '{value.GetString()}' debe ser ISO 8601 UTC terminando en Z.");
    }

    private static void OptionalEnum(JsonElement parent, string name, string path, string[] allowed, ExchangeValidationResult r)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null) return;

        if (value.ValueKind != JsonValueKind.String || !allowed.Contains(value.GetString()))
            r.Errors.Add($"{path} '{value}' no es válido. Usar: {string.Join(", ", allowed)}.");
    }
}
