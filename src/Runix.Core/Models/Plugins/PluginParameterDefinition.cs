namespace Runix.Core.Models.Plugins;

public enum PluginParameterType
{
    String,
    Number,
    Boolean,
    Select,
    File
}

public class PluginParameterDefinition
{
    public string Name { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public PluginParameterType Type { get; set; } = PluginParameterType.String;
    public object? DefaultValue { get; set; }
    public string? Description { get; set; }
    public bool IsRequired { get; set; }
    public List<string> Options { get; set; } = [];
}
