using PAW.Architecture.Readers;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Sources;

/// <summary>
/// Adaptador (patrón Adapter): conecta los lectores de Keilyn (ISourceReader, en
/// PAW.Architecture/Readers) con el dashboard (IContentSource), sin modificar su código.
/// Así sus fuentes también aparecen en el dashboard, el Modo Mood y los favoritos,
/// además de su página "Fuentes".
/// Los lectores son Scoped (usan IRestProvider), por eso se crea un scope en cada consulta.
/// </summary>
public class ReaderContentSource(IServiceScopeFactory scopeFactory, string readerId, SourceInfo info) : IContentSource
{
    public SourceInfo Info => info;

    public TimeSpan CacheDuration => TimeSpan.FromMinutes(10);

    public async Task<ExportSource> FetchAsync(SourceQuery query, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var reader = scope.ServiceProvider.GetServices<ISourceReader>().FirstOrDefault(r => r.Id == readerId)
                     ?? throw new ContentSourceException(info.Id, $"No está registrado el lector '{readerId}'.", isConfigurationError: true);

        ExportSource source;
        try
        {
            source = await reader.ReadAsync().WaitAsync(TimeSpan.FromSeconds(15), ct);
        }
        catch (TimeoutException ex)
        {
            throw new ContentSourceException(info.Id, $"{info.Name} no respondió a tiempo.", ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new ContentSourceException(info.Id, $"No se pudo leer {info.Name}.", ex);
        }

        // Los lectores no tienen búsqueda: el texto se filtra sobre lo que devuelven.
        var items = source.Items.AsEnumerable();
        if (query.HasSearch)
            items = items.Where(i =>
                i.Title.Contains(query.SearchText, StringComparison.OrdinalIgnoreCase) ||
                (i.Description?.Contains(query.SearchText, StringComparison.OrdinalIgnoreCase) ?? false));

        return new ExportSource
        {
            Id = source.Id,
            Name = source.Name,
            Url = source.Url,
            Category = source.Category,
            Items = items.Take(query.Limit).ToList()
        };
    }
}
