using System;
using System.Collections.Generic;
using System.IO;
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
    private enum PluginFilterMode { All, Active, Inactive }

    private readonly IPluginStorageService _storageService;
    private List<InstalledPlugin> _allPlugins = [];
    private PluginFilterMode _currentFilter = PluginFilterMode.All;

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

        BtnFilterAll.Click += (_, _) => SetFilterMode(PluginFilterMode.All);
        BtnFilterActive.Click += (_, _) => SetFilterMode(PluginFilterMode.Active);
        BtnFilterInactive.Click += (_, _) => SetFilterMode(PluginFilterMode.Inactive);

        BtnOpenPluginsFolder.Click += (_, _) =>
        {
            if (Directory.Exists(_storageService.PluginsDirectory))
            {
                CreatePluginDialog.OpenFolderInExplorer(_storageService.PluginsDirectory);
            }
        };

        TxtSearch.TextChanged += (_, _) =>
        {
            BtnClearSearch.IsVisible = !string.IsNullOrWhiteSpace(TxtSearch.Text);
            FilterPlugins();
        };

        BtnClearSearch.Click += (_, _) =>
        {
            TxtSearch.Text = string.Empty;
            FilterPlugins();
        };

        BtnEmptyAction.Click += async (_, _) =>
        {
            if (_allPlugins.Count == 0)
            {
                await OnInstallDefaultsClickedAsync();
            }
            else
            {
                TxtSearch.Text = string.Empty;
                SetFilterMode(PluginFilterMode.All);
            }
        };

        AddHandler(Button.ClickEvent, OnItemButtonClicked);
        AddHandler(ToggleSwitch.IsCheckedChangedEvent, OnToggleSwitchChanged);

        _ = LoadPluginsAsync();
    }

    public async Task LoadPluginsAsync()
    {
        _allPlugins = (await _storageService.GetInstalledPluginsAsync()).ToList();
        UpdateBadgesAndCounters();
        FilterPlugins();
    }

    private void SetFilterMode(PluginFilterMode mode)
    {
        _currentFilter = mode;

        BtnFilterAll.Classes.Set("btn-secondary", mode == PluginFilterMode.All);
        BtnFilterAll.Classes.Set("btn-outline", mode != PluginFilterMode.All);

        BtnFilterActive.Classes.Set("btn-secondary", mode == PluginFilterMode.Active);
        BtnFilterActive.Classes.Set("btn-outline", mode != PluginFilterMode.Active);

        BtnFilterInactive.Classes.Set("btn-secondary", mode == PluginFilterMode.Inactive);
        BtnFilterInactive.Classes.Set("btn-outline", mode != PluginFilterMode.Inactive);

        FilterPlugins();
    }

    private void UpdateBadgesAndCounters()
    {
        int total = _allPlugins.Count;
        int active = _allPlugins.Count(p => p.IsEnabled);
        int inactive = total - active;

        TxtTotalBadge.Text = $"{total} {(total == 1 ? "instalado" : "instalados")}";
        BtnFilterAll.Content = $"Todos ({total})";
        BtnFilterActive.Content = $"🟢 Ativos ({active})";
        BtnFilterInactive.Content = $"⚪ Inativos ({inactive})";

        TxtStatusFooter.Text = $"Repositório: {_storageService.PluginsDirectory} • {active} ativos de {total}";
    }

    private void FilterPlugins()
    {
        var q = TxtSearch.Text?.Trim().ToLowerInvariant() ?? string.Empty;

        var filtered = _allPlugins.AsEnumerable();

        if (_currentFilter == PluginFilterMode.Active)
        {
            filtered = filtered.Where(p => p.IsEnabled);
        }
        else if (_currentFilter == PluginFilterMode.Inactive)
        {
            filtered = filtered.Where(p => !p.IsEnabled);
        }

        if (!string.IsNullOrEmpty(q))
        {
            filtered = filtered.Where(p =>
                p.Manifest.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (p.Manifest.Description?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                p.Manifest.Id.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (p.Manifest.Author?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
            );
        }

        var list = filtered.ToList();
        ListPlugins.ItemsSource = list;

        bool hasItems = list.Count > 0;
        PnlEmptyState.IsVisible = !hasItems;

        if (!hasItems)
        {
            if (_allPlugins.Count == 0)
            {
                TxtEmptyTitle.Text = "Nenhum plugin instalado";
                TxtEmptyDesc.Text = "Crie seu próprio plugin ou restaure os plugins canônicos do RUNIX.";
                BtnEmptyAction.Content = "📦 Restaurar Plugins Padrão";
            }
            else
            {
                TxtEmptyTitle.Text = "Nenhum plugin corresponde ao filtro";
                TxtEmptyDesc.Text = "Tente alterar os termos da busca ou mudar o filtro de status.";
                BtnEmptyAction.Content = "Limpar Filtro de Busca";
            }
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
                Console.WriteLine($"Erro ao importar plugin: {ex.Message}");
            }
        }
    }

    private async void OnToggleSwitchChanged(object? sender, RoutedEventArgs e)
    {
        if (e.Source is ToggleSwitch ts && ts.Tag is string pluginId)
        {
            await _storageService.TogglePluginStatusAsync(pluginId, ts.IsChecked == true);
            var match = _allPlugins.FirstOrDefault(p => p.Manifest.Id == pluginId);
            if (match != null) match.IsEnabled = ts.IsChecked == true;
            UpdateBadgesAndCounters();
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
                if (plugin != null && Directory.Exists(plugin.DirectoryPath))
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
