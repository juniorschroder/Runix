using System.Text.Json.Serialization;

namespace Runix.Core.Models.Plugins;

public class PluginManifest
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("version")]
    public string Version { get; set; } = "1.0.0";

    [JsonPropertyName("author")]
    public string? Author { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("entry_point")]
    public string EntryPoint { get; set; } = "main.py";

    [JsonPropertyName("icon")]
    public string? Icon { get; set; }

    [JsonPropertyName("targets")]
    public List<string> Targets { get; set; } = ["datagrid", "query_editor", "command_palette"];

    [JsonPropertyName("parameters")]
    public List<PluginParameterDefinition> Parameters { get; set; } = [];

    [JsonPropertyName("dependencies")]
    public List<string> Dependencies { get; set; } = [];

    [JsonPropertyName("min_runix_version")]
    public string? MinRunixVersion { get; set; } = "2.2.0";

    public bool SupportsTarget(PluginExtensionTarget target)
    {
        if (target == PluginExtensionTarget.DataGrid) return Targets.Any(t => t.Equals("datagrid", StringComparison.OrdinalIgnoreCase));
        if (target == PluginExtensionTarget.QueryEditor) return Targets.Any(t => t.Equals("query_editor", StringComparison.OrdinalIgnoreCase));
        if (target == PluginExtensionTarget.CommandPalette) return Targets.Any(t => t.Equals("command_palette", StringComparison.OrdinalIgnoreCase));
        if (target == PluginExtensionTarget.ToolsMenu) return Targets.Any(t => t.Equals("tools_menu", StringComparison.OrdinalIgnoreCase));
        return false;
    }

    public (bool IsValid, string? ErrorMessage) Validate()
    {
        if (string.IsNullOrWhiteSpace(Id)) return (false, "O campo 'id' do manifesto é obrigatório.");
        if (string.IsNullOrWhiteSpace(Name)) return (false, "O campo 'name' do manifesto é obrigatório.");
        if (string.IsNullOrWhiteSpace(EntryPoint)) return (false, "O campo 'entry_point' do manifesto é obrigatório.");
        return (true, null);
    }
}
