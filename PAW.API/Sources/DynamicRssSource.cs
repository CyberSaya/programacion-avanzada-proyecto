using APW.Architecture;
using Microsoft.EntityFrameworkCore;
using PAW.Architecture.Readers;
using PAW.DataAccess.Dashboard;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Sources;

/// <summary>
/// Fuente RSS agregada por el Admin. Reutiliza el lector RSS de Keilyn (RssNewsReader) sin
/// modificarlo: ConfiguredRssReader solo cambia la URL, el nombre y la categoría.
/// </summary>
public class DynamicRssSource(IServiceScopeFactory scopeFactory, CustomSource source) : IContentSource
{
    public SourceInfo Info { get; } = new()
    {
        Id = source.SourceId,
        Name = source.Name,
        Category = source.Category,
        MediaType = MediaTypes.Text,
        Url = source.Url,
        Icon = "📡",
        Description = string.IsNullOrWhiteSpace(source.Description) ? "Fuente RSS agregada por el administrador." : source.Description,
        SearchHint = "Filtra titulares de este feed"
    };

    public TimeSpan CacheDuration => TimeSpan.FromMinutes(10);

    public async Task<ExportSource> FetchAsync(SourceQuery query, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var rest = scope.ServiceProvider.GetRequiredService<IRestProvider>();
        var reader = new ConfiguredRssReader(rest, Info.Id, Info.Name, Info.Url, Info.Category);

        ExportSource result;
        try
        {
            result = await reader.ReadAsync().WaitAsync(TimeSpan.FromSeconds(15), ct);
        }
        catch (TimeoutException ex)
        {
            throw new ContentSourceException(Info.Id, $"{Info.Name} no respondió a tiempo.", ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new ContentSourceException(Info.Id, $"No se pudo leer {Info.Name} como RSS.", ex);
        }

        var items = result.Items.AsEnumerable();
        if (query.HasSearch)
            items = items.Where(i =>
                i.Title.Contains(query.SearchText, StringComparison.OrdinalIgnoreCase) ||
                (i.Description?.Contains(query.SearchText, StringComparison.OrdinalIgnoreCase) ?? false));

        return new ExportSource
        {
            Id = Info.Id,
            Name = Info.Name,
            Url = Info.Url,
            Category = Info.Category,
            Items = items.Take(query.Limit).ToList()
        };
    }

    /// <summary>El mismo parser RSS de BBC Mundo, apuntando a otra URL.</summary>
    private sealed class ConfiguredRssReader(IRestProvider rest, string id, string name, string url, string category)
        : RssNewsReader(rest)
    {
        public override string Id => id;
        public override string Name => name;
        public override string Url => url;
        public override string Category => category;
    }
}

public interface IDynamicSourceRegistry
{
    IReadOnlyList<IContentSource> Sources { get; }
    IContentSource? Find(string id);
    Task ReloadAsync(CancellationToken ct = default);
}

/// <summary>
/// Mantiene en memoria las fuentes de la tabla Sources. Singleton: ContentService la consulta
/// en cada request y se recarga cuando el Admin agrega o quita una fuente.
/// </summary>
public class DynamicSourceRegistry(IServiceScopeFactory scopeFactory, ILogger<DynamicSourceRegistry> logger)
    : IDynamicSourceRegistry
{
    private volatile IReadOnlyList<IContentSource> _sources = Array.Empty<IContentSource>();

    public IReadOnlyList<IContentSource> Sources => _sources;

    public IContentSource? Find(string id) => _sources.FirstOrDefault(s => s.Info.Id == id);

    public async Task ReloadAsync(CancellationToken ct = default)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DashboardDbContext>();
            var rows = await db.Sources.AsNoTracking()
                .Where(s => s.ComponentType == ComponentTypes.Feed)
                .OrderBy(s => s.Id)
                .ToListAsync(ct);

            _sources = rows.Select(r => (IContentSource)new DynamicRssSource(scopeFactory, r)).ToList();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Sin base de datos el dashboard sigue funcionando con las 12 fuentes fijas.
            logger.LogWarning(ex, "No se pudieron cargar las fuentes agregadas por el Admin.");
        }
    }
}
