using System.IO;
using System.Linq;

namespace Runix.Core.Models.Plugins;

public class InstalledPlugin
{
    public PluginManifest Manifest { get; set; } = new();
    public string DirectoryPath { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public string? IconPath { get; set; }
    public string ScriptPath => Path.Combine(DirectoryPath, Manifest.EntryPoint);
    public bool IsValid => File.Exists(ScriptPath);

    public string StatusBadgeText => IsEnabled ? "Ativo" : "Inativo";
    public string StatusBadgeForeground => IsEnabled ? "#34d399" : "#94a3b8";
    public string StatusBadgeBackground => IsEnabled ? "#064e3b" : "#1e293b";
    public string StatusBadgeBorder => IsEnabled ? "#059669" : "#334155";

    public string TargetsSummary => Manifest.Targets != null && Manifest.Targets.Count > 0
        ? string.Join(" • ", Manifest.Targets.Select(t => t.ToLowerInvariant() switch
        {
            "datagrid" => "📋 Tabela",
            "query_editor" => "💻 Editor SQL",
            "command_palette" => "⌘K Palette",
            _ => t
        }))
        : "Nenhum alvo";

    public string ParametersSummary => Manifest.Parameters != null && Manifest.Parameters.Count > 0
        ? $"⚙ {Manifest.Parameters.Count} parâmetro(s)"
        : string.Empty;
}
