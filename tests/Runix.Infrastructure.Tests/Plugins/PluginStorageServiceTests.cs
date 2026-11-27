using System.Text.Json;
using Runix.Core.Models.Plugins;
using Runix.Infrastructure.Plugins;
using Xunit;

namespace Runix.Infrastructure.Tests.Plugins;

public class PluginStorageServiceTests
{
    [Fact]
    public async Task ImportPluginPackageAsync_ExtractsAndRegistersPlugin()
    {
        var tempBaseDir = Path.Combine(Path.GetTempPath(), "runix_storage_" + Guid.NewGuid().ToString("N"));
        var tempSourceDir = Path.Combine(Path.GetTempPath(), "runix_sample_plugin_" + Guid.NewGuid().ToString("N"));
        var packagePath = Path.Combine(Path.GetTempPath(), "sample.rplugin");
        Directory.CreateDirectory(tempSourceDir);

        try
        {
            var manifest = new PluginManifest
            {
                Id = "sample-importer",
                Name = "Sample Importer Plugin",
                Version = "1.0.0",
                EntryPoint = "main.py"
            };

            await File.WriteAllTextAsync(Path.Combine(tempSourceDir, "plugin.json"), JsonSerializer.Serialize(manifest));
            await File.WriteAllTextAsync(Path.Combine(tempSourceDir, "main.py"), "print('hello from plugin')");

            var packageEngine = new PluginPackageEngine();
            await packageEngine.PackDirectoryAsync(tempSourceDir, packagePath);

            var storage = new PluginStorageService(tempBaseDir, packageEngine);
            var installed = await storage.ImportPluginPackageAsync(packagePath);

            Assert.NotNull(installed);
            Assert.Equal("sample-importer", installed.Manifest.Id);
            Assert.True(installed.IsEnabled);
            Assert.True(installed.IsValid);

            // Verificar catálogo de instalados
            var all = await storage.GetInstalledPluginsAsync();
            Assert.Single(all);
            Assert.Equal("sample-importer", all[0].Manifest.Id);
        }
        finally
        {
            if (Directory.Exists(tempBaseDir)) Directory.Delete(tempBaseDir, true);
            if (Directory.Exists(tempSourceDir)) Directory.Delete(tempSourceDir, true);
            if (File.Exists(packagePath)) File.Delete(packagePath);
        }
    }

    [Fact]
    public async Task TogglePluginStatusAsync_PersistsStatus()
    {
        var tempBaseDir = Path.Combine(Path.GetTempPath(), "runix_storage_toggle_" + Guid.NewGuid().ToString("N"));
        var tempSourceDir = Path.Combine(tempBaseDir, "mock-plugin");
        Directory.CreateDirectory(tempSourceDir);

        try
        {
            var manifest = new PluginManifest
            {
                Id = "mock-plugin",
                Name = "Mock Plugin",
                EntryPoint = "main.py"
            };
            await File.WriteAllTextAsync(Path.Combine(tempSourceDir, "plugin.json"), JsonSerializer.Serialize(manifest));
            await File.WriteAllTextAsync(Path.Combine(tempSourceDir, "main.py"), "print('hi')");

            var storage = new PluginStorageService(tempBaseDir);
            var before = await storage.GetPluginByIdAsync("mock-plugin");
            Assert.NotNull(before);
            Assert.True(before.IsEnabled);

            // Desabilitar
            await storage.TogglePluginStatusAsync("mock-plugin", enabled: false);

            var after = await storage.GetPluginByIdAsync("mock-plugin");
            Assert.NotNull(after);
            Assert.False(after.IsEnabled);
        }
        finally
        {
            if (Directory.Exists(tempBaseDir)) Directory.Delete(tempBaseDir, true);
        }
    }

    [Fact]
    public async Task ExportPluginPackageAsync_CreatesRPluginFromInstalledPlugin()
    {
        var tempBaseDir = Path.Combine(Path.GetTempPath(), "runix_storage_export_" + Guid.NewGuid().ToString("N"));
        var pluginDir = Path.Combine(tempBaseDir, "export-me");
        var exportOutput = Path.Combine(Path.GetTempPath(), "exported.rplugin");
        Directory.CreateDirectory(pluginDir);

        try
        {
            var manifest = new PluginManifest
            {
                Id = "export-me",
                Name = "Exportable Plugin",
                EntryPoint = "main.py"
            };
            await File.WriteAllTextAsync(Path.Combine(pluginDir, "plugin.json"), JsonSerializer.Serialize(manifest));
            await File.WriteAllTextAsync(Path.Combine(pluginDir, "main.py"), "print('export test')");

            var storage = new PluginStorageService(tempBaseDir);
            var exportedPath = await storage.ExportPluginPackageAsync("export-me", exportOutput);

            Assert.Equal(exportOutput, exportedPath);
            Assert.True(File.Exists(exportOutput));
        }
        finally
        {
            if (Directory.Exists(tempBaseDir)) Directory.Delete(tempBaseDir, true);
            if (File.Exists(exportOutput)) File.Delete(exportOutput);
        }
    }

    [Fact]
    public async Task DeletePluginAsync_RemovesPluginDirectoryAndState()
    {
        var tempBaseDir = Path.Combine(Path.GetTempPath(), "runix_storage_del_" + Guid.NewGuid().ToString("N"));
        var pluginDir = Path.Combine(tempBaseDir, "delete-me");
        Directory.CreateDirectory(pluginDir);

        try
        {
            var manifest = new PluginManifest
            {
                Id = "delete-me",
                Name = "Delete Plugin",
                EntryPoint = "main.py"
            };
            await File.WriteAllTextAsync(Path.Combine(pluginDir, "plugin.json"), JsonSerializer.Serialize(manifest));
            await File.WriteAllTextAsync(Path.Combine(pluginDir, "main.py"), "print('delete test')");

            var storage = new PluginStorageService(tempBaseDir);
            var allBefore = await storage.GetInstalledPluginsAsync();
            Assert.Single(allBefore);

            var deleted = await storage.DeletePluginAsync("delete-me");
            Assert.True(deleted);

            var allAfter = await storage.GetInstalledPluginsAsync();
            Assert.Empty(allAfter);
            Assert.False(Directory.Exists(pluginDir));
        }
        finally
        {
            if (Directory.Exists(tempBaseDir)) Directory.Delete(tempBaseDir, true);
        }
    }

    [Fact]
    public async Task CreatePluginAsync_ScaffoldsDirectoryManifestScriptSdkAndRegisters()
    {
        var tempBaseDir = Path.Combine(Path.GetTempPath(), "runix_create_test_" + Guid.NewGuid().ToString("N"));

        try
        {
            var storage = new PluginStorageService(tempBaseDir);
            var manifest = new PluginManifest
            {
                Id = "custom-exporter",
                Name = "Custom Exporter Plugin",
                Version = "1.0.0",
                Author = "Dev",
                Description = "Custom description",
                EntryPoint = "main.py",
                Targets = ["datagrid", "query_editor"]
            };

            var script = "from runix_plugin import Runix\nRunix.log('created plugin running')";
            var created = await storage.CreatePluginAsync(manifest, script);

            Assert.NotNull(created);
            Assert.Equal("custom-exporter", created.Manifest.Id);
            Assert.True(created.IsEnabled);
            Assert.True(Directory.Exists(created.DirectoryPath));
            Assert.True(File.Exists(Path.Combine(created.DirectoryPath, "plugin.json")));
            Assert.True(File.Exists(Path.Combine(created.DirectoryPath, "main.py")));
            Assert.True(File.Exists(Path.Combine(created.DirectoryPath, "runix_plugin.py")));
            Assert.True(File.Exists(Path.Combine(created.DirectoryPath, "README.md")));

            // Verificar se aparece na lista de instalados
            var all = await storage.GetInstalledPluginsAsync();
            Assert.Single(all);
            Assert.Equal("custom-exporter", all[0].Manifest.Id);
            Assert.True(all[0].IsEnabled);
        }
        finally
        {
            if (Directory.Exists(tempBaseDir)) Directory.Delete(tempBaseDir, true);
        }
    }
}
