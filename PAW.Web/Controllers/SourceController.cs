using Microsoft.AspNetCore.Mvc;
using PAW.Web.Models;
using PAW.Web.Services;

namespace PAW.Web.Controllers;

public class SourceController : ControllerBase
{
    private readonly ISourceService _sourceService;
    private readonly ILogger<SourceController> _logger;

    public SourceController(
        ISourceService sourceService,
        ILogger<SourceController> logger)
    {
        _sourceService = sourceService;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        var viewModel = new SourceViewModel();

        var available = await _sourceService.GetAvailableAsync();

        foreach (var info in available)
        {
            try
            {
                viewModel.Sources.Add(await _sourceService.GetSourceAsync(info.Id));
            }
            catch (Exception ex)
            {
                // Si una fuente falla, las demás se siguen mostrando.
                _logger.LogWarning(ex, "No se pudo cargar la fuente {SourceId}", info.Id);
                viewModel.Errors.Add($"No se pudo cargar la fuente \"{info.Name}\".");
            }
        }

        return View(viewModel);
    }
}