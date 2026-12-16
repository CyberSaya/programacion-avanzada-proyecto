using PAW.Models.Dashboard;

namespace PAW.Web.Models;

public class SettingsViewModel
{
    public List<SettingDTO> Settings { get; set; } = new();
    public string? Error { get; set; }
}
