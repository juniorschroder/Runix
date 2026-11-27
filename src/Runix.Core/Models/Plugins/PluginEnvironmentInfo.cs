namespace Runix.Core.Models.Plugins;

public enum PythonRuntimeKind
{
    System,
    Venv,
    Conda,
    Uv,
    Custom
}

public class PluginEnvironmentInfo
{
    public bool IsAvailable { get; set; }
    public string? ExecutablePath { get; set; }
    public string? Version { get; set; }
    public PythonRuntimeKind RuntimeKind { get; set; } = PythonRuntimeKind.System;
    public string? ErrorMessage { get; set; }

    public static PluginEnvironmentInfo Unavailable(string errorMessage) => new()
    {
        IsAvailable = false,
        ErrorMessage = errorMessage
    };

    public static PluginEnvironmentInfo Available(string path, string version, PythonRuntimeKind kind = PythonRuntimeKind.System) => new()
    {
        IsAvailable = true,
        ExecutablePath = path,
        Version = version,
        RuntimeKind = kind
    };
}
