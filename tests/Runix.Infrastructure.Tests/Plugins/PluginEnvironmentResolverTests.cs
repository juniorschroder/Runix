using Runix.Core.Models.Plugins;
using Runix.Infrastructure.Plugins;
using Xunit;

namespace Runix.Infrastructure.Tests.Plugins;

public class PluginEnvironmentResolverTests
{
    [Fact]
    public async Task ResolveEnvironmentAsync_WithInvalidCustomPath_ReturnsUnavailable()
    {
        var resolver = new PluginEnvironmentResolver();
        var result = await resolver.ResolveEnvironmentAsync("/path/to/nonexistent/python_xyz_bin");

        Assert.False(result.IsAvailable);
        Assert.NotNull(result.ErrorMessage);
        Assert.Contains("não é válido", result.ErrorMessage);
    }

    [Fact]
    public async Task ResolveEnvironmentAsync_Default_FindsSystemPythonIfExists()
    {
        var resolver = new PluginEnvironmentResolver();
        var result = await resolver.ResolveEnvironmentAsync();

        // No ambiente macOS local, python3 está presente
        if (result.IsAvailable)
        {
            Assert.NotNull(result.ExecutablePath);
            Assert.Contains("Python", result.Version ?? string.Empty);
        }
    }

    [Fact]
    public async Task DiscoverAllEnvironmentsAsync_ReturnsListWithoutDuplicates()
    {
        var resolver = new PluginEnvironmentResolver();
        var all = await resolver.DiscoverAllEnvironmentsAsync();

        Assert.NotNull(all);
        var paths = all.Select(x => x.ExecutablePath).ToList();
        Assert.Equal(paths.Distinct(StringComparer.OrdinalIgnoreCase).Count(), paths.Count);
    }
}
