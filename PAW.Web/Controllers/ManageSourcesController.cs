using APW.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PAW.Models.Dashboard;
using PAW.Web.Infrastructure;
using PAW.Web.Services;

namespace PAW.Web.Controllers;

/// <summary>
/// Sección "Agregar fuente" de arriba del dashboard. Solo el Admin puede agregar o quitar fuentes.
/// La API valida la URL y lee el feed antes de guardarlo en la tabla Sources.
/// </summary>
[Authorize(Roles = AppRoles.Admin)]
public class ManageSourcesController(IDashboardApiService api, ILogger<ManageSourcesController> logger) : ControllerBase
{
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(CustomSourceRequest request)
    {
        try
        {
            var added = await api.AddCustomSourceAsync(request);
            TempData["Message"] = $"Fuente \"{added.Name}\" agregada. Ya aparece en el dashboard.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = ErrorMessage(ex, "No se pudo agregar la fuente.");
            TempData["AddSourceOpen"] = true; // deja el formulario abierto para corregir
        }
        return RedirectToAction("Index", "Dashboard");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await api.DeleteCustomSourceAsync(id);
            TempData["Message"] = "Fuente eliminada del dashboard. Los favoritos que ya estaban guardados se conservan.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = ErrorMessage(ex, "No se pudo eliminar la fuente.");
        }
        return RedirectToAction("Index", "Dashboard");
    }

    private string ErrorMessage(Exception ex, string fallback)
    {
        if (ex is RestProviderException rest)
            return rest.ReadProblem().Detail ?? fallback;

        logger.LogError(ex, "Error llamando a PAW.API");
        return "No se pudo conectar con PAW.API. Verifique que esté corriendo.";
    }
}
