using APW.Architecture;
using Microsoft.AspNetCore.Mvc;
using PAW.Models.Exchange;
using PAW.Web.Infrastructure;
using PAW.Web.Models;
using PAW.Web.Services;

namespace PAW.Web.Controllers;

/// <summary>
/// Dashboard principal. La vista se arma en el servidor (lista de fuentes y moods) y el
/// contenido de cada API lo pide el navegador a las acciones JSON de este controlador, en
/// paralelo, así una API lenta o caída no bloquea a las demás.
/// </summary>
public class DashboardController(IDashboardApiService api, ILogger<DashboardController> logger) : ControllerBase
{
    public async Task<IActionResult> Index()
    {
        var model = new DashboardViewModel();
        try
        {
            model.Sources = await api.GetSourcesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo obtener la lista de fuentes");
            model.ApiError = "No se pudo conectar con PAW.API. Verifique que el proyecto PAW.API esté corriendo (https://localhost:7038).";
        }

        // Solo el Admin ve la sección "Agregar fuente" con la lista de fuentes que agregó.
        if (model.ApiError is null && User.IsInRole(AppRoles.Admin))
        {
            try
            {
                model.CustomSources = await api.GetCustomSourcesAsync();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "No se pudieron cargar las fuentes del Admin");
                model.CustomSourcesError = "No se pudieron cargar las fuentes agregadas. ¿PAW.API creó la tabla Sources?";
            }
        }
        return View(model);
    }

    /// <summary>GET /Dashboard/Source/giphy?q=cat → archivo del formato común con esa fuente.</summary>
    [HttpGet]
    public async Task<IActionResult> Source(string id, string? q, int limit = 12)
    {
        try
        {
            var export = await api.GetSourceAsync(id, q, limit);
            return new JsonResult(export, DashboardExport.JsonOptions);
        }
        catch (Exception ex)
        {
            return ApiError(ex);
        }
    }

    /// <summary>GET /Dashboard/Mood/feliz → mix sorpresa del Modo Mood.</summary>
    [HttpGet]
    public async Task<IActionResult> Mood(string id)
    {
        try
        {
            var mix = await api.GetMoodMixAsync(id);
            return new JsonResult(mix, DashboardExport.JsonOptions);
        }
        catch (Exception ex)
        {
            return ApiError(ex);
        }
    }

    private JsonResult ApiError(Exception ex)
    {
        if (ex is RestProviderException rest)
        {
            var (detail, _) = rest.ReadProblem();
            return new JsonResult(new { error = detail ?? rest.Message }) { StatusCode = rest.StatusCode };
        }

        logger.LogError(ex, "Error llamando a PAW.API");
        return new JsonResult(new { error = "No se pudo conectar con PAW.API." }) { StatusCode = StatusCodes.Status502BadGateway };
    }
}
