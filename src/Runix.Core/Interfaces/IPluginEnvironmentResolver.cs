using Runix.Core.Models.Plugins;

namespace Runix.Core.Interfaces;

public interface IPluginEnvironmentResolver
{
    Task<PluginEnvironmentInfo> ResolveEnvironmentAsync(string? customPath = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PluginEnvironmentInfo>> DiscoverAllEnvironmentsAsync(CancellationToken cancellationToken = default);
}
