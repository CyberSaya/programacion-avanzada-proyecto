using System.Text.Json;
using APW.Architecture;
using Microsoft.Extensions.Options;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.Web.Services;

/// <summary>Configuración de la URL de PAW.API (appsettings.json → "Api").</summary>
public class ApiSettings
{
    public string BaseUrl { get; set; } = "https://localhost:7038/";
}

public interface IDashboardApiService
{
    Task<List<SourceInfo>> GetSourcesAsync();
    Task<DashboardExport> GetSourceAsync(string sourceId, string? q, int limit);
    Task<MoodMix> GetMoodMixAsync(string moodId);

    Task<List<FavoriteDTO>> GetFavoritesAsync(string userId, FavoriteFilter filter);
    Task<Dictionary<string, int>> GetFavoriteKeysAsync(string userId);
    Task<List<FavoriteStat>> GetStatsAsync(string userId);
    Task<FavoriteDTO> AddFavoriteAsync(string userId, FavoriteRequest request);
    Task<bool> RemoveFavoriteAsync(string userId, int id);
    Task<string> ExportFavoritesAsync(string userId, FavoriteFilter filter);
    Task<string> ExportFavoritesCsvAsync(string userId, FavoriteFilter filter);
    Task<ImportResult> ImportAsync(string userId, string json, string? origin = null, string? mood = null);

    // Administración (solo la usa el rol Admin)
    Task<List<CustomSourceDTO>> GetCustomSourcesAsync();
    Task<CustomSourceDTO> AddCustomSourceAsync(CustomSourceRequest request);
    Task DeleteCustomSourceAsync(int id);
    Task<List<SettingDTO>> GetSettingsAsync();
    Task SaveSettingAsync(string name, SettingRequest request);
    Task DeleteSettingAsync(string name);
}

/// <summary>
/// Cliente de PAW.API. Reutiliza el RestProvider de la arquitectura base (igual que ProductService):
/// el Web nunca llama a las APIs externas directamente, así las API keys se quedan en el servidor.
/// </summary>
public class DashboardApiService : ServiceBase, IDashboardApiService
{
    private readonly IRestProvider _rest;

    public DashboardApiService(IRestProvider rest, IOptions<ApiSettings> settings)
    {
        _rest = rest;
        BaseUrl = settings.Value.BaseUrl.EndsWith('/') ? settings.Value.BaseUrl : settings.Value.BaseUrl + "/";
    }

    private static string Q(string? value) => Uri.EscapeDataString(value ?? string.Empty);
    private string Favorites(string userId) => SetPathUrl($"api/favorites/{Q(userId)}");

    private static T Read<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, DashboardExport.JsonOptions)
        ?? throw new InvalidOperationException("La API devolvió una respuesta vacía.");

    private static string Write<T>(T value) => JsonSerializer.Serialize(value, DashboardExport.JsonOptions);

    // ---------- Contenido ----------

    public async Task<List<SourceInfo>> GetSourcesAsync() =>
        Read<List<SourceInfo>>(await _rest.GetAsync(SetPathUrl("api/sources"), null));

    public async Task<DashboardExport> GetSourceAsync(string sourceId, string? q, int limit) =>
        Read<DashboardExport>(await _rest.GetAsync(
            SetPathUrl($"api/content/{Q(sourceId)}?q={Q(q)}&limit={limit}"), null));

    public async Task<MoodMix> GetMoodMixAsync(string moodId) =>
        Read<MoodMix>(await _rest.GetAsync(SetPathUrl($"api/mood/{Q(moodId)}"), null));

    // ---------- Favoritos ----------

    public async Task<List<FavoriteDTO>> GetFavoritesAsync(string userId, FavoriteFilter filter) =>
        Read<List<FavoriteDTO>>(await _rest.GetAsync(Favorites(userId) + filter.ToQueryString(), null));

    public async Task<Dictionary<string, int>> GetFavoriteKeysAsync(string userId) =>
        Read<Dictionary<string, int>>(await _rest.GetAsync(Favorites(userId) + "/keys", null));

    public async Task<List<FavoriteStat>> GetStatsAsync(string userId) =>
        Read<List<FavoriteStat>>(await _rest.GetAsync(Favorites(userId) + "/stats", null));

    public async Task<FavoriteDTO> AddFavoriteAsync(string userId, FavoriteRequest request) =>
        Read<FavoriteDTO>(await _rest.PostAsync(Favorites(userId), Write(request)));

    public async Task<bool> RemoveFavoriteAsync(string userId, int id) =>
        Read<bool>(await _rest.DeleteAsync(Favorites(userId) + "/", id.ToString()));

    public Task<string> ExportFavoritesAsync(string userId, FavoriteFilter filter) =>
        _rest.GetAsync(Favorites(userId) + "/export" + filter.ToQueryString(), null);

    public Task<string> ExportFavoritesCsvAsync(string userId, FavoriteFilter filter) =>
        _rest.GetAsync(Favorites(userId) + "/export.csv" + filter.ToQueryString(), null);

    public async Task<ImportResult> ImportAsync(string userId, string json, string? origin = null, string? mood = null) =>
        Read<ImportResult>(await _rest.PostAsync(
            Favorites(userId) + $"/import?origin={Q(origin)}&mood={Q(mood)}", json));

    // ---------- Administración: fuentes (tabla Sources) y secrets (tabla Settings) ----------

    public async Task<List<CustomSourceDTO>> GetCustomSourcesAsync() =>
        Read<List<CustomSourceDTO>>(await _rest.GetAsync(SetPathUrl("api/admin/sources"), null));

    public async Task<CustomSourceDTO> AddCustomSourceAsync(CustomSourceRequest request) =>
        Read<CustomSourceDTO>(await _rest.PostAsync(SetPathUrl("api/admin/sources"), Write(request)));

    public Task DeleteCustomSourceAsync(int id) =>
        _rest.DeleteAsync(SetPathUrl("api/admin/sources/"), id.ToString());

    public async Task<List<SettingDTO>> GetSettingsAsync() =>
        Read<List<SettingDTO>>(await _rest.GetAsync(SetPathUrl("api/admin/settings"), null));

    public Task SaveSettingAsync(string name, SettingRequest request) =>
        _rest.PutAsync(SetPathUrl("api/admin/settings/"), Q(name), Write(request));

    public Task DeleteSettingAsync(string name) =>
        _rest.DeleteAsync(SetPathUrl("api/admin/settings/"), Q(name));
}
