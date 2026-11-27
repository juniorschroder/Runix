namespace Runix.Core.Models.Plugins;

public class PluginExecutionContext
{
    public string PluginId { get; set; } = string.Empty;
    public string PluginName { get; set; } = string.Empty;
    public string ScriptPath { get; set; } = string.Empty;
    public string? WorkingDirectory { get; set; }
    public string? CustomPythonPath { get; set; }
    public TimeSpan Timeout { get; set; } = TimeSpan.FromMinutes(2);
    
    // Conexão e contexto SQL
    public string? DatabaseEngine { get; set; }
    public string? DatabaseName { get; set; }
    public string? CurrentSchema { get; set; }
    public string? OriginalQuery { get; set; }

    // Parâmetros de entrada informados pelo usuário
    public Dictionary<string, object?> Parameters { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // Dados tabulares em formato JSON leve (colunas e linhas)
    public List<string> Columns { get; set; } = [];
    public List<List<object?>> Rows { get; set; } = [];

    // Variáveis de ambiente complementares
    public Dictionary<string, string> EnvironmentVariables { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
