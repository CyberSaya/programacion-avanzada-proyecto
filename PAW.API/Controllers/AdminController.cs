using Microsoft.AspNetCore.Mvc;
using PAW.API.Services;
using PAW.Models.Dashboard;

namespace PAW.API.Controllers;

/// <summary>
/// Endpoints de administración (fuentes y secrets). Todo /api/admin/* exige el header
/// X-Api-Key (InternalApiKeyMiddleware): solo PAW.Web los usa, y el Web solo deja entrar al Admin.
/// </summary>
[ApiController]
[Route("api/admin")]
public class AdminController(ICustomSourceService sources, ISettingsService settings) : ControllerBase
{
    // ---------- Fuentes (tabla Sources) ----------

    [HttpGet("sources")]
    public async Task<ActionResult<List<CustomSourceDTO>>> GetSources(CancellationToken ct) =>
        Ok(await sources.ListAsync(ct));

    [HttpPost("sources")]
    public async Task<ActionResult<CustomSourceDTO>> AddSource([FromBody] CustomSourceRequest request, CancellationToken ct) =>
        Ok(await sources.AddAsync(request, ct));

    [HttpDelete("sources/{id:int}")]
    public async Task<ActionResult<bool>> DeleteSource(int id, CancellationToken ct) =>
        await sources.DeleteAsync(id, ct) ? Ok(true) : NotFound();

    // ---------- Secrets (tabla Settings) ----------

    [HttpGet("settings")]
    public async Task<ActionResult<List<SettingDTO>>> GetSettings(CancellationToken ct) =>
        Ok(await settings.ListAsync(ct));

    [HttpPut("settings/{name}")]
    public async Task<ActionResult<bool>> SaveSetting(string name, [FromBody] SettingRequest request, CancellationToken ct)
    {
        await settings.SaveAsync(name, request, ct);
        return Ok(true);
    }

    [HttpDelete("settings/{name}")]
    public async Task<ActionResult<bool>> DeleteSetting(string name, CancellationToken ct) =>
        await settings.DeleteAsync(name, ct) ? Ok(true) : NotFound();
}
