using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Runix.Core.Interfaces;
using Runix.Core.Models.Plugins;

namespace Runix.Infrastructure.Plugins;

public class SubprocessPluginRunner : IPluginRunnerService
{
    private readonly IPluginEnvironmentResolver _environmentResolver;
    private const string ProtocolPrefix = "@@RUNIX:";

    public SubprocessPluginRunner(IPluginEnvironmentResolver environmentResolver)
    {
        _environmentResolver = environmentResolver;
    }

    public async Task<PluginExecutionResult> RunScriptAsync(
        PluginExecutionContext context,
        IProgress<PluginProgressMessage>? progress = null,
        Action<string>? onStdOutLine = null,
        Action<string>? onStdErrLine = null,
        CancellationToken cancellationToken = default)
    {
        var env = await _environmentResolver.ResolveEnvironmentAsync(context.CustomPythonPath, cancellationToken);
        if (!env.IsAvailable || string.IsNullOrEmpty(env.ExecutablePath))
        {
            return PluginExecutionResult.Failed(env.ErrorMessage ?? "Ambiente Python não disponível.");
        }

        if (!File.Exists(context.ScriptPath))
        {
            return PluginExecutionResult.Failed($"Script do plugin não encontrado no caminho: {context.ScriptPath}");
        }

        var stopwatch = Stopwatch.StartNew();
        var stdoutBuilder = new StringBuilder();
        var stderrBuilder = new StringBuilder();
        var outputs = new List<PluginOutputItem>();

        var workingDir = context.WorkingDirectory ?? Path.GetDirectoryName(context.ScriptPath) ?? Environment.CurrentDirectory;

        // Injetar runix_plugin.py no diretório de execução para que 'import runix_plugin' funcione imediatamente
        try
        {
            await PluginSdkProvider.EnsureSdkFileAsync(workingDir, cancellationToken);
        }
        catch
        {
            // Se o diretório for somente leitura, continuar sem falhar prematuramente
        }

        var psi = new ProcessStartInfo
        {
            FileName = env.ExecutablePath,
            Arguments = $"\"{context.ScriptPath}\"",
            WorkingDirectory = workingDir,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        // Injetar variáveis de ambiente complementares
        foreach (var (k, v) in context.EnvironmentVariables)
        {
            psi.EnvironmentVariables[k] = v;
        }

        // Variável indicando que está rodando sob o RUNIX
        psi.EnvironmentVariables["RUNIX_STUDIO"] = "1";
        psi.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";

        using var process = new Process { StartInfo = psi };
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (context.Timeout > TimeSpan.Zero)
        {
            linkedCts.CancelAfter(context.Timeout);
        }

        try
        {
            process.Start();

            // 1. Enviar payload de contexto de entrada via STDIN
            var inputPayload = new
            {
                plugin_id = context.PluginId,
                plugin_name = context.PluginName,
                database_engine = context.DatabaseEngine,
                database_name = context.DatabaseName,
                current_schema = context.CurrentSchema,
                original_query = context.OriginalQuery,
                parameters = context.Parameters,
                columns = context.Columns,
                rows = context.Rows
            };

            var jsonInput = JsonSerializer.Serialize(inputPayload);
            await process.StandardInput.WriteLineAsync(jsonInput.AsMemory(), linkedCts.Token);
            await process.StandardInput.FlushAsync(linkedCts.Token);
            process.StandardInput.Close();

            // 2. Leitura assíncrona de STDOUT e STDERR
            var stdoutTask = Task.Run(async () =>
            {
                while (true)
                {
                    var line = await process.StandardOutput.ReadLineAsync(linkedCts.Token);
                    if (line == null) break;

                    if (line.StartsWith(ProtocolPrefix, StringComparison.Ordinal))
                    {
                        ProcessProtocolLine(line.Substring(ProtocolPrefix.Length), outputs, progress);
                    }
                    else
                    {
                        stdoutBuilder.AppendLine(line);
                        onStdOutLine?.Invoke(line);
                    }
                }
            }, linkedCts.Token);

            var stderrTask = Task.Run(async () =>
            {
                while (true)
                {
                    var line = await process.StandardError.ReadLineAsync(linkedCts.Token);
                    if (line == null) break;

                    stderrBuilder.AppendLine(line);
                    onStdErrLine?.Invoke(line);
                }
            }, linkedCts.Token);

            await Task.WhenAll(stdoutTask, stderrTask);
            await process.WaitForExitAsync(linkedCts.Token);

            stopwatch.Stop();

            if (process.ExitCode != 0)
            {
                var errorMsg = stderrBuilder.ToString().Trim();
                if (string.IsNullOrWhiteSpace(errorMsg)) errorMsg = $"O processo do script finalizou com erro (Exit Code: {process.ExitCode}).";
                return PluginExecutionResult.Failed(errorMsg, process.ExitCode, stdoutBuilder.ToString(), stderrBuilder.ToString());
            }

            return PluginExecutionResult.Succeeded(outputs, stdoutBuilder.ToString(), stderrBuilder.ToString(), stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException)
        {
            TryKillProcessTree(process);
            var isTimeout = !cancellationToken.IsCancellationRequested && linkedCts.IsCancellationRequested;
            var reason = isTimeout ? $"Execução cancelada por tempo limite ({context.Timeout.TotalSeconds}s)." : "Execução cancelada pelo usuário.";
            return PluginExecutionResult.Failed(reason, -1, stdoutBuilder.ToString(), stderrBuilder.ToString());
        }
        catch (Exception ex)
        {
            TryKillProcessTree(process);
            return PluginExecutionResult.Failed($"Erro ao executar subprocesso do plugin: {ex.Message}", -1, stdoutBuilder.ToString(), stderrBuilder.ToString());
        }
    }

    private static void ProcessProtocolLine(string payload, List<PluginOutputItem> outputs, IProgress<PluginProgressMessage>? progress)
    {
        try
        {
            using var doc = JsonDocument.Parse(payload);
            var root = doc.RootElement;
            if (!root.TryGetProperty("type", out var typeProp)) return;

            var type = typeProp.GetString();
            switch (type?.ToLowerInvariant())
            {
                case "progress":
                    var pct = root.TryGetProperty("percentage", out var p) ? p.GetInt32() : 0;
                    var msg = root.TryGetProperty("message", out var m) ? m.GetString() : null;
                    var step = root.TryGetProperty("step", out var s) ? s.GetInt32() : 0;
                    var total = root.TryGetProperty("total", out var t) ? t.GetInt32() : 0;
                    progress?.Report(new PluginProgressMessage
                    {
                        Percentage = Math.Clamp(pct, 0, 100),
                        StatusMessage = msg,
                        CurrentStep = step,
                        TotalSteps = total
                    });
                    break;

                case "table":
                    outputs.Add(new PluginOutputItem
                    {
                        Kind = PluginOutputKind.Table,
                        Title = root.TryGetProperty("title", out var tt) ? tt.GetString() : "Resultado do Plugin",
                        Data = root.TryGetProperty("data", out var td) ? td.GetRawText() : "[]"
                    });
                    break;

                case "file":
                    outputs.Add(new PluginOutputItem
                    {
                        Kind = PluginOutputKind.File,
                        Title = root.TryGetProperty("title", out var ft) ? ft.GetString() : "Arquivo Gerado",
                        Data = root.TryGetProperty("path", out var fp) ? fp.GetString() : null,
                        MimeType = root.TryGetProperty("mime_type", out var fm) ? fm.GetString() : "application/octet-stream"
                    });
                    break;

                case "image":
                    outputs.Add(new PluginOutputItem
                    {
                        Kind = PluginOutputKind.ImageBase64,
                        Title = root.TryGetProperty("title", out var it) ? it.GetString() : "Gráfico do Plugin",
                        Data = root.TryGetProperty("data", out var id) ? id.GetString() : null,
                        MimeType = root.TryGetProperty("mime_type", out var im) ? im.GetString() : "image/png"
                    });
                    break;

                case "html":
                    outputs.Add(new PluginOutputItem
                    {
                        Kind = PluginOutputKind.Html,
                        Title = root.TryGetProperty("title", out var ht) ? ht.GetString() : "Relatório HTML",
                        Data = root.TryGetProperty("html", out var hd) ? hd.GetString() : null
                    });
                    break;
            }
        }
        catch
        {
            // Ignorar linhas de protocolo malformadas
        }
    }

    private static void TryKillProcessTree(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Ignorar exceções ao tentar encerrar processo
        }
    }
}
