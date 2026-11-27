using System.Text.Json;
using Runix.Core.Models.Plugins;
using Runix.Infrastructure.Plugins;
using Xunit;

namespace Runix.Infrastructure.Tests.Plugins;

public class SubprocessPluginRunnerTests
{
    private readonly PluginEnvironmentResolver _resolver = new();

    [Fact]
    public async Task RunScriptAsync_WithInvalidScriptPath_ReturnsFailed()
    {
        var runner = new SubprocessPluginRunner(_resolver);
        var context = new PluginExecutionContext
        {
            ScriptPath = "/non/existent/script.py"
        };

        var result = await runner.RunScriptAsync(context);

        Assert.False(result.Success);
        Assert.Contains("não encontrado", result.ErrorMessage);
    }

    [Fact]
    public async Task RunScriptAsync_ExecutesValidPythonScript_CapturesOutputAndSuccess()
    {
        var env = await _resolver.ResolveEnvironmentAsync();
        if (!env.IsAvailable)
        {
            // Pular teste se máquina não tiver Python
            return;
        }

        var tempScript = Path.GetTempFileName() + ".py";
        try
        {
            await File.WriteAllTextAsync(tempScript, @"
import sys
print('Hello from Python runner!')
sys.stderr.write('Warning message logged\n')
");

            var runner = new SubprocessPluginRunner(_resolver);
            var context = new PluginExecutionContext
            {
                ScriptPath = tempScript
            };

            var stdOutLines = new List<string>();
            var stdErrLines = new List<string>();

            var result = await runner.RunScriptAsync(
                context,
                onStdOutLine: line => stdOutLines.Add(line),
                onStdErrLine: line => stdErrLines.Add(line)
            );

            Assert.True(result.Success);
            Assert.Equal(0, result.ExitCode);
            Assert.Contains("Hello from Python runner!", result.StandardOutput);
            Assert.Contains("Warning message logged", result.StandardError);
            Assert.Contains("Hello from Python runner!", stdOutLines);
            Assert.Contains("Warning message logged", stdErrLines);
        }
        finally
        {
            if (File.Exists(tempScript)) File.Delete(tempScript);
        }
    }

    [Fact]
    public async Task RunScriptAsync_WithProtocolLines_ParsesOutputsAndProgress()
    {
        var env = await _resolver.ResolveEnvironmentAsync();
        if (!env.IsAvailable) return;

        var tempScript = Path.GetTempFileName() + ".py";
        try
        {
            await File.WriteAllTextAsync(tempScript, @"
import sys, json

print('Starting script...')
print('@@RUNIX:' + json.dumps({'type': 'progress', 'percentage': 50, 'message': 'Processing chunk'}))
print('@@RUNIX:' + json.dumps({'type': 'table', 'title': 'Clean Data', 'data': [{'id': 1, 'name': 'Runix'}]}))
print('Done!')
");

            var runner = new SubprocessPluginRunner(_resolver);
            var context = new PluginExecutionContext { ScriptPath = tempScript };

            var progressMessages = new List<PluginProgressMessage>();
            var progressMock = new Progress<PluginProgressMessage>(p => progressMessages.Add(p));

            var result = await runner.RunScriptAsync(context, progress: progressMock);

            Assert.True(result.Success);
            Assert.Single(result.Outputs);
            var tableOutput = result.Outputs[0];
            Assert.Equal(PluginOutputKind.Table, tableOutput.Kind);
            Assert.Equal("Clean Data", tableOutput.Title);
            Assert.Contains("Runix", tableOutput.Data);
        }
        finally
        {
            if (File.Exists(tempScript)) File.Delete(tempScript);
        }
    }

    [Fact]
    public async Task RunScriptAsync_WhenCancelled_TerminatesGracefully()
    {
        var env = await _resolver.ResolveEnvironmentAsync();
        if (!env.IsAvailable) return;

        var tempScript = Path.GetTempFileName() + ".py";
        try
        {
            await File.WriteAllTextAsync(tempScript, @"
import time
time.sleep(10)
print('Never reached')
");

            var runner = new SubprocessPluginRunner(_resolver);
            var context = new PluginExecutionContext
            {
                ScriptPath = tempScript,
                Timeout = TimeSpan.FromSeconds(1) // Timeout curto
            };

            var result = await runner.RunScriptAsync(context);

            Assert.False(result.Success);
            Assert.Contains("tempo limite", result.ErrorMessage);
        }
        finally
        {
            if (File.Exists(tempScript)) File.Delete(tempScript);
        }
    }
}
