namespace Runix.Core.Models.Plugins;

public class PluginExecutionResult
{
    public bool Success { get; set; }
    public int ExitCode { get; set; }
    public long ExecutionTimeMs { get; set; }
    public string StandardOutput { get; set; } = string.Empty;
    public string StandardError { get; set; } = string.Empty;
    public List<PluginOutputItem> Outputs { get; set; } = [];
    public string? ErrorMessage { get; set; }

    public static PluginExecutionResult Failed(string error, int exitCode = -1, string stdout = "", string stderr = "") => new()
    {
        Success = false,
        ErrorMessage = error,
        ExitCode = exitCode,
        StandardOutput = stdout,
        StandardError = stderr
    };

    public static PluginExecutionResult Succeeded(List<PluginOutputItem> outputs, string stdout = "", string stderr = "", long elapsedMs = 0) => new()
    {
        Success = true,
        ExitCode = 0,
        Outputs = outputs,
        StandardOutput = stdout,
        StandardError = stderr,
        ExecutionTimeMs = elapsedMs
    };
}
