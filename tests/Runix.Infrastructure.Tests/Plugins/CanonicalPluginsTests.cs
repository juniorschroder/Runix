using Runix.Core.Models.Plugins;
using Runix.Infrastructure.Plugins;
using Runix.Infrastructure.Plugins.Canonical;
using Xunit;

namespace Runix.Infrastructure.Tests.Plugins;

public class CanonicalPluginsTests
{
    [Fact]
    public async Task InstallDefaultPluginsIfEmptyAsync_InstallsAllFourCanonicalPlugins()
    {
        var tempBaseDir = Path.Combine(Path.GetTempPath(), "runix_canonical_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempBaseDir);

        try
        {
            var storage = new PluginStorageService(tempBaseDir);
            await CanonicalPluginsProvider.InstallDefaultPluginsIfEmptyAsync(storage);

            var installed = await storage.GetInstalledPluginsAsync();
            Assert.Equal(4, installed.Count);

            var ids = installed.Select(p => p.Manifest.Id).ToList();
            Assert.Contains("parquet-excel-exporter", ids);
            Assert.Contains("slack-teams-webhook", ids);
            Assert.Contains("faker-br-seeder", ids);
            Assert.Contains("analytics-charts", ids);

            foreach (var plugin in installed)
            {
                Assert.True(plugin.IsValid, $"Plugin {plugin.Manifest.Id} should be valid and have entry_point script.");
                Assert.True(plugin.IsEnabled);
            }
        }
        finally
        {
            if (Directory.Exists(tempBaseDir))
            {
                try { Directory.Delete(tempBaseDir, true); } catch { }
            }
        }
    }
}
