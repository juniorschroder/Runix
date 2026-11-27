using System.Text;
using System.Text.Json;
using Runix.Core.Interfaces;
using Runix.Core.Models.Plugins;

namespace Runix.Infrastructure.Plugins;

public class PluginStorageService : IPluginStorageService
{
    private readonly string _pluginsDirectory;
    private readonly string _stateFilePath;
    private readonly PluginPackageEngine _packageEngine;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public PluginStorageService(string? customBaseDirectory = null, PluginPackageEngine? packageEngine = null)
    {
        _pluginsDirectory = customBaseDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".runix",
            "plugins"
        );
        _stateFilePath = Path.Combine(_pluginsDirectory, "plugins_state.json");
        _packageEngine = packageEngine ?? new PluginPackageEngine();

        Directory.CreateDirectory(_pluginsDirectory);
    }

    public string PluginsDirectory => _pluginsDirectory;

    public async Task<IReadOnlyList<InstalledPlugin>> GetInstalledPluginsAsync(CancellationToken cancellationToken = default)
    {
        var stateMap = await LoadStateMapAsync(cancellationToken);
        var plugins = new List<InstalledPlugin>();

        if (!Directory.Exists(_pluginsDirectory))
        {
            return plugins;
        }

        foreach (var subDir in Directory.GetDirectories(_pluginsDirectory))
        {
            var manifestFile = Path.Combine(subDir, "plugin.json");
            if (!File.Exists(manifestFile)) continue;

            try
            {
                var json = await File.ReadAllTextAsync(manifestFile, Encoding.UTF8, cancellationToken);
                var manifest = JsonSerializer.Deserialize<PluginManifest>(json, JsonOptions);
                if (manifest != null && manifest.Validate().IsValid)
                {
                    var isEnabled = true;
                    if (stateMap.TryGetValue(manifest.Id, out var state))
                    {
                        isEnabled = state.Enabled;
                    }

                    string? iconPath = null;
                    if (!string.IsNullOrWhiteSpace(manifest.Icon))
                    {
                        var candidate = Path.Combine(subDir, manifest.Icon);
                        if (File.Exists(candidate)) iconPath = candidate;
                    }

                    plugins.Add(new InstalledPlugin
                    {
                        Manifest = manifest,
                        DirectoryPath = subDir,
                        IsEnabled = isEnabled,
                        IconPath = iconPath
                    });
                }
            }
            catch
            {
                // Ignorar diretórios com manifestos inválidos
            }
        }

        return plugins.OrderBy(p => p.Manifest.Name).ToList();
    }

    public async Task<InstalledPlugin?> GetPluginByIdAsync(string pluginId, CancellationToken cancellationToken = default)
    {
        var all = await GetInstalledPluginsAsync(cancellationToken);
        return all.FirstOrDefault(p => string.Equals(p.Manifest.Id, pluginId, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<InstalledPlugin> ImportPluginPackageAsync(string rpluginFilePath, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        // 1. Extrair temporariamente para ler o ID do manifesto
        var tempFolder = Path.Combine(Path.GetTempPath(), "runix_import_" + Guid.NewGuid().ToString("N"));
        try
        {
            var manifest = await _packageEngine.ExtractPackageAsync(rpluginFilePath, tempFolder, overwrite: true, cancellationToken);
            var finalDestination = Path.Combine(_pluginsDirectory, manifest.Id);

            if (Directory.Exists(finalDestination))
            {
                if (!overwrite)
                {
                    throw new InvalidOperationException($"O plugin com ID '{manifest.Id}' já está instalado. Ative a opção de sobrescrever para atualizar.");
                }

                Directory.Delete(finalDestination, recursive: true);
            }

            // Mover diretório extraído para a pasta oficial de plugins
            Directory.Move(tempFolder, finalDestination);

            // Garantir estado ativado por padrão
            await TogglePluginStatusAsync(manifest.Id, enabled: true, cancellationToken);

            return new InstalledPlugin
            {
                Manifest = manifest,
                DirectoryPath = finalDestination,
                IsEnabled = true,
                IconPath = !string.IsNullOrWhiteSpace(manifest.Icon) ? Path.Combine(finalDestination, manifest.Icon) : null
            };
        }
        finally
        {
            if (Directory.Exists(tempFolder))
            {
                try { Directory.Delete(tempFolder, true); } catch { }
            }
        }
    }

    public async Task<string> ExportPluginPackageAsync(string pluginId, string destinationFilePath, CancellationToken cancellationToken = default)
    {
        var plugin = await GetPluginByIdAsync(pluginId, cancellationToken);
        if (plugin == null)
        {
            throw new KeyNotFoundException($"Plugin com ID '{pluginId}' não encontrado para exportação.");
        }

        return await _packageEngine.PackDirectoryAsync(plugin.DirectoryPath, destinationFilePath, cancellationToken);
    }

    public async Task<bool> TogglePluginStatusAsync(string pluginId, bool enabled, CancellationToken cancellationToken = default)
    {
        var stateMap = await LoadStateMapAsync(cancellationToken);
        stateMap[pluginId] = new PluginStateRecord { Enabled = enabled };
        await SaveStateMapAsync(stateMap, cancellationToken);
        return true;
    }

    public async Task<bool> DeletePluginAsync(string pluginId, CancellationToken cancellationToken = default)
    {
        var plugin = await GetPluginByIdAsync(pluginId, cancellationToken);
        if (plugin == null) return false;

        if (Directory.Exists(plugin.DirectoryPath))
        {
            Directory.Delete(plugin.DirectoryPath, recursive: true);
        }

        var stateMap = await LoadStateMapAsync(cancellationToken);
        if (stateMap.Remove(pluginId))
        {
            await SaveStateMapAsync(stateMap, cancellationToken);
        }

        return true;
    }

    private async Task<Dictionary<string, PluginStateRecord>> LoadStateMapAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_stateFilePath))
        {
            return new Dictionary<string, PluginStateRecord>(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            var json = await File.ReadAllTextAsync(_stateFilePath, Encoding.UTF8, cancellationToken);
            return JsonSerializer.Deserialize<Dictionary<string, PluginStateRecord>>(json, JsonOptions)
                   ?? new Dictionary<string, PluginStateRecord>(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new Dictionary<string, PluginStateRecord>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private async Task SaveStateMapAsync(Dictionary<string, PluginStateRecord> stateMap, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(stateMap, JsonOptions);
        await File.WriteAllTextAsync(_stateFilePath, json, Encoding.UTF8, cancellationToken);
    }

    private class PluginStateRecord
    {
        public bool Enabled { get; set; } = true;
    }
}
