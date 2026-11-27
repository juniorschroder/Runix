using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Runix.Core.Models.Plugins;

namespace Runix.Desktop.Views.Dialogs;

public partial class PluginParametersDialog : Window
{
    private readonly PluginManifest _manifest;
    private readonly Dictionary<string, Control> _inputControls = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, object?> ParameterValues { get; private set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool IsConfirmed { get; private set; }

    public PluginParametersDialog() : this(new PluginManifest())
    {
    }

    public PluginParametersDialog(PluginManifest manifest)
    {
        InitializeComponent();
        _manifest = manifest;

        TxtPluginName.Text = manifest.Name;
        if (!string.IsNullOrWhiteSpace(manifest.Description))
        {
            TxtPluginDesc.Text = manifest.Description;
        }

        BuildForm();

        BtnCancel.Click += (_, _) => Close(false);
        BtnExecute.Click += (_, _) => OnExecuteClicked();
    }

    private void BuildForm()
    {
        PnlParametersContainer.Children.Clear();

        if (_manifest.Parameters.Count == 0)
        {
            PnlParametersContainer.Children.Add(new TextBlock
            {
                Text = "Este plugin não requer nenhum parâmetro de entrada.",
                Foreground = Brush.Parse("#94a3b8"),
                FontStyle = FontStyle.Italic
            });
            return;
        }

        foreach (var param in _manifest.Parameters)
        {
            var fieldPanel = new StackPanel { Spacing = 6 };

            var label = new TextBlock
            {
                Text = (param.DisplayName ?? param.Name) + (param.IsRequired ? " *" : ""),
                FontSize = 13,
                FontWeight = FontWeight.Medium,
                Foreground = Brush.Parse("#e2e8f0")
            };
            fieldPanel.Children.Add(label);

            if (!string.IsNullOrWhiteSpace(param.Description))
            {
                var desc = new TextBlock
                {
                    Text = param.Description,
                    FontSize = 11,
                    Foreground = Brush.Parse("#64748b"),
                    TextWrapping = TextWrapping.Wrap
                };
                fieldPanel.Children.Add(desc);
            }

            switch (param.Type)
            {
                case PluginParameterType.Boolean:
                    var chk = new CheckBox
                    {
                        IsChecked = param.DefaultValue is bool b ? b : false,
                        Content = param.DisplayName ?? param.Name,
                        Foreground = Brush.Parse("#cbd5e1")
                    };
                    _inputControls[param.Name] = chk;
                    fieldPanel.Children.Add(chk);
                    break;

                case PluginParameterType.Select:
                    var combo = new ComboBox
                    {
                        ItemsSource = param.Options,
                        SelectedItem = param.DefaultValue?.ToString() ?? param.Options.FirstOrDefault(),
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Background = Brush.Parse("#1e293b"),
                        Foreground = Brush.Parse("#f8fafc")
                    };
                    _inputControls[param.Name] = combo;
                    fieldPanel.Children.Add(combo);
                    break;

                case PluginParameterType.Number:
                    var numBox = new TextBox
                    {
                        Text = param.DefaultValue?.ToString() ?? "0",
                        Background = Brush.Parse("#1e293b"),
                        Foreground = Brush.Parse("#f8fafc"),
                        BorderBrush = Brush.Parse("#334155")
                    };
                    _inputControls[param.Name] = numBox;
                    fieldPanel.Children.Add(numBox);
                    break;

                default: // String ou File
                    var txtBox = new TextBox
                    {
                        Text = param.DefaultValue?.ToString() ?? string.Empty,
                        Background = Brush.Parse("#1e293b"),
                        Foreground = Brush.Parse("#f8fafc"),
                        BorderBrush = Brush.Parse("#334155")
                    };
                    _inputControls[param.Name] = txtBox;
                    fieldPanel.Children.Add(txtBox);
                    break;
            }

            PnlParametersContainer.Children.Add(fieldPanel);
        }
    }

    private void OnExecuteClicked()
    {
        ParameterValues.Clear();

        foreach (var param in _manifest.Parameters)
        {
            if (!_inputControls.TryGetValue(param.Name, out var control)) continue;

            object? val = null;
            if (control is TextBox tb)
            {
                val = tb.Text?.Trim();
                if (param.Type == PluginParameterType.Number && double.TryParse(tb.Text, out var num))
                {
                    val = num;
                }
            }
            else if (control is CheckBox cb)
            {
                val = cb.IsChecked == true;
            }
            else if (control is ComboBox combo)
            {
                val = combo.SelectedItem?.ToString();
            }

            if (param.IsRequired && (val == null || (val is string s && string.IsNullOrWhiteSpace(s))))
            {
                // Parâmetro obrigatório não preenchido
                return;
            }

            ParameterValues[param.Name] = val;
        }

        IsConfirmed = true;
        Close(true);
    }
}
