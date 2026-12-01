using PAW.Models.Exchange;

namespace PAW.Web.Models;

public class SourceViewModel
{
    
    public List<ExportSource> Sources { get; set; } = new();

   
    public List<string> Errors { get; set; } = new();
}