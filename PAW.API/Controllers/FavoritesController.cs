using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using PAW.API.Services;
using PAW.DataAccess.Dashboard;
using PAW.Models.Dashboard;

namespace PAW.API.Controllers;

/// <summary>
/// Favoritos por usuario: CRUD, estadísticas (procedimiento almacenado) y upload/download JSON.
/// Nota de diseño: el userId llega en la ruta porque esta API es un backend interno que solo
/// llama PAW.Web (que es quien autentica con Identity). En producción se protegería con JWT.
/// </summary>
[ApiController]
[Route("api/favorites/{userId}")]
public class FavoritesController(IFavoriteRepository repository, IExchangeService exchangeService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<FavoriteDTO>>> Search(string userId, [FromQuery] FavoriteFilter filter, CancellationToken ct)
    {
        var favorites = await repository.SearchAsync(userId, filter, ct);
        return Ok(favorites.Select(FavoriteMapper.ToDto));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<FavoriteDTO>> GetById(string userId, int id, CancellationToken ct)
    {
        var favorite = await repository.FindAsync(userId, id, ct);
        return favorite is null ? NotFound() : Ok(FavoriteMapper.ToDto(favorite));
    }

    /// <summary>Mapa "sourceId|itemId" → id, para marcar los corazones en el dashboard.</summary>
    [HttpGet("keys")]
    public async Task<ActionResult<Dictionary<string, int>>> Keys(string userId, CancellationToken ct) =>
        Ok(await repository.GetKeysAsync(userId, ct));

    /// <summary>Totales por categoría y tipo de medio, vía dbo.sp_GetFavoriteStats.</summary>
    [HttpGet("stats")]
    public async Task<ActionResult<List<FavoriteStat>>> Stats(string userId, CancellationToken ct) =>
        Ok(await repository.GetStatsAsync(userId, ct));

    [HttpPost]
    public async Task<ActionResult<FavoriteDTO>> Add(string userId, [FromBody] FavoriteRequest request, CancellationToken ct)
    {
        var saved = await exchangeService.AddAsync(userId, request, ct);
        return CreatedAtAction(nameof(GetById), new { userId, id = saved.Id }, saved);
    }

    [HttpDelete("{id:int}")]
    public async Task<ActionResult<bool>> Delete(string userId, int id, CancellationToken ct)
    {
        var deleted = await repository.DeleteAsync(userId, id, ct);
        return deleted ? Ok(true) : NotFound();
    }

    /// <summary>Download: favoritos (con los mismos filtros de la búsqueda) en el formato común v1.0.</summary>
    [HttpGet("export")]
    public async Task<IActionResult> Export(string userId, [FromQuery] FavoriteFilter filter, CancellationToken ct)
    {
        var export = await exchangeService.ExportAsync(userId, filter, ct);
        var bytes = Encoding.UTF8.GetBytes(export.ToJson());
        return File(bytes, "application/json", $"favoritos-{DateTime.UtcNow:yyyyMMdd-HHmm}.json");
    }

    /// <summary>
    /// Upload: recibe un archivo del formato común (de este u otro grupo), lo valida contra el
    /// schema y lo guarda en favoritos. Items con el mismo id de fuente + item se reemplazan.
    /// </summary>
    [HttpPost("import")]
    public async Task<ActionResult<ImportResult>> Import(string userId, [FromBody] JsonElement file,
        [FromQuery] string? origin, [FromQuery] string? mood, CancellationToken ct)
    {
        var result = await exchangeService.ImportAsync(userId, file.GetRawText(), origin, mood, ct);
        return Ok(result);
    }
}
