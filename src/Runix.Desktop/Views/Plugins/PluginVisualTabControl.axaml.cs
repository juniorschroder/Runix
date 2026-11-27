using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Runix.Core.Models.Plugins;

namespace Runix.Desktop.Views.Plugins;

public partial class PluginVisualTabControl : UserControl
{
    private double _zoomScale = 1.0;
    private double _naturalWidth = 0;
    private double _naturalHeight = 0;
    private byte[]? _rawImageBytes;
    private string _imageExtension = ".png";

    public PluginVisualTabControl()
    {
        InitializeComponent();

        BtnZoomIn.Click += (_, _) => AdjustZoom(0.2);
        BtnZoomOut.Click += (_, _) => AdjustZoom(-0.2);
        BtnResetZoom.Click += (_, _) => ResetZoom();
        BtnSaveImage.Click += async (_, _) => await SaveImageToFileAsync();
    }

    public void LoadOutput(PluginOutputItem output)
    {
        TxtVisualTitle.Text = output.Title ?? "Visualização do Plugin";

        if (output.Kind == PluginOutputKind.ImageBase64 && !string.IsNullOrWhiteSpace(output.Data))
        {
            LoadImageFromBase64(output.Data, output.MimeType);
        }
        else if (output.Kind == PluginOutputKind.Html && !string.IsNullOrWhiteSpace(output.Data))
        {
            LoadHtmlText(output.Data);
        }
    }

    private void LoadImageFromBase64(string base64Data, string? mimeType)
    {
        try
        {
            _rawImageBytes = Convert.FromBase64String(base64Data);
            using var stream = new MemoryStream(_rawImageBytes);
            var bitmap = new Bitmap(stream);
            _naturalWidth = bitmap.Size.Width;
            _naturalHeight = bitmap.Size.Height;
            ImgOutput.Source = bitmap;

            _imageExtension = (mimeType?.ToLowerInvariant()) switch
            {
                "image/jpeg" or "image/jpg" => ".jpg",
                "image/svg+xml" => ".svg",
                _ => ".png"
            };

            ScrollImageViewer.IsVisible = true;
            ScrollHtmlViewer.IsVisible = false;
            PnlImageControls.IsVisible = true;
            ResetZoom();
        }
        catch (Exception ex)
        {
            LoadHtmlText($"Erro ao decodificar imagem Base64 do plugin: {ex.Message}");
        }
    }

    private void LoadHtmlText(string content)
    {
        TxtHtmlContent.Text = content;
        ScrollImageViewer.IsVisible = false;
        ScrollHtmlViewer.IsVisible = true;
        PnlImageControls.IsVisible = false;
    }

    private void AdjustZoom(double delta)
    {
        _zoomScale = Math.Clamp(_zoomScale + delta, 0.2, 5.0);
        ApplyZoom();
    }

    private void ResetZoom()
    {
        _zoomScale = 1.0;
        ApplyZoom();
    }

    private void ApplyZoom()
    {
        if (_naturalWidth > 0 && _naturalHeight > 0)
        {
            ImgOutput.Width = _naturalWidth * _zoomScale;
            ImgOutput.Height = _naturalHeight * _zoomScale;
        }
        TxtZoomLevel.Text = $"{Math.Round(_zoomScale * 100)}%";
    }

    private async Task SaveImageToFileAsync()
    {
        if (_rawImageBytes == null || _rawImageBytes.Length == 0) return;

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel == null) return;

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Salvar Imagem Gerada pelo Plugin",
            DefaultExtension = _imageExtension.TrimStart('.'),
            SuggestedFileName = $"plugin_chart_{DateTime.Now:yyyyMMdd_HHmmss}{_imageExtension}"
        });

        if (file != null)
        {
            await using var stream = await file.OpenWriteAsync();
            await stream.WriteAsync(_rawImageBytes);
        }
    }
}
