using System.Text;

namespace Runix.Infrastructure.Plugins;

public static class PluginSdkProvider
{
    private static readonly Lazy<string> CachedSdkSource = new(() =>
    {
        // Ler do arquivo ou usar fallback embutido
        var possiblePath = Path.Combine(AppContext.BaseDirectory, "Plugins", "Embedded", "runix_plugin.py");
        if (File.Exists(possiblePath))
        {
            return File.ReadAllText(possiblePath, Encoding.UTF8);
        }

        // Caminho relativo ao projeto durante desenvolvimento
        var devPath = Path.Combine(Environment.CurrentDirectory, "src", "Runix.Infrastructure", "Plugins", "Embedded", "runix_plugin.py");
        if (File.Exists(devPath))
        {
            return File.ReadAllText(devPath, Encoding.UTF8);
        }

        return SdkSourceFallback;
    });

    public static string GetSdkSource() => CachedSdkSource.Value;

    public static async Task<string> EnsureSdkFileAsync(string targetDirectory, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(targetDirectory);
        var sdkFilePath = Path.Combine(targetDirectory, "runix_plugin.py");
        await File.WriteAllTextAsync(sdkFilePath, GetSdkSource(), Encoding.UTF8, cancellationToken);
        return sdkFilePath;
    }

    private const string SdkSourceFallback = """
# -*- coding: utf-8 -*-
import sys, json, base64, os
from typing import Any, Dict, List, Optional, Generator, Union

_PROTOCOL_PREFIX = "@@RUNIX:"

class RunixPluginContext:
    def __init__(self, raw_data: Dict[str, Any]):
        self.raw = raw_data
        self.plugin_id: str = raw_data.get("plugin_id", "")
        self.plugin_name: str = raw_data.get("plugin_name", "")
        self.database_engine: Optional[str] = raw_data.get("database_engine")
        self.database_name: Optional[str] = raw_data.get("database_name")
        self.current_schema: Optional[str] = raw_data.get("current_schema")
        self.original_query: Optional[str] = raw_data.get("original_query")
        self.parameters: Dict[str, Any] = raw_data.get("parameters", {})
        self.columns: List[str] = raw_data.get("columns", [])
        self._rows: List[List[Any]] = raw_data.get("rows", [])

    def get_parameter(self, name: str, default: Any = None) -> Any:
        return self.parameters.get(name, default)

    @property
    def row_count(self) -> int:
        return len(self._rows)

    def iter_rows_as_dict(self) -> Generator[Dict[str, Any], None, None]:
        cols = self.columns
        for row in self._rows:
            yield {cols[i]: (row[i] if i < len(row) else None) for i in range(len(cols))}

    def get_rows_as_list(self) -> List[List[Any]]:
        return self._rows

class Runix:
    _cached_context: Optional[RunixPluginContext] = None

    @classmethod
    def get_context(cls) -> RunixPluginContext:
        if cls._cached_context is None:
            try:
                line = sys.stdin.readline()
                if line:
                    data = json.loads(line)
                    cls._cached_context = RunixPluginContext(data)
                else:
                    cls._cached_context = RunixPluginContext({})
            except Exception as ex:
                sys.stderr.write(f"Erro ao deserializar contexto RUNIX do STDIN: {ex}\n")
                cls._cached_context = RunixPluginContext({})
        return cls._cached_context

    @classmethod
    def report_progress(cls, percentage: int, message: str = "", step: int = 0, total: int = 0) -> None:
        cls._send_protocol({
            "type": "progress",
            "percentage": max(0, min(100, int(percentage))),
            "message": str(message),
            "step": int(step),
            "total": int(total)
        })

    @classmethod
    def return_table(cls, columns: List[str], rows: List[List[Any]], title: str = "Resultado do Plugin") -> None:
        table_data = []
        for row in rows:
            table_data.append({columns[i]: (row[i] if i < len(row) else None) for i in range(len(columns))})
        cls._send_protocol({"type": "table", "title": title, "data": table_data})

    @classmethod
    def return_file(cls, file_path: str, mime_type: str = "application/octet-stream", title: Optional[str] = None) -> None:
        abs_path = os.path.abspath(file_path)
        cls._send_protocol({"type": "file", "title": title or os.path.basename(abs_path), "path": abs_path, "mime_type": mime_type})

    @classmethod
    def return_image(cls, image_data_or_path: Union[str, bytes], mime_type: str = "image/png", title: str = "Gráfico do Plugin") -> None:
        if isinstance(image_data_or_path, str) and os.path.isfile(image_data_or_path):
            with open(image_data_or_path, "rb") as f:
                b64 = base64.b64encode(f.read()).decode("ascii")
        elif isinstance(image_data_or_path, (bytes, bytearray)):
            b64 = base64.b64encode(image_data_or_path).decode("ascii")
        elif isinstance(image_data_or_path, str):
            b64 = image_data_or_path
        else:
            raise ValueError("image_data_or_path deve ser um caminho de arquivo, bytes brutos ou string base64")
        cls._send_protocol({"type": "image", "title": title, "data": b64, "mime_type": mime_type})

    @classmethod
    def return_html(cls, html_content: str, title: str = "Relatório HTML") -> None:
        cls._send_protocol({"type": "html", "title": title, "html": html_content})

    @classmethod
    def log(cls, message: str) -> None:
        print(message, flush=True)

    @classmethod
    def _send_protocol(cls, payload: Dict[str, Any]) -> None:
        json_str = json.dumps(payload, ensure_ascii=False)
        sys.stdout.write(f"{_PROTOCOL_PREFIX}{json_str}\n")
        sys.stdout.flush()
""";
}
