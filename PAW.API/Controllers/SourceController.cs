using Microsoft.AspNetCore.Mvc;
using PAW.Architecture.Readers;
using PAW.Models.Exchange;

namespace PAW.API.Controllers;

[ApiController]
[Route("[controller]")]
public class SourceController : ControllerBase
{
  
    private const string GroupName = "Grupo 7";

    private readonly IEnumerable<ISourceReader> _readers;

    public SourceController(IEnumerable<ISourceReader> readers)
    {
        _readers = readers;
    }

    [HttpGet]
    public IActionResult GetAll()
    {
        var sources = _readers.Select(r => new { r.Id, r.Name, r.Url, r.Category });
        return Ok(sources);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(string id)
    {
        var reader = _readers.FirstOrDefault(r => r.Id == id);
        if (reader is null)
            return NotFound(new { error = $"No existe la fuente '{id}'." });

        try
        {
            ExportSource source = await reader.ReadAsync();

            var export = new DashboardExport
            {
                ExportedAt = DateTime.UtcNow,
                ExportedBy = GroupName,
                Sources = new List<ExportSource> { source }
            };

            // Content() con ToJson() garantiza el serializador acordado entre grupos.
            return Content(export.ToJson(), "application/json");
        }
        catch (Exception ex)
        {
           
            return StatusCode(StatusCodes.Status502BadGateway, new { error = ex.Message });
        }
    }
}