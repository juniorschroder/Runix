using Runix.Core.Models.Plugins;
using Xunit;

namespace Runix.Core.Tests.Plugins;

public class PluginParameterMappingTests
{
    [Fact]
    public void PluginManifest_SupportsTarget_CorrectlyIdentifiesTargets()
    {
        var manifest = new PluginManifest
        {
            Id = "test-plugin",
            Name = "Test Plugin",
            Targets = ["datagrid", "command_palette"]
        };

        Assert.True(manifest.SupportsTarget(PluginExtensionTarget.DataGrid));
        Assert.True(manifest.SupportsTarget(PluginExtensionTarget.CommandPalette));
        Assert.False(manifest.SupportsTarget(PluginExtensionTarget.QueryEditor));
        Assert.False(manifest.SupportsTarget(PluginExtensionTarget.ToolsMenu));
    }

    [Fact]
    public void PluginParameterDefinition_InfersDefaultValues()
    {
        var param = new PluginParameterDefinition
        {
            Name = "output_format",
            DisplayName = "Formato de Saída",
            Type = PluginParameterType.Select,
            Options = ["parquet", "csv", "json"],
            DefaultValue = "parquet",
            IsRequired = true
        };

        Assert.Equal("output_format", param.Name);
        Assert.Equal("Formato de Saída", param.DisplayName);
        Assert.Equal(PluginParameterType.Select, param.Type);
        Assert.Equal("parquet", param.DefaultValue);
        Assert.True(param.IsRequired);
        Assert.Equal(3, param.Options.Count);
    }
}
