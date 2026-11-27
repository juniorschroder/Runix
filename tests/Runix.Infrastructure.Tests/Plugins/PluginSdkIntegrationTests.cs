using Runix.Core.Models.Plugins;
using Runix.Infrastructure.Plugins;
using Xunit;

namespace Runix.Infrastructure.Tests.Plugins;

public class PluginSdkIntegrationTests
{
    private readonly PluginEnvironmentResolver _resolver = new();

    [Fact]
    public async Task RunScriptAsync_UsingRunixSdk_ProcessesRowsAndReturnsTable()
    {
        var env = await _resolver.ResolveEnvironmentAsync();
        if (!env.IsAvailable) return;

        var tempDir = Path.Combine(Path.GetTempPath(), "runix_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var tempScript = Path.Combine(tempDir, "script.py");

        try
        {
            await File.WriteAllTextAsync(tempScript, @"
from runix_plugin import Runix

ctx = Runix.get_context()
Runix.log(f'Received {ctx.row_count} rows from engine {ctx.database_engine}')

# Mascaramento simples (anonimizar emails)
new_rows = []
for row in ctx.iter_rows_as_dict():
    masked_email = '***@anonymized.com'
    new_rows.append([row['id'], row['name'], masked_email])

Runix.report_progress(100, 'Transformacao concluida')
Runix.return_table(columns=['id', 'name', 'email'], rows=new_rows, title='Dados Anonimizados')
");

            var runner = new SubprocessPluginRunner(_resolver);
            var context = new PluginExecutionContext
            {
                ScriptPath = tempScript,
                WorkingDirectory = tempDir,
                DatabaseEngine = "PostgreSQL",
                Columns = ["id", "name", "email"],
                Rows =
                [
                    [1, "Alice", "alice@corp.com"],
                    [2, "Bob", "bob@corp.com"]
                ]
            };

            var progressList = new List<PluginProgressMessage>();
            var progressMock = new Progress<PluginProgressMessage>(p => progressList.Add(p));

            var result = await runner.RunScriptAsync(context, progress: progressMock);

            Assert.True(result.Success);
            Assert.Contains("Received 2 rows from engine PostgreSQL", result.StandardOutput);
            Assert.Single(result.Outputs);
            
            var tableOutput = result.Outputs[0];
            Assert.Equal(PluginOutputKind.Table, tableOutput.Kind);
            Assert.Equal("Dados Anonimizados", tableOutput.Title);
            Assert.Contains("***@anonymized.com", tableOutput.Data);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }
    }

    [Fact]
    public async Task RunScriptAsync_UsingRunixSdk_ReturnsGeneratedFileAndImage()
    {
        var env = await _resolver.ResolveEnvironmentAsync();
        if (!env.IsAvailable) return;

        var tempDir = Path.Combine(Path.GetTempPath(), "runix_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var tempScript = Path.Combine(tempDir, "export_script.py");

        try
        {
            await File.WriteAllTextAsync(tempScript, @"
import os
from runix_plugin import Runix

# Gerar arquivo de texto/dump
file_path = os.path.join(os.path.dirname(__file__), 'export.parquet')
with open(file_path, 'wb') as f:
    f.write(b'PAR1-dummy-binary-content')

Runix.return_file(file_path, mime_type='application/octet-stream', title='Exportação Parquet')

# Retornar imagem base64 simulada
dummy_png_b64 = 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=='
Runix.return_image(dummy_png_b64, mime_type='image/png', title='Gráfico Gerado')

Runix.return_html('<h1>Relatorio de Conexao</h1><p>Status: OK</p>', title='Dashboard HTML')
");

            var runner = new SubprocessPluginRunner(_resolver);
            var context = new PluginExecutionContext
            {
                ScriptPath = tempScript,
                WorkingDirectory = tempDir
            };

            var result = await runner.RunScriptAsync(context);

            Assert.True(result.Success);
            Assert.Equal(3, result.Outputs.Count);

            var fileOutput = result.Outputs.First(x => x.Kind == PluginOutputKind.File);
            Assert.Equal("Exportação Parquet", fileOutput.Title);
            Assert.NotNull(fileOutput.Data);
            Assert.True(File.Exists(fileOutput.Data));

            var imageOutput = result.Outputs.First(x => x.Kind == PluginOutputKind.ImageBase64);
            Assert.Equal("Gráfico Gerado", imageOutput.Title);
            Assert.NotNull(imageOutput.Data);

            var htmlOutput = result.Outputs.First(x => x.Kind == PluginOutputKind.Html);
            Assert.Equal("Dashboard HTML", htmlOutput.Title);
            Assert.Contains("<h1>Relatorio de Conexao</h1>", htmlOutput.Data);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }
    }
}
