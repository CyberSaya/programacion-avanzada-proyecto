using System.Text.Json;
using APW.Architecture;
using PAW.Models.Exchange;

namespace PAW.Web.Services;

public interface ISourceService
{
    /// Lista las fuentes disponibles (sin items).
    Task<IEnumerable<ExportSource>> GetAvailableAsync();

    /// Trae una fuente con sus items, ya en el formato común.
    Task<ExportSource> GetSourceAsync(string id);
}

public class SourceService : ServiceBase, ISourceService
{
    private const string _path = "Source";
    private readonly IRestProvider _restProvider;

    public SourceService(IRestProvider restProvider)
    {
        _restProvider = restProvider;
    }

    public async Task<IEnumerable<ExportSource>> GetAvailableAsync()
    {
        var response = await _restProvider.GetAsync(SetPathUrl(_path), id: null);

        // La lista trae id, name, url y category: coincide con ExportSource (items queda vacío).
        return JsonSerializer.Deserialize<List<ExportSource>>(response, DashboardExport.JsonOptions)
               ?? new List<ExportSource>();
    }

    public async Task<ExportSource> GetSourceAsync(string id)
    {
        var url = SetPathUrl($"{_path}/{Uri.EscapeDataString(id)}");
        var response = await _restProvider.GetAsync(url, id: null);

        var export = DashboardExport.FromJson(response)
                     ?? throw new InvalidOperationException($"La fuente '{id}' devolvió un archivo vacío.");

        // Paso 1 del Word (sección 8): verificar la versión del formato.
        if (!export.Version.StartsWith("1."))
            throw new InvalidOperationException($"Versión de formato no soportada: {export.Version}");

        return export.Sources.FirstOrDefault()
               ?? throw new InvalidOperationException($"La fuente '{id}' no trajo datos.");
    }
}