using System.Diagnostics;
using System.Runtime.InteropServices;
using Runix.Core.Interfaces;
using Runix.Core.Models.Plugins;

namespace Runix.Infrastructure.Plugins;

public class PluginEnvironmentResolver : IPluginEnvironmentResolver
{
    private static readonly string[] ExecutableCandidates = OperatingSystem.IsWindows()
        ? ["python.exe", "python3.exe", "py.exe", "uv.exe"]
        : ["python3", "python", "uv"];

    public async Task<PluginEnvironmentInfo> ResolveEnvironmentAsync(string? customPath = null, CancellationToken cancellationToken = default)
    {
        // 1. Caminho customizado especificado pelo usuário
        if (!string.IsNullOrWhiteSpace(customPath))
        {
            var customCheck = await TestExecutableAsync(customPath, PythonRuntimeKind.Custom, cancellationToken);
            if (customCheck.IsAvailable)
            {
                return customCheck;
            }

            return PluginEnvironmentInfo.Unavailable($"O executável Python customizado não é válido ou não pôde ser executado: {customPath}");
        }

        // 2. Tentar variáveis de ambiente comuns (VIRTUAL_ENV, CONDA_PREFIX)
        var venvDir = Environment.GetEnvironmentVariable("VIRTUAL_ENV");
        if (!string.IsNullOrWhiteSpace(venvDir))
        {
            var venvExe = Path.Combine(venvDir, OperatingSystem.IsWindows() ? "Scripts/python.exe" : "bin/python");
            if (File.Exists(venvExe))
            {
                var venvCheck = await TestExecutableAsync(venvExe, PythonRuntimeKind.Venv, cancellationToken);
                if (venvCheck.IsAvailable) return venvCheck;
            }
        }

        var condaDir = Environment.GetEnvironmentVariable("CONDA_PREFIX");
        if (!string.IsNullOrWhiteSpace(condaDir))
        {
            var condaExe = Path.Combine(condaDir, OperatingSystem.IsWindows() ? "python.exe" : "bin/python");
            if (File.Exists(condaExe))
            {
                var condaCheck = await TestExecutableAsync(condaExe, PythonRuntimeKind.Conda, cancellationToken);
                if (condaCheck.IsAvailable) return condaCheck;
            }
        }

        // 3. Procura no PATH do sistema operacional
        foreach (var candidate in ExecutableCandidates)
        {
            var resolvedPath = FindExecutableInPath(candidate);
            if (resolvedPath != null)
            {
                var kind = candidate.Contains("uv", StringComparison.OrdinalIgnoreCase) ? PythonRuntimeKind.Uv : PythonRuntimeKind.System;
                var check = await TestExecutableAsync(resolvedPath, kind, cancellationToken);
                if (check.IsAvailable)
                {
                    return check;
                }
            }
        }

        // 4. Locais padrão no macOS e Linux
        if (OperatingSystem.IsMacOS())
        {
            string[] macPaths = [
                "/opt/homebrew/bin/python3",
                "/usr/local/bin/python3",
                "/usr/bin/python3",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".pyenv/shims/python3"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "miniconda3/bin/python3"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "anaconda3/bin/python3")
            ];

            foreach (var path in macPaths)
            {
                if (File.Exists(path))
                {
                    var check = await TestExecutableAsync(path, PythonRuntimeKind.System, cancellationToken);
                    if (check.IsAvailable) return check;
                }
            }
        }
        else if (OperatingSystem.IsLinux())
        {
            string[] linuxPaths = [
                "/usr/bin/python3",
                "/usr/local/bin/python3",
                "/bin/python3"
            ];

            foreach (var path in linuxPaths)
            {
                if (File.Exists(path))
                {
                    var check = await TestExecutableAsync(path, PythonRuntimeKind.System, cancellationToken);
                    if (check.IsAvailable) return check;
                }
            }
        }

        return PluginEnvironmentInfo.Unavailable("Nenhum interpretador Python válido (python3, python ou uv) foi encontrado no sistema.");
    }

    public async Task<IReadOnlyList<PluginEnvironmentInfo>> DiscoverAllEnvironmentsAsync(CancellationToken cancellationToken = default)
    {
        var list = new List<PluginEnvironmentInfo>();

        foreach (var candidate in ExecutableCandidates)
        {
            var resolved = FindExecutableInPath(candidate);
            if (resolved != null && !list.Any(x => string.Equals(x.ExecutablePath, resolved, StringComparison.OrdinalIgnoreCase)))
            {
                var kind = candidate.Contains("uv", StringComparison.OrdinalIgnoreCase) ? PythonRuntimeKind.Uv : PythonRuntimeKind.System;
                var check = await TestExecutableAsync(resolved, kind, cancellationToken);
                if (check.IsAvailable)
                {
                    list.Add(check);
                }
            }
        }

        return list;
    }

    private static string? FindExecutableInPath(string executableName)
    {
        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathEnv)) return null;

        var paths = pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        foreach (var dir in paths)
        {
            try
            {
                var full = Path.Combine(dir, executableName);
                if (File.Exists(full))
                {
                    return full;
                }
            }
            catch
            {
                // Ignorar diretórios ilegais no PATH
            }
        }

        return null;
    }

    private static async Task<PluginEnvironmentInfo> TestExecutableAsync(string path, PythonRuntimeKind kind, CancellationToken cancellationToken)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = path,
                Arguments = "--version",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = new Process { StartInfo = psi };
            proc.Start();

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(3));

            await proc.WaitForExitAsync(cts.Token);

            var stdout = (await proc.StandardOutput.ReadToEndAsync(cts.Token)).Trim();
            var stderr = (await proc.StandardError.ReadToEndAsync(cts.Token)).Trim();
            var output = string.IsNullOrWhiteSpace(stdout) ? stderr : stdout;

            if (proc.ExitCode == 0 && !string.IsNullOrWhiteSpace(output))
            {
                return PluginEnvironmentInfo.Available(path, output, kind);
            }

            return PluginEnvironmentInfo.Unavailable($"Executável retornou código de saída {proc.ExitCode}: {output}");
        }
        catch (Exception ex)
        {
            return PluginEnvironmentInfo.Unavailable(ex.Message);
        }
    }
}
