namespace Runix.Core.Models.Plugins;

[Flags]
public enum PluginExtensionTarget
{
    None = 0,
    DataGrid = 1 << 0,
    QueryEditor = 1 << 1,
    CommandPalette = 1 << 2,
    ToolsMenu = 1 << 3,
    All = DataGrid | QueryEditor | CommandPalette | ToolsMenu
}
