namespace Runix.Core.Models.Plugins;

public enum PluginOutputKind
{
    Table,
    File,
    ImageBase64,
    Html,
    Text,
    Json
}

public class PluginOutputItem
{
    public PluginOutputKind Kind { get; set; } = PluginOutputKind.Text;
    public string? Title { get; set; }
    public string? MimeType { get; set; }
    public string? Data { get; set; }
    public Dictionary<string, string> Metadata { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
