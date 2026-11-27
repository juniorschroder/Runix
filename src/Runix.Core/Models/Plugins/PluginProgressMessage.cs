namespace Runix.Core.Models.Plugins;

public class PluginProgressMessage
{
    public int Percentage { get; set; }
    public string? StatusMessage { get; set; }
    public int CurrentStep { get; set; }
    public int TotalSteps { get; set; }
}
