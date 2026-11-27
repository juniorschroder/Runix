using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Runix.Core.Interfaces;
using Runix.Core.Models.Plugins;
using Runix.Infrastructure.Plugins;
using Runix.Infrastructure.Plugins.Canonical;

namespace Runix.Desktop.Views.Dialogs;

public partial class PluginManagerDialog : Window
{
    private readonly IPluginStorageService _storageService;
    private List<InstalledPlugin> _allPlugins = [];

    public PluginManagerDialog() : this(new PluginStorageService())
    {
    }

    public PluginManagerDialog(IPluginStorageService storageService)
    {
        InitializeComponent();
        _storageService = storageService;

        BtnClose.Click += (_, _) => Close();
        BtnCreatePlugin.Click += async (_, _) => await OnCreatePluginClickedAsync();
        BtnInstallDefault.Click += async (_, _) => await OnInstallDefaultsClickedAsync();
        BtnImportPackage.Click += async (_, _) => await OnImportPackageClickedAsync();
        TxtSearch.TextChanged += (_, _) => FilterPlugins();

        AddHandler(Button.ClickEvent, OnItemButtonClicked);
        AddHandler(ToggleSwitch.IsCheckedChangedEvent, OnToggleSwitchChanged);

        _ = LoadPluginsAsync();
    }

    public async Task LoadPluginsAsync()
    {
        _allPlugins = (await _storageService.GetInstalledPluginsAsync()).ToList();
        FilterPlugins();
    }

    private void FilterPlugins()
    {
        var q = TxtSearch.Text?.Trim().ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrEmpty(q))
        {
            ListPlugins.ItemsSource = _allPlugins;
        }
        else
        {
            ListPlugins.ItemsSource = _allPlugins.Where(p =>
                p.Manifest.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (p.Manifest.Description?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                p.Manifest.Id.Contains(q, StringComparison.OrdinalIgnoreCase)
            ).ToList();
        }
    }

    private async Task OnInstallDefaultsClickedAsync()
    {
        await CanonicalPluginsProvider.InstallDefaultPluginsIfEmptyAsync(_storageService);
        await LoadPluginsAsync();
    }

    private async Task OnImportPackageClickedAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Selecionar Pacote de Plugin (.rplugin)",
            AllowMultiple = false,
            FileTypeFilter = [
                new FilePickerFileType("Pacote de Plugin RUNIX (*.rplugin)")
                {
                    Patterns = ["*.rplugin"]
                }
            ]
        });

        if (files.Count > 0)
        {
            var localPath = files[0].Path.LocalPath;
            try
            {
                await _storageService.ImportPluginPackageAsync(localPath, overwrite: true);
                await LoadPluginsAsync();
            }
            catch (Exception ex)
            {
                // Tratamento de erro
                Console.WriteLine($"Erro ao importar plugin: {ex.Message}");
            }
        }
    }

    private async void OnToggleSwitchChanged(object? sender, RoutedEventArgs e)
    {
        if (e.Source is ToggleSwitch ts && ts.Tag is string pluginId)
        {
            await _storageService.TogglePluginStatusAsync(pluginId, ts.IsChecked == true);
        }
    }

    private async void OnItemButtonClicked(object? sender, RoutedEventArgs e)
    {
        if (e.Source is Button btn && btn.Tag is string pluginId)
        {
            var content = btn.Content?.ToString() ?? string.Empty;

            if (content.Contains("Exportar"))
            {
                var saveFile = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = "Exportar Pacote .rplugin",
                    DefaultExtension = "rplugin",
                    SuggestedFileName = $"{pluginId}.rplugin"
                });

                if (saveFile != null)
                {
                    await _storageService.ExportPluginPackageAsync(pluginId, saveFile.Path.LocalPath);
                }
            }
            else if (content.Contains("Excluir"))
            {
                await _storageService.DeletePluginAsync(pluginId);
                await LoadPluginsAsync();
            }
            else if (content.Contains("Pasta"))
            {
                var plugin = _allPlugins.FirstOrDefault(p => string.Equals(p.Manifest.Id, pluginId, StringComparison.OrdinalIgnoreCase));
                if (plugin != null && System.IO.Directory.Exists(plugin.DirectoryPath))
                {
                    CreatePluginDialog.OpenFolderInExplorer(plugin.DirectoryPath);
                }
            }
        }
    }

    private async Task OnCreatePluginClickedAsync()
    {
        var createDlg = new CreatePluginDialog(_storageService);
        var result = await createDlg.ShowDialog<bool>(this);
        if (result)
        {
            await LoadPluginsAsync();
        }
    }
}
