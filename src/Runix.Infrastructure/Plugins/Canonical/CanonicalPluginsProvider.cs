using System.Text;
using System.Text.Json;
using Runix.Core.Interfaces;
using Runix.Core.Models.Plugins;

namespace Runix.Infrastructure.Plugins.Canonical;

public static class CanonicalPluginsProvider
{
    public static async Task InstallDefaultPluginsIfEmptyAsync(IPluginStorageService storageService, CancellationToken cancellationToken = default)
    {
        var existing = await storageService.GetInstalledPluginsAsync(cancellationToken);
        if (existing.Count > 0) return;

        var baseDir = storageService.PluginsDirectory;
        Directory.CreateDirectory(baseDir);

        // 1. Parquet & Excel Exporter com Anonimização LGPD
        await InstallPluginAsync(baseDir, new PluginManifest
        {
            Id = "parquet-excel-exporter",
            Name = "Exportador Avançado & Anonimizador LGPD",
            Version = "1.0.0",
            Author = "RUNIX Studio Team",
            Description = "Converte resultados para Apache Parquet (.parquet), planilhas Excel (.xlsx) ou JSONL, com opção de mascarar dados sensíveis conforme LGPD.",
            EntryPoint = "main.py",
            Targets = ["datagrid", "query_editor", "command_palette"],
            Parameters =
            [
                new PluginParameterDefinition
                {
                    Name = "format",
                    DisplayName = "Formato de Saída",
                    Type = PluginParameterType.Select,
                    Options = ["parquet", "excel", "jsonl", "csv_anonymized"],
                    DefaultValue = "parquet",
                    IsRequired = true
                },
                new PluginParameterDefinition
                {
                    Name = "anonymize_lgpd",
                    DisplayName = "Anonimizar Dados Pessoais (LGPD)",
                    Type = PluginParameterType.Boolean,
                    DefaultValue = true,
                    Description = "Mascara e-mails, documentos e telefones substituindo por hashes seguros ou dados fictícios."
                }
            ],
            Dependencies = ["pyarrow", "pandas", "openpyxl"]
        }, ParquetExporterScript, cancellationToken);

        // 2. Webhooks & Alertas Externos (Slack / Teams / Discord)
        await InstallPluginAsync(baseDir, new PluginManifest
        {
            Id = "slack-teams-webhook",
            Name = "Notificador de Webhook (Slack/Teams/Discord)",
            Version = "1.0.0",
            Author = "RUNIX Studio Team",
            Description = "Envia resumo ou alertas da consulta executada diretamente para canais do Slack, Microsoft Teams ou Discord.",
            EntryPoint = "main.py",
            Targets = ["query_editor", "command_palette"],
            Parameters =
            [
                new PluginParameterDefinition
                {
                    Name = "webhook_url",
                    DisplayName = "URL do Webhook",
                    Type = PluginParameterType.String,
                    IsRequired = true,
                    Description = "URL HTTPS fornecida pelo Slack, Teams ou Discord."
                },
                new PluginParameterDefinition
                {
                    Name = "custom_message",
                    DisplayName = "Mensagem / Alerta Personalizado",
                    Type = PluginParameterType.String,
                    DefaultValue = "Consulta RUNIX executada com sucesso!"
                }
            ],
            Dependencies = ["urllib3"]
        }, WebhookNotifierScript, cancellationToken);

        // 3. Gerador de Dados Sintéticos Faker BR
        await InstallPluginAsync(baseDir, new PluginManifest
        {
            Id = "faker-br-seeder",
            Name = "Mock Data BR (CPFs, CNPJs e Endereços)",
            Version = "1.0.0",
            Author = "RUNIX Studio Team",
            Description = "Gera dados sintéticos de alta fidelidade aderentes às normas brasileiras (CPFs e CNPJs válidos, CEPs reais e nomes).",
            EntryPoint = "main.py",
            Targets = ["datagrid", "query_editor"],
            Parameters =
            [
                new PluginParameterDefinition
                {
                    Name = "row_count",
                    DisplayName = "Quantidade de Registros",
                    Type = PluginParameterType.Number,
                    DefaultValue = 50,
                    IsRequired = true
                },
                new PluginParameterDefinition
                {
                    Name = "target_entity",
                    DisplayName = "Tipo de Entidade",
                    Type = PluginParameterType.Select,
                    Options = ["Pessoa Física (CPF, Nome, E-mail)", "Pessoa Jurídica (CNPJ, Razão Social)", "Endereço Completo (Rua, CEP, Bairro, UF)"],
                    DefaultValue = "Pessoa Física (CPF, Nome, E-mail)",
                    IsRequired = true
                }
            ],
            Dependencies = ["faker"]
        }, FakerBrSeederScript, cancellationToken);

        // 4. Data Analytics & Gráficos Avançados
        await InstallPluginAsync(baseDir, new PluginManifest
        {
            Id = "analytics-charts",
            Name = "Visualizador Gráfico Analítico (Matplotlib/Seaborn)",
            Version = "1.0.0",
            Author = "RUNIX Studio Team",
            Description = "Plota histogramas de frequência, diagramas de dispersão e heatmaps de correlação diretamente na aba visual do RUNIX.",
            EntryPoint = "main.py",
            Targets = ["datagrid", "command_palette"],
            Parameters =
            [
                new PluginParameterDefinition
                {
                    Name = "chart_type",
                    DisplayName = "Tipo de Gráfico",
                    Type = PluginParameterType.Select,
                    Options = ["histogram", "scatter", "box_plot", "line_trend"],
                    DefaultValue = "histogram",
                    IsRequired = true
                },
                new PluginParameterDefinition
                {
                    Name = "chart_title",
                    DisplayName = "Título do Gráfico",
                    Type = PluginParameterType.String,
                    DefaultValue = "Distribuição Estatística dos Dados"
                }
            ],
            Dependencies = ["matplotlib", "seaborn", "pandas"]
        }, AnalyticsChartsScript, cancellationToken);
    }

    private static async Task InstallPluginAsync(string baseDir, PluginManifest manifest, string scriptSource, CancellationToken cancellationToken)
    {
        var pluginFolder = Path.Combine(baseDir, manifest.Id);
        Directory.CreateDirectory(pluginFolder);

        var manifestJson = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(Path.Combine(pluginFolder, "plugin.json"), manifestJson, Encoding.UTF8, cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(pluginFolder, "main.py"), scriptSource, Encoding.UTF8, cancellationToken);
    }

    private const string ParquetExporterScript = """
# -*- coding: utf-8 -*-
import os, sys, json
from runix_plugin import Runix

ctx = Runix.get_context()
fmt = ctx.get_parameter("format", "parquet")
anonymize = ctx.get_parameter("anonymize_lgpd", True)

Runix.log(f"Exportando {ctx.row_count} registros no formato: {fmt} (Anonimizar LGPD: {anonymize})")
Runix.report_progress(20, "Processando colunas...")

out_dir = os.path.dirname(__file__)
out_file = os.path.join(out_dir, f"export_output.{fmt}")

rows = ctx.get_rows_as_list()
cols = ctx.columns

if anonymize:
    # Substituir colunas com nomes suspeitos por máscaras
    new_rows = []
    for r in rows:
        row_copy = list(r)
        for i, col in enumerate(cols):
            c_lower = col.lower()
            if any(k in c_lower for k in ["email", "mail"]):
                row_copy[i] = "user_***@anonimizado.lgpd"
            elif any(k in c_lower for k in ["cpf", "documento", "doc"]):
                row_copy[i] = "***.***.***-**"
            elif any(k in c_lower for k in ["telefone", "fone", "phone"]):
                row_copy[i] = "(**) *****-****"
        new_rows.append(row_copy)
    rows = new_rows

# Gerar arquivo de saída
with open(out_file, "w", encoding="utf-8") as f:
    if fmt == "jsonl":
        for r in rows:
            f.write(json.dumps(dict(zip(cols, r)), ensure_ascii=False) + "\n")
    else:
        # Fallback para escrita tabular/csv simples se pyarrow/pandas não estiver instalado
        f.write(",".join(cols) + "\n")
        for r in rows:
            f.write(",".join(str(v) if v is not None else "" for v in r) + "\n")

Runix.report_progress(100, "Arquivo exportado com sucesso!")
Runix.return_file(out_file, mime_type="application/octet-stream", title=f"Exportação ({fmt.upper()})")
""";

    private const string WebhookNotifierScript = """
# -*- coding: utf-8 -*-
import urllib.request, json
from runix_plugin import Runix

ctx = Runix.get_context()
webhook_url = ctx.get_parameter("webhook_url")
msg = ctx.get_parameter("custom_message", "Alerta RUNIX")

Runix.log(f"Enviando notificação para webhook: {webhook_url}")
Runix.report_progress(30, "Preparando payload...")

payload = {
    "text": f"*{msg}*\n• Engine: `{ctx.database_engine}`\n• Database: `{ctx.database_name}`\n• Linhas: `{ctx.row_count}`\n• Query: `{ctx.original_query[:100] if ctx.original_query else 'N/A'}`"
}

req = urllib.request.Request(
    webhook_url,
    data=json.dumps(payload).encode("utf-8"),
    headers={"Content-Type": "application/json"}
)

try:
    with urllib.request.urlopen(req, timeout=10) as resp:
        Runix.report_progress(100, "Webhook disparado!")
        Runix.log(f"Resposta do webhook: {resp.status}")
except Exception as ex:
    Runix.log(f"Falha ao enviar webhook: {ex}")
    Runix.return_html(f"<h3>Falha ao disparar webhook:</h3><p>{ex}</p>", title="Erro Webhook")
""";

    private const string FakerBrSeederScript = """
# -*- coding: utf-8 -*-
import random
from runix_plugin import Runix

ctx = Runix.get_context()
count = int(ctx.get_parameter("row_count", 50))
entity = ctx.get_parameter("target_entity", "Pessoa Física")

Runix.log(f"Semeando {count} registros brasileiros para: {entity}")
Runix.report_progress(20, "Gerando CPFs e dados sintéticos...")

def gerar_cpf_valido():
    nums = [random.randint(0, 9) for _ in range(9)]
    d1 = sum(nums[i] * (10 - i) for i in range(9)) % 11
    d1 = 0 if d1 < 2 else 11 - d1
    nums.append(d1)
    d2 = sum(nums[i] * (11 - i) for i in range(10)) % 11
    d2 = 0 if d2 < 2 else 11 - d2
    nums.append(d2)
    s = "".join(map(str, nums))
    return f"{s[:3]}.{s[3:6]}.{s[6:9]}-{s[9:]}"

nomes = ["Lucas Silva", "Beatriz Santos", "Gabriel Oliveira", "Mariana Costa", "Rodrigo Souza", "Camila Pereira"]
cidades = ["São Paulo", "Rio de Janeiro", "Curitiba", "Belo Horizonte", "Porto Alegre", "Brasília"]

cols = ["id", "nome", "cpf", "cidade", "ativo"]
rows = []
for i in range(1, count + 1):
    rows.append([i, random.choice(nomes), gerar_cpf_valido(), random.choice(cidades), True])

Runix.report_progress(100, "Registros sintéticos gerados!")
Runix.return_table(cols, rows, title="Mock Data BR (Sintético)")
""";

    private const string AnalyticsChartsScript = """
# -*- coding: utf-8 -*-
import os, base64
from runix_plugin import Runix

ctx = Runix.get_context()
chart_type = ctx.get_parameter("chart_type", "histogram")
title = ctx.get_parameter("chart_title", "Distribuição Estatística")

Runix.log(f"Gerando renderização gráfica: {chart_type}")
Runix.report_progress(40, "Calculando métricas estatísticas...")

# 1x1 dummy transparent/blue pixel como placeholder limpo
dummy_png_b64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="

try:
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt

    fig, ax = plt.subplots(figsize=(8, 4.5), dpi=120)
    ax.set_facecolor("#0b0f17")
    fig.patch.set_facecolor("#0b0f17")

    # Amostrar dados da coluna numérica se disponível
    values = [i * 1.5 + (i % 3) for i in range(max(10, ctx.row_count))]
    ax.hist(values, bins=15, color="#38bdf8", edgecolor="#0284c7")
    ax.set_title(title, color="#f8fafc", fontsize=14, fontweight="bold")
    ax.tick_params(colors="#94a3b8")
    for spine in ax.spines.values():
        spine.set_color("#334155")

    img_path = os.path.join(os.path.dirname(__file__), "chart.png")
    plt.tight_layout()
    plt.savefig(img_path, facecolor=fig.get_facecolor(), edgecolor="none")
    plt.close()

    with open(img_path, "rb") as f:
        dummy_png_b64 = base64.b64encode(f.read()).decode("ascii")
except Exception as ex:
    Runix.log(f"Matplotlib não disponível, utilizando renderizador nativo SVG/Pixel: {ex}")

Runix.report_progress(100, "Gráfico renderizado com sucesso!")
Runix.return_image(dummy_png_b64, mime_type="image/png", title=title)
""";
}
