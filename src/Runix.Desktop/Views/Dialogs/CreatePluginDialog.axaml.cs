using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Runix.Core.Interfaces;
using Runix.Core.Models.Plugins;
using Runix.Infrastructure.Plugins;

namespace Runix.Desktop.Views.Dialogs;

public partial class CreatePluginDialog : Window
{
    private readonly IPluginStorageService _storageService;
    private bool _idManuallyEdited = false;

    public InstalledPlugin? CreatedPlugin { get; private set; }

    public CreatePluginDialog() : this(new PluginStorageService())
    {
    }

    public CreatePluginDialog(IPluginStorageService storageService)
    {
        InitializeComponent();
        _storageService = storageService;

        TxtName.PropertyChanged += (s, e) =>
        {
            if (e.Property.Name == nameof(TextBox.Text) && !_idManuallyEdited)
            {
                TxtId.Text = GenerateSlug(TxtName.Text ?? string.Empty);
            }
            UpdatePreview();
        };

        TxtId.PropertyChanged += (s, e) =>
        {
            if (e.Property.Name == nameof(TextBox.Text))
            {
                if (TxtId.IsFocused) _idManuallyEdited = true;
                ValidateIdAvailability();
                UpdatePreview();
            }
        };

        TxtAuthor.PropertyChanged += (s, e) => { if (e.Property.Name == nameof(TextBox.Text)) UpdatePreview(); };
        TxtVersion.PropertyChanged += (s, e) => { if (e.Property.Name == nameof(TextBox.Text)) UpdatePreview(); };
        TxtDescription.PropertyChanged += (s, e) => { if (e.Property.Name == nameof(TextBox.Text)) UpdatePreview(); };

        CmbTemplate.SelectionChanged += (_, _) => UpdatePreview();
        ChkTargetDataGrid.IsCheckedChanged += (_, _) => UpdatePreview();
        ChkTargetQueryEditor.IsCheckedChanged += (_, _) => UpdatePreview();
        ChkTargetCommandPalette.IsCheckedChanged += (_, _) => UpdatePreview();

        RadPreviewScript.IsCheckedChanged += (_, _) => UpdatePreview();
        RadPreviewManifest.IsCheckedChanged += (_, _) => UpdatePreview();

        BtnCancel.Click += (_, _) => Close(false);
        BtnCreate.Click += async (_, _) => await OnCreateClickedAsync();

        UpdatePreview();
    }

    private static string GenerateSlug(string text)
    {
        var slug = text.ToLowerInvariant().Trim();
        slug = Regex.Replace(slug, @"[^a-z0-9\s-]", "");
        slug = Regex.Replace(slug, @"\s+", "-");
        slug = Regex.Replace(slug, @"-+", "-");
        return slug;
    }

    private void ValidateIdAvailability()
    {
        var id = TxtId.Text?.Trim().ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(id))
        {
            TxtIdStatus.Text = "obrigatório";
            TxtIdStatus.Foreground = SolidColorBrush.Parse("#94a3b8");
            return;
        }

        var targetPath = Path.Combine(_storageService.PluginsDirectory, id);
        if (Directory.Exists(targetPath))
        {
            TxtIdStatus.Text = "⚠ ID já em uso";
            TxtIdStatus.Foreground = SolidColorBrush.Parse("#f87171");
        }
        else
        {
            TxtIdStatus.Text = "✓ ID disponível";
            TxtIdStatus.Foreground = SolidColorBrush.Parse("#34d399");
        }
    }

    private void UpdatePreview()
    {
        if (TxtPreviewCode == null) return;

        var manifest = BuildManifestFromForm();

        if (RadPreviewManifest?.IsChecked == true)
        {
            var options = new JsonSerializerOptions { WriteIndented = true };
            TxtPreviewCode.Text = JsonSerializer.Serialize(manifest, options);
        }
        else
        {
            TxtPreviewCode.Text = GenerateInitialScript(manifest, CmbTemplate?.SelectedIndex ?? 0);
        }
    }

    private PluginManifest BuildManifestFromForm()
    {
        var id = string.IsNullOrWhiteSpace(TxtId?.Text) ? "meu-plugin" : TxtId.Text.Trim().ToLowerInvariant();
        var name = string.IsNullOrWhiteSpace(TxtName?.Text) ? "Meu Plugin" : TxtName.Text.Trim();
        var author = string.IsNullOrWhiteSpace(TxtAuthor?.Text) ? "Desenvolvedor" : TxtAuthor.Text.Trim();
        var version = string.IsNullOrWhiteSpace(TxtVersion?.Text) ? "1.0.0" : TxtVersion.Text.Trim();
        var description = TxtDescription?.Text?.Trim() ?? string.Empty;

        var targets = new List<string>();
        if (ChkTargetDataGrid?.IsChecked == true) targets.Add("datagrid");
        if (ChkTargetQueryEditor?.IsChecked == true) targets.Add("query_editor");
        if (ChkTargetCommandPalette?.IsChecked == true) targets.Add("command_palette");

        return new PluginManifest
        {
            Id = id,
            Name = name,
            Version = version,
            Author = author,
            Description = description,
            EntryPoint = "main.py",
            Targets = targets
        };
    }

    private async Task OnCreateClickedAsync()
    {
        PnlError.IsVisible = false;
        TxtError.Text = string.Empty;

        var name = TxtName.Text?.Trim();
        var id = TxtId.Text?.Trim().ToLowerInvariant();
        var author = TxtAuthor.Text?.Trim();
        var version = TxtVersion.Text?.Trim();
        var description = TxtDescription.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(name))
        {
            ShowError("Por favor, informe o Nome do Plugin.");
            return;
        }

        if (string.IsNullOrWhiteSpace(id))
        {
            ShowError("Por favor, informe um Identificador (ID) para o plugin.");
            return;
        }

        if (!Regex.IsMatch(id, "^[a-z0-9][a-z0-9_-]*$"))
        {
            ShowError("O identificador (ID) deve conter apenas letras minúsculas, números e hifens (ex: meu-plugin).");
            return;
        }

        if (string.IsNullOrWhiteSpace(author))
        {
            ShowError("Por favor, informe o nome do Autor.");
            return;
        }

        if (string.IsNullOrWhiteSpace(version))
        {
            version = "1.0.0";
        }

        var targets = new List<string>();
        if (ChkTargetDataGrid.IsChecked == true) targets.Add("datagrid");
        if (ChkTargetQueryEditor.IsChecked == true) targets.Add("query_editor");
        if (ChkTargetCommandPalette.IsChecked == true) targets.Add("command_palette");

        if (targets.Count == 0)
        {
            ShowError("Selecione pelo menos um local para exibição do plugin (DataGrid, Editor ou Command Palette).");
            return;
        }

        var manifest = new PluginManifest
        {
            Id = id,
            Name = name,
            Version = version,
            Author = author,
            Description = description,
            EntryPoint = "main.py",
            Targets = targets
        };

        var initialScript = GenerateInitialScript(manifest, CmbTemplate.SelectedIndex);

        try
        {
            BtnCreate.IsEnabled = false;
            CreatedPlugin = await _storageService.CreatePluginAsync(manifest, initialScript);

            if (ChkOpenFolder.IsChecked == true && Directory.Exists(CreatedPlugin.DirectoryPath))
            {
                OpenFolderInExplorer(CreatedPlugin.DirectoryPath);
            }

            Close(true);
        }
        catch (Exception ex)
        {
            ShowError($"Erro ao criar plugin: {ex.Message}");
            BtnCreate.IsEnabled = true;
        }
    }

    private void ShowError(string message)
    {
        TxtError.Text = $"⚠ {message}";
        PnlError.IsVisible = true;
    }

    private static string GenerateInitialScript(PluginManifest manifest, int templateIndex)
    {
        string template = templateIndex switch
        {
            1 => """
            # -*- coding: utf-8 -*-
            \"\"\"
            {{NAME}}
            {{DESCRIPTION}}
            \"\"\"
            from runix_plugin import Runix
            import io

            def main():
                Runix.report_progress(20, "Obtendo dados...")
                dataset = Runix.get_dataset()
                rows = dataset.get("rows", [])
                columns = dataset.get("columns", [])

                if not rows or len(columns) < 2:
                    Runix.log("É necessário pelo menos 2 colunas para gerar visualização gráfica.")
                    return

                Runix.report_progress(60, "Gerando gráfico...")
                try:
                    import matplotlib.pyplot as plt
                except ImportError:
                    Runix.log("Dica: instale o matplotlib ('pip install matplotlib') para gerar gráficos.")
                    return

                labels = [str(r[0])[:15] for r in rows[:10]]
                values = []
                for r in rows[:10]:
                    try:
                        values.append(float(r[1]))
                    except (ValueError, TypeError):
                        values.append(0.0)

                plt.style.use('dark_background')
                fig, ax = plt.subplots(figsize=(8, 4.5))
                ax.bar(labels, values, color='#38bdf8', edgecolor='#0284c7')
                ax.set_title(f"{{NAME}}: {columns[1]} por {columns[0]}", color='#f8fafc', fontsize=12)
                plt.xticks(rotation=30, ha='right', color='#94a3b8')
                plt.tight_layout()

                buf = io.BytesIO()
                plt.savefig(buf, format='png', dpi=120)
                buf.seek(0)

                Runix.report_progress(100, "Visualização renderizada!")
                Runix.return_image(buf.getvalue(), format="png")

            if __name__ == "__main__":
                main()
            """,

            2 => """
            # -*- coding: utf-8 -*-
            \"\"\"
            {{NAME}}
            {{DESCRIPTION}}
            \"\"\"
            from runix_plugin import Runix

            def main():
                Runix.report_progress(30, "Lendo dataset para relatório...")
                dataset = Runix.get_dataset()
                rows = dataset.get("rows", [])
                columns = dataset.get("columns", [])

                headers_html = "".join([f"<th style='padding: 8px; border: 1px solid #334155;'>{col}</th>" for col in columns])
                rows_html = "".join([
                    "<tr>" + "".join([f"<td style='padding: 6px; border: 1px solid #334155;'>{cell}</td>" for cell in row]) + "</tr>"
                    for row in rows[:50]
                ])

                html = f'''
                <div style="font-family: -apple-system, sans-serif; color: #f8fafc; padding: 24px;">
                    <h2 style="color: #38bdf8; margin-bottom: 4px;">{{NAME}}</h2>
                    <p style="color: #94a3b8; font-size: 13px;">Total de registros exibidos: <strong>{min(len(rows), 50)} de {len(rows)}</strong></p>
                    <table style="border-collapse: collapse; width: 100%; border: 1px solid #334155; margin-top: 12px;">
                        <thead>
                            <tr style="background-color: #1e293b; color: #38bdf8;">{headers_html}</tr>
                        </thead>
                        <tbody>
                            {rows_html}
                        </tbody>
                    </table>
                </div>
                '''

                Runix.report_progress(100, "Relatório formatado com sucesso!")
                Runix.return_html(html, title="{{NAME}}")

            if __name__ == "__main__":
                main()
            """,

            3 => """
            # -*- coding: utf-8 -*-
            \"\"\"
            {{NAME}}
            {{DESCRIPTION}}
            \"\"\"
            from runix_plugin import Runix
            import json
            import urllib.request

            def main():
                Runix.report_progress(20, "Preparando notificação...")
                params = Runix.get_parameters()
                webhook_url = params.get("webhook_url", "https://httpbin.org/post")

                dataset = Runix.get_dataset()
                rows = dataset.get("rows", [])
                db_name = dataset.get("database_name", "Banco de Dados")

                payload = {
                    "text": f"RUNIX Notificação ({{NAME}}): {len(rows)} linhas consultadas em {db_name}.",
                    "plugin_id": "{{ID}}"
                }

                Runix.report_progress(60, "Disparando webhook...")
                req = urllib.request.Request(
                    webhook_url,
                    data=json.dumps(payload).encode("utf-8"),
                    headers={"Content-Type": "application/json"}
                )

                try:
                    with urllib.request.urlopen(req, timeout=10) as response:
                        Runix.log(f"Status do webhook: {response.status}")
                        Runix.report_progress(100, "Notificação enviada com sucesso!")
                except Exception as ex:
                    Runix.log(f"Erro ao disparar webhook: {ex}")

            if __name__ == "__main__":
                main()
            """,

            4 => """
            # -*- coding: utf-8 -*-
            \"\"\"
            {{NAME}}
            {{DESCRIPTION}}
            \"\"\"
            from runix_plugin import Runix

            def main():
                Runix.report_progress(10, "Iniciando script...")
                dataset = Runix.get_dataset()

                Runix.log(f"Executando {{NAME}}...")
                Runix.log(f"Banco ativo: {dataset.get('database_name')}")
                Runix.log(f"Total de registros: {len(dataset.get('rows', []))}")

                Runix.report_progress(100, "Concluído com sucesso!")

            if __name__ == "__main__":
                main()
            """,

            _ => """
            # -*- coding: utf-8 -*-
            \"\"\"
            {{NAME}}
            {{DESCRIPTION}}
            \"\"\"
            from runix_plugin import Runix
            import os

            def main():
                Runix.report_progress(10, "Iniciando exportação customizada...")
                dataset = Runix.get_dataset()
                rows = dataset.get("rows", [])
                columns = dataset.get("columns", [])

                output_file = "dados_exportados.tsv"
                Runix.report_progress(50, f"Gravando {len(rows)} registros...")

                with open(output_file, "w", encoding="utf-8") as f:
                    f.write("\t".join(columns) + "\n")
                    for row in rows:
                        f.write("\t".join(str(cell) for cell in row) + "\n")

                Runix.report_progress(100, "Arquivo gerado com sucesso!")
                Runix.return_file(os.path.abspath(output_file), label="Exportação Customizada TSV")

            if __name__ == "__main__":
                main()
            """
        };

        return template
            .Replace("{{NAME}}", manifest.Name)
            .Replace("{{DESCRIPTION}}", manifest.Description ?? string.Empty)
            .Replace("{{ID}}", manifest.Id);
    }

    public static void OpenFolderInExplorer(string folderPath)
    {
        if (!Directory.Exists(folderPath)) return;

        try
        {
            if (OperatingSystem.IsMacOS())
            {
                Process.Start("open", folderPath);
            }
            else if (OperatingSystem.IsWindows())
            {
                Process.Start(new ProcessStartInfo("explorer.exe", folderPath) { UseShellExecute = true });
            }
            else if (OperatingSystem.IsLinux())
            {
                Process.Start("xdg-open", folderPath);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Erro ao abrir pasta: {ex.Message}");
        }
    }
}
