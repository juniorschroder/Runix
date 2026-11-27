using System.IO.Compression;
using System.Text.Json;
using Runix.Core.Models.Plugins;
using Runix.Infrastructure.Plugins;
using Xunit;

namespace Runix.Infrastructure.Tests.Plugins;

public class PluginPackageEngineTests
{
    [Fact]
    public async Task PackDirectoryAsync_ValidDirectory_CreatesRPluginArchive()
    {
        var tempSourceDir = Path.Combine(Path.GetTempPath(), "runix_pack_" + Guid.NewGuid().ToString("N"));
        var tempOutputFile = Path.Combine(Path.GetTempPath(), "test_plugin.rplugin");
        Directory.CreateDirectory(tempSourceDir);

        try
        {
            var manifest = new PluginManifest
            {
                Id = "custom-exporter",
                Name = "Custom Parquet Exporter",
                Version = "1.2.0",
                Author = "Runix Team",
                Description = "Exporta dados diretamente para formato Parquet",
                EntryPoint = "main.py"
            };

            await File.WriteAllTextAsync(Path.Combine(tempSourceDir, "plugin.json"), JsonSerializer.Serialize(manifest));
            await File.WriteAllTextAsync(Path.Combine(tempSourceDir, "main.py"), "print('hello')");

            var engine = new PluginPackageEngine();
            var resultPath = await engine.PackDirectoryAsync(tempSourceDir, tempOutputFile);

            Assert.Equal(tempOutputFile, resultPath);
            Assert.True(File.Exists(tempOutputFile));

            using var zip = ZipFile.OpenRead(tempOutputFile);
            Assert.NotNull(zip.GetEntry("plugin.json"));
            Assert.NotNull(zip.GetEntry("main.py"));
        }
        finally
        {
            if (Directory.Exists(tempSourceDir)) Directory.Delete(tempSourceDir, true);
            if (File.Exists(tempOutputFile)) File.Delete(tempOutputFile);
        }
    }

    [Fact]
    public async Task ExtractPackageAsync_ValidArchive_ExtractsFilesAndReturnsManifest()
    {
        var tempSourceDir = Path.Combine(Path.GetTempPath(), "runix_source_" + Guid.NewGuid().ToString("N"));
        var tempExtractDir = Path.Combine(Path.GetTempPath(), "runix_extract_" + Guid.NewGuid().ToString("N"));
        var tempOutputFile = Path.Combine(Path.GetTempPath(), "package_to_extract.rplugin");
        Directory.CreateDirectory(tempSourceDir);

        try
        {
            var manifest = new PluginManifest
            {
                Id = "masking-tool",
                Name = "LGPD Data Masker",
                Version = "2.0.0",
                EntryPoint = "run.py"
            };

            await File.WriteAllTextAsync(Path.Combine(tempSourceDir, "plugin.json"), JsonSerializer.Serialize(manifest));
            await File.WriteAllTextAsync(Path.Combine(tempSourceDir, "run.py"), "import sys\nprint('Masking...')");

            var engine = new PluginPackageEngine();
            await engine.PackDirectoryAsync(tempSourceDir, tempOutputFile);

            var extractedManifest = await engine.ExtractPackageAsync(tempOutputFile, tempExtractDir);

            Assert.NotNull(extractedManifest);
            Assert.Equal("masking-tool", extractedManifest.Id);
            Assert.Equal("LGPD Data Masker", extractedManifest.Name);
            Assert.True(File.Exists(Path.Combine(tempExtractDir, "run.py")));
            Assert.True(File.Exists(Path.Combine(tempExtractDir, "plugin.json")));
        }
        finally
        {
            if (Directory.Exists(tempSourceDir)) Directory.Delete(tempSourceDir, true);
            if (Directory.Exists(tempExtractDir)) Directory.Delete(tempExtractDir, true);
            if (File.Exists(tempOutputFile)) File.Delete(tempOutputFile);
        }
    }
}
