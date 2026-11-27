using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Runix.Desktop.Views.Plugins;

public partial class PluginConsoleTabControl : UserControl
{
    private readonly StringBuilder _logBuilder = new();
    private bool _autoScroll = true;
    private CancellationTokenSource? _currentCts;

    public PluginConsoleTabControl()
    {
        InitializeComponent();

        BtnClear.Click += (_, _) => ClearLogs();
        BtnCopyAll.Click += async (_, _) => await CopyAllLogsAsync();
        BtnAutoScroll.Click += (_, _) => ToggleAutoScroll();
        BtnStop.Click += (_, _) => StopExecution();
    }

    public void SetPluginName(string name)
    {
        TxtPluginTitle.Text = name;
    }

    public void BindCancellation(CancellationTokenSource cts)
    {
        _currentCts = cts;
        BadgeRunning.IsVisible = true;
        BtnStop.IsVisible = true;
    }

    public void MarkExecutionFinished(bool success, string? message = null)
    {
        BadgeRunning.IsVisible = false;
        BtnStop.IsVisible = false;

        var status = success ? "✔ [CONCLUÍDO COM SUCESSO]" : "❌ [FALHA NA EXECUÇÃO]";
        if (!string.IsNullOrWhiteSpace(message))
        {
            status += $" - {message}";
        }

        AppendLine($"\n{status}\n");
    }

    public void AppendStdout(string line)
    {
        AppendLine(line);
    }

    public void AppendStderr(string line)
    {
        AppendLine($"[STDERR] {line}");
    }

    public void AppendSystemMessage(string msg)
    {
        AppendLine($"[RUNIX] {msg}");
    }

    private void AppendLine(string text)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _logBuilder.AppendLine(text);
            TxtLogOutput.Text = _logBuilder.ToString();

            if (_autoScroll)
            {
                ScrollLogs.ScrollToEnd();
            }
        });
    }

    private void ClearLogs()
    {
        _logBuilder.Clear();
        TxtLogOutput.Text = string.Empty;
    }

    private async Task CopyAllLogsAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top?.Clipboard != null)
        {
            await top.Clipboard.SetTextAsync(_logBuilder.ToString());
        }
    }

    private void ToggleAutoScroll()
    {
        _autoScroll = !_autoScroll;
        BtnAutoScroll.Content = _autoScroll ? "⬇ Auto-Scroll: Ativo" : "⏸ Auto-Scroll: Pausado";
    }

    private void StopExecution()
    {
        if (_currentCts != null && !_currentCts.IsCancellationRequested)
        {
            _currentCts.Cancel();
            AppendSystemMessage("Interrupção solicitada pelo usuário.");
            BtnStop.IsEnabled = false;
        }
    }
}
