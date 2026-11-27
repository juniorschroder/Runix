using Runix.Core.Models.Plugins;

namespace Runix.Core.Interfaces;

public interface IPluginStorageService
{
    string PluginsDirectory { get; }
    Task<IReadOnlyList<InstalledPlugin>> GetInstalledPluginsAsync(CancellationToken cancellationToken = default);
    Task<InstalledPlugin?> GetPluginByIdAsync(string pluginId, CancellationToken cancellationToken = default);
    Task<InstalledPlugin> ImportPluginPackageAsync(string rpluginFilePath, bool overwrite = false, CancellationToken cancellationToken = default);
    Task<InstalledPlugin> CreatePluginAsync(PluginManifest manifest, string initialScriptContent, CancellationToken cancellationToken = default);
    Task<string> ExportPluginPackageAsync(string pluginId, string destinationFilePath, CancellationToken cancellationToken = default);
    Task<bool> TogglePluginStatusAsync(string pluginId, bool enabled, CancellationToken cancellationToken = default);
    Task<bool> DeletePluginAsync(string pluginId, CancellationToken cancellationToken = default);
}
