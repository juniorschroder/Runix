using System;
using System.Text;
using Runix.Core.Models.Plugins;
using Xunit;

namespace Runix.Core.Tests.Plugins;

public class PluginOutputDecodingTests
{
    [Fact]
    public void PluginOutputItem_ImageBase64_DecodesSuccessfully()
    {
        // 1x1 transparent PNG in base64
        var base64Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

        var output = new PluginOutputItem
        {
            Kind = PluginOutputKind.ImageBase64,
            Title = "Gráfico Analítico",
            MimeType = "image/png",
            Data = base64Png
        };

        Assert.Equal(PluginOutputKind.ImageBase64, output.Kind);
        Assert.Equal("image/png", output.MimeType);

        var bytes = Convert.FromBase64String(output.Data);
        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 0);
    }

    [Fact]
    public void PluginOutputItem_Html_StoresValidMarkup()
    {
        var html = "<div class='card'><h3>Relatório de Vendas</h3><p>Total: R$ 50.000</p></div>";

        var output = new PluginOutputItem
        {
            Kind = PluginOutputKind.Html,
            Title = "Relatório Financeiro",
            MimeType = "text/html",
            Data = html
        };

        Assert.Equal(PluginOutputKind.Html, output.Kind);
        Assert.Equal("Relatório Financeiro", output.Title);
        Assert.Contains("<h3>Relatório de Vendas</h3>", output.Data);
    }
}
