using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Sources;

/// <summary>Parámetros de una consulta a una fuente.</summary>
/// <param name="Search">Texto de búsqueda. Vacío = contenido por defecto de la API.</param>
/// <param name="Limit">Máximo de items a pedir.</param>
public record SourceQuery(string? Search, int Limit)
{
    public bool HasSearch => !string.IsNullOrWhiteSpace(Search);
    public string SearchText => Search?.Trim() ?? string.Empty;
}

/// <summary>
/// Contrato que cumple cada una de las 10 APIs (patrón Strategy). Cada conector sabe llamar a
/// su API y traducir la respuesta al formato común (ExportSource/ExportItem). El resto del
/// sistema (servicio, controladores, vistas) solo conoce esta interfaz, así que agregar una
/// API nueva es crear una clase y registrarla en Program.cs.
/// </summary>
public interface IContentSource
{
    SourceInfo Info { get; }

    /// <summary>Cuánto se guarda en caché una respuesta de esta fuente.</summary>
    TimeSpan CacheDuration { get; }

    Task<ExportSource> FetchAsync(SourceQuery query, CancellationToken ct);
}
