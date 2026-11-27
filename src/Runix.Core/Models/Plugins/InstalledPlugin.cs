namespace Runix.Core.Models.Plugins;

public class InstalledPlugin
{
    public PluginManifest Manifest { get; set; } = new();
    public string DirectoryPath { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public string? IconPath { get; set; }
    public string ScriptPath => Path.Combine(DirectoryPath, Manifest.EntryPoint);
    public bool IsValid => File.Exists(ScriptPath);
}
