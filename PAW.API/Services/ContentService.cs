using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Caching.Memory;
using PAW.API.Sources;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Services;

public interface IContentService
{
    IReadOnlyList<SourceInfo> GetSources();
    Task<ExportSource> GetSourceAsync(string sourceId, string? search, int limit, CancellationToken ct);
    Task<(DashboardExport Export, List<string> FailedSources)> GetAllAsync(string? search, int limit, CancellationToken ct);
    Task<MoodMix> GetMoodMixAsync(string moodId, CancellationToken ct);
}

/// <summary>
/// Orquesta las 10 fuentes: caché, consultas en paralelo y el Modo Mood.
/// Es Singleton porque no guarda estado por request (solo la caché, que es compartida).
/// </summary>
public class ContentService : IContentService
{
    private const int MoodPoolSize = 15;

    private readonly IReadOnlyDictionary<string, IContentSource> _sources;
    private readonly IDynamicSourceRegistry _dynamicSources;
    private readonly IMemoryCache _cache;
    private readonly ILogger<ContentService> _logger;
    private readonly string _exportedBy;

    public ContentService(IEnumerable<IContentSource> sources, IDynamicSourceRegistry dynamicSources, IMemoryCache cache,
        ILogger<ContentService> logger, IConfiguration configuration)
    {
        _sources = sources.ToDictionary(s => s.Info.Id);
        _dynamicSources = dynamicSources;
        _cache = cache;
        _logger = logger;
        _exportedBy = configuration["Dashboard:ExportedBy"] ?? "Media Hub";
    }

    /// <summary>Las 12 fuentes fijas (conectores) + las fuentes RSS que agregó el Admin (tabla Sources).</summary>
    private IEnumerable<IContentSource> AllSources => _sources.Values.Concat(_dynamicSources.Sources);

    private bool TryGetSource(string id, [NotNullWhen(true)] out IContentSource? source)
    {
        if (_sources.TryGetValue(id, out source)) return true;
        source = _dynamicSources.Find(id);
        return source is not null;
    }

    public IReadOnlyList<SourceInfo> GetSources() => AllSources.Select(s => s.Info).ToList();

    public async Task<ExportSource> GetSourceAsync(string sourceId, string? search, int limit, CancellationToken ct)
    {
        if (!TryGetSource(sourceId, out var source))
            throw new KeyNotFoundException($"No existe la fuente '{sourceId}'.");

        limit = Math.Clamp(limit, 1, 30);
        var key = $"content:{sourceId}:{search?.Trim().ToLowerInvariant()}:{limit}";

        // La caché evita gastar el límite de las APIs (GIPHY beta = 100/hora),
        // cumple los términos de Pixabay (24 h) y hace que la demo responda rápido.
        // Si la API falla, no se guarda nada.
        if (_cache.TryGetValue(key, out ExportSource? cached) && cached is not null)
            return cached;

        var result = await source.FetchAsync(new SourceQuery(search, limit), ct);
        _cache.Set(key, result, source.CacheDuration);
        return result;
    }

    public async Task<(DashboardExport Export, List<string> FailedSources)> GetAllAsync(string? search, int limit, CancellationToken ct)
    {
        var failed = new List<string>();
        var tasks = AllSources.Select(s => s.Info.Id).ToList().Select(async id =>
        {
            try
            {
                return await GetSourceAsync(id, search, limit, ct);
            }
            catch (ContentSourceException ex)
            {
                _logger.LogWarning("Fuente {Source} falló: {Message}", id, ex.Message);
                lock (failed) failed.Add(id);
                return null;
            }
        });

        var results = await Task.WhenAll(tasks);
        var export = new DashboardExport
        {
            ExportedAt = DateTime.UtcNow,
            ExportedBy = _exportedBy,
            Sources = results.Where(r => r is not null).Select(r => r!).ToList()
        };
        return (export, failed);
    }

    /// <summary>
    /// Elemento sorpresa: para el mood elegido consulta cada API con su término del mood,
    /// toma un item al azar de cada una y arma un mix en el formato común (listo para descargar).
    /// </summary>
    public async Task<MoodMix> GetMoodMixAsync(string moodId, CancellationToken ct)
    {
        var mood = MoodCatalog.Find(moodId)
                   ?? throw new KeyNotFoundException($"No existe el mood '{moodId}'.");

        var failed = new List<string>();
        var tasks = AllSources.ToList().Select(async source =>
        {
            var id = source.Info.Id;
            var term = mood.Queries.TryGetValue(id, out var q) ? q : string.Empty; // fuentes sin término (ej. clima) usan su contenido normal
            try
            {
                var result = await GetSourceAsync(id, term, MoodPoolSize, ct);

                // Si el término del mood no trae nada, se usa el contenido por defecto de la API.
                if (result.Items.Count == 0 && !string.IsNullOrEmpty(term))
                    result = await GetSourceAsync(id, null, MoodPoolSize, ct);

                if (result.Items.Count == 0) return null;

                var pick = result.Items[Random.Shared.Next(result.Items.Count)];
                return new ExportSource
                {
                    Id = result.Id,
                    Name = result.Name,
                    Url = result.Url,
                    Category = result.Category,
                    Items = new List<ExportItem> { pick }
                };
            }
            catch (ContentSourceException ex)
            {
                _logger.LogWarning("Mood {Mood}: fuente {Source} falló: {Message}", mood.Id, id, ex.Message);
                lock (failed) failed.Add(source.Info.Name);
                return null;
            }
        });

        var picks = (await Task.WhenAll(tasks)).Where(s => s is not null).Select(s => s!).ToArray();
        Random.Shared.Shuffle(picks); // el orden también cambia cada vez

        return new MoodMix
        {
            Mood = mood,
            FailedSources = failed,
            Export = new DashboardExport
            {
                ExportedAt = DateTime.UtcNow,
                ExportedBy = $"{_exportedBy} · Modo Mood: {mood.Name}",
                Sources = picks.ToList()
            }
        };
    }
}
