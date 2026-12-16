using System.Security.Claims;
using System.Text;
using APW.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using PAW.Architecture.Exchange;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;
using PAW.Web.Infrastructure;
using PAW.Web.Models;
using PAW.Web.Services;

namespace PAW.Web.Controllers;

/// <summary>Favoritos del usuario: listar con filtros, guardar, eliminar, download y upload JSON.</summary>
[Authorize]
public class FavoritesController(IDashboardApiService api, IMemoryCache cache, ILogger<FavoritesController> logger)
    : ControllerBase
{
    private const long MaxUploadBytes = 5 * 1024 * 1024; // 5 MB
    private static readonly TimeSpan PreviewLifetime = TimeSpan.FromMinutes(20);

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // ---------- Listado con filtros avanzados ----------

    public async Task<IActionResult> Index([FromQuery] FavoriteFilter filter)
    {
        var model = new FavoritesViewModel { Filter = filter };
        try
        {
            var favorites = api.GetFavoritesAsync(UserId, filter);
            var stats = api.GetStatsAsync(UserId);
            var sources = api.GetSourcesAsync();
            await Task.WhenAll(favorites, stats, sources);

            model.Favorites = favorites.Result;
            model.Stats = stats.Result;
            model.Sources = sources.Result;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error cargando favoritos");
            model.Error = ErrorMessage(ex);
        }
        return View(model);
    }

    // ---------- Acciones usadas por el dashboard (fetch) ----------

    [HttpGet]
    public async Task<IActionResult> Keys()
    {
        try
        {
            return Json(await api.GetFavoriteKeysAsync(UserId));
        }
        catch (Exception ex)
        {
            return JsonError(ex);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AppRoles.CanModifyPolicy)] // solo Admin o Editor
    public async Task<IActionResult> Add([FromBody] FavoriteRequest request)
    {
        try
        {
            var saved = await api.AddFavoriteAsync(UserId, request);
            return new JsonResult(saved, DashboardExport.JsonOptions);
        }
        catch (Exception ex)
        {
            return JsonError(ex);
        }
    }

    /// <summary>Guarda el mix completo del Modo Mood (se envía como archivo del formato común).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AppRoles.CanModifyPolicy)] // solo Admin o Editor
    public async Task<IActionResult> SaveMix([FromBody] SaveMixRequest request)
    {
        try
        {
            var result = await api.ImportAsync(UserId, request.Export.ToJson(), FavoriteOrigins.Mood, request.Mood);
            return Json(result);
        }
        catch (Exception ex)
        {
            return JsonError(ex);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AppRoles.CanModifyPolicy)] // solo Admin o Editor
    public async Task<IActionResult> Remove(int id, string? returnUrl)
    {
        try
        {
            await api.RemoveFavoriteAsync(UserId, id);
            if (IsFetch) return Json(new { ok = true });
            TempData["Message"] = "Favorito eliminado.";
        }
        catch (Exception ex)
        {
            if (IsFetch) return JsonError(ex);
            TempData["Error"] = ErrorMessage(ex);
        }
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Index));
    }

    // ---------- Download ----------

    [HttpGet]
    public async Task<IActionResult> Export([FromQuery] FavoriteFilter filter)
    {
        try
        {
            var json = await api.ExportFavoritesAsync(UserId, filter);
            return File(Encoding.UTF8.GetBytes(json), "application/json", $"favoritos-{DateTime.Now:yyyyMMdd-HHmm}.json");
        }
        catch (Exception ex)
        {
            TempData["Error"] = ErrorMessage(ex);
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv([FromQuery] FavoriteFilter filter)
    {
        try
        {
            var csv = await api.ExportFavoritesCsvAsync(UserId, filter);
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.TrimStart('\uFEFF'))).ToArray();
            return File(bytes, "text/csv", $"favoritos-{DateTime.Now:yyyyMMdd-HHmm}.csv");
        }
        catch (Exception ex)
        {
            TempData["Error"] = ErrorMessage(ex);
            return RedirectToAction(nameof(Index));
        }
    }

    // ---------- Upload ----------

    [HttpGet]
    public IActionResult Import() => View(new ImportViewModel());

    /// <summary>
    /// mode = "preview": valida y muestra el contenido sin guardar.
    /// mode = "save": valida y guarda en favoritos (reemplaza los que ya existen).
    /// Después de la vista previa el archivo queda en memoria del servidor 20 minutos y el
    /// formulario solo manda un token: así no se reenvía un JSON de varios MB en un campo oculto.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadBytes + 64 * 1024)]
    public async Task<IActionResult> Import(IFormFile? file, string? token, string mode = "preview")
    {
        // Ver/validar un JSON de otro grupo: cualquier usuario con sesión.
        // Guardarlo en la base de datos: solo Admin o Editor.
        if (mode == "save" && !AppRoles.CanModify(User))
            return Forbid();

        var model = new ImportViewModel { FileName = file?.FileName };
        string? json = null;

        if (file is { Length: > 0 })
        {
            if (file.Length > MaxUploadBytes)
            {
                model.Error = "El archivo pesa más de 5 MB.";
                return View(model);
            }
            using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            json = await reader.ReadToEndAsync();
        }
        else if (!string.IsNullOrEmpty(token) && cache.TryGetValue(PreviewKey(token), out PendingImport? pending) && pending is not null)
        {
            json = pending.Json;
            model.FileName = pending.FileName;
        }
        else if (!string.IsNullOrEmpty(token))
        {
            model.Error = "La vista previa expiró. Vuelve a subir el archivo.";
            return View(model);
        }

        if (string.IsNullOrWhiteSpace(json))
        {
            model.Error = "Selecciona un archivo .json.";
            return View(model);
        }

        model.Validation = DashboardExportValidator.Validate(json); // se valida antes de mandarlo a la API
        if (!model.Validation.IsValid)
            return View(model);

        if (mode != "save")
        {
            model.Token = Guid.NewGuid().ToString("N");
            cache.Set(PreviewKey(model.Token), new PendingImport(json, model.FileName), PreviewLifetime);
            return View(model);
        }

        try
        {
            var result = await api.ImportAsync(UserId, json, FavoriteOrigins.Import);
            if (!string.IsNullOrEmpty(token)) cache.Remove(PreviewKey(token));

            TempData["Message"] = $"Importación lista: {result.Added} nuevos y {result.Replaced} reemplazados." +
                                  (result.Warnings.Count > 0 ? $" Avisos: {string.Join(" ", result.Warnings.Take(3))}" : "");
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error importando favoritos");
            model.Error = ErrorMessage(ex);
            return View(model);
        }
    }

    /// <summary>La llave incluye el usuario: un token no sirve para la sesión de otra persona.</summary>
    private string PreviewKey(string token) => $"import-preview:{UserId}:{token}";

    private sealed record PendingImport(string Json, string? FileName);

    // ---------- Helpers ----------

    private bool IsFetch => Request.Headers.XRequestedWith == "fetch";

    private static string ErrorMessage(Exception ex)
    {
        if (ex is RestProviderException rest)
        {
            var (detail, errors) = rest.ReadProblem();
            return errors.Count > 0 ? $"{detail} {string.Join(" ", errors.Take(5))}" : detail ?? rest.Message;
        }
        return "No se pudo conectar con PAW.API. Verifique que esté corriendo.";
    }

    private JsonResult JsonError(Exception ex)
    {
        var status = ex is RestProviderException rest ? rest.StatusCode : StatusCodes.Status502BadGateway;
        if (ex is not RestProviderException) logger.LogError(ex, "Error llamando a PAW.API");
        return new JsonResult(new { error = ErrorMessage(ex) }) { StatusCode = status };
    }
}
