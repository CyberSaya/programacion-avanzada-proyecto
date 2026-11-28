using PAW.Models.Exchange;

namespace PAW.Architecture.Readers;

public interface ISourceReader
{
    /// Identificador corto: solo minúsculas, números y guiones (ej. "open-meteo").
    string Id { get; }

    /// Nombre visible de la fuente.
    string Name { get; }

    /// Endpoint de la API.
    string Url { get; }

    /// Categoría del formato común (ver ExportCategories).
    string Category { get; }

    /// Lee la fuente y la devuelve ya convertida al formato común.
    Task<ExportSource> ReadAsync();
}