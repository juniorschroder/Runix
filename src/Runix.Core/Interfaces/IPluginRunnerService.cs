using Runix.Core.Models.Plugins;

namespace Runix.Core.Interfaces;

public interface IPluginRunnerService
{
    Task<PluginExecutionResult> RunScriptAsync(
        PluginExecutionContext context,
        IProgress<PluginProgressMessage>? progress = null,
        Action<string>? onStdOutLine = null,
        Action<string>? onStdErrLine = null,
        CancellationToken cancellationToken = default);
}
