using Microsoft.AspNetCore.Mvc;
using PAW.API.Services;
using PAW.Models.Dashboard;
using PAW.Models.Exchange;

namespace PAW.API.Controllers;

/// <summary>Contenido en vivo de las 10 APIs, siempre en el formato común v1.0.</summary>
[ApiController]
[Route("api/content")]
public class ContentController(IContentService contentService) : ControllerBase
{
    /// <summary>Todas las fuentes a la vez. Las que fallan se omiten y se listan en el header X-Failed-Sources.</summary>
    [HttpGet]
    public async Task<ActionResult<DashboardExport>> GetAll([FromQuery] string? q, [FromQuery] int limit = 6, CancellationToken ct = default)
    {
        var (export, failed) = await contentService.GetAllAsync(q, limit, ct);
        if (failed.Count > 0)
            Response.Headers["X-Failed-Sources"] = string.Join(",", failed);
        return Ok(export);
    }

    /// <summary>Una fuente. Devuelve un archivo válido del formato común con esa sola fuente.</summary>
    [HttpGet("{sourceId}")]
    public async Task<ActionResult<DashboardExport>> GetSource(string sourceId, [FromQuery] string? q,
        [FromQuery] int limit = 12, CancellationToken ct = default)
    {
        var source = await contentService.GetSourceAsync(sourceId, q, limit, ct);
        return Ok(new DashboardExport
        {
            ExportedAt = DateTime.UtcNow,
            Sources = { source }
        });
    }
}

/// <summary>Modo Mood: el elemento sorpresa del proyecto.</summary>
[ApiController]
[Route("api/mood")]
public class MoodController(IContentService contentService) : ControllerBase
{
    [HttpGet("{moodId}")]
    public async Task<ActionResult<MoodMix>> GetMix(string moodId, CancellationToken ct) =>
        Ok(await contentService.GetMoodMixAsync(moodId, ct));
}
