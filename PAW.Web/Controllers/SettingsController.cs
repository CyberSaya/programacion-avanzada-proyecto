using APW.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PAW.Models.Dashboard;
using PAW.Web.Infrastructure;
using PAW.Web.Models;
using PAW.Web.Services;

namespace PAW.Web.Controllers;

/// <summary>
/// Página de Configuración (punto 3 del enunciado), solo Admin:
///  3.1 Asignar roles → pestaña "Usuarios y roles" (UsersController).
///  3.2 Guardar SECRETS → esta pestaña. Los valores se guardan cifrados en la tabla Settings
///      y nunca vuelven al navegador: solo se muestran enmascarados.
/// </summary>
[Authorize(Roles = AppRoles.Admin)]
public class SettingsController(IDashboardApiService api, ILogger<SettingsController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var model = new SettingsViewModel();
        try
        {
            model.Settings = await api.GetSettingsAsync();
        }
        catch (Exception ex)
        {
            model.Error = ErrorMessage(ex, "No se pudieron cargar los secrets.");
        }
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(string name, string value, string? description)
    {
        try
        {
            await api.SaveSettingAsync(name, new SettingRequest
            {
                Value = value,
                Description = description,
                UpdatedBy = User.Identity?.Name
            });
            TempData["Message"] = $"Secret \"{name}\" guardado (cifrado). La API ya lo está usando.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = ErrorMessage(ex, "No se pudo guardar el secret.");
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string name)
    {
        try
        {
            await api.DeleteSettingAsync(name);
            TempData["Message"] = $"Secret \"{name}\" eliminado de la base de datos.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = ErrorMessage(ex, "No se pudo eliminar el secret.");
        }
        return RedirectToAction(nameof(Index));
    }

    private string ErrorMessage(Exception ex, string fallback)
    {
        if (ex is RestProviderException rest)
            return rest.ReadProblem().Detail ?? fallback;

        logger.LogError(ex, "Error llamando a PAW.API");
        return "No se pudo conectar con PAW.API. Verifique que esté corriendo.";
    }
}
