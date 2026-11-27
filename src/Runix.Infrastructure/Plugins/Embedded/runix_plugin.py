# -*- coding: utf-8 -*-
"""
RUNIX Plugin Helper SDK (runix_plugin.py)
----------------------------------------
Biblioteca leve embutida do ecossistema RUNIX Studio para criação de plugins em Python.
Zero dependências externas: utiliza exclusivamente a biblioteca padrão do Python.
"""

import sys
import json
import base64
import os
from typing import Any, Dict, List, Optional, Generator, Union

_PROTOCOL_PREFIX = "@@RUNIX:"


class RunixPluginContext:
    """Encapsula o contexto da execução recebido do RUNIX Studio."""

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
        """Obtém um parâmetro informado pelo usuário."""
        return self.parameters.get(name, default)

    @property
    def row_count(self) -> int:
        """Retorna o número de linhas recebidas."""
        return len(self._rows)

    def iter_rows_as_dict(self) -> Generator[Dict[str, Any], None, None]:
        """Itera sobre as linhas como dicionários chave-valor baseados nos nomes das colunas."""
        cols = self.columns
        for row in self._rows:
            yield {cols[i]: (row[i] if i < len(row) else None) for i in range(len(cols))}

    def get_rows_as_list(self) -> List[List[Any]]:
        """Retorna as linhas brutas como listas de valores."""
        return self._rows


class Runix:
    """Interface estática principal para interação do script com o RUNIX Studio."""

    _cached_context: Optional[RunixPluginContext] = None

    @classmethod
    def get_context(cls) -> RunixPluginContext:
        """Lê e armazena em cache o contexto enviado pelo RUNIX no STDIN."""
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
        """Emite uma notificação estruturada de progresso para a barra de status do RUNIX."""
        payload = {
            "type": "progress",
            "percentage": max(0, min(100, int(percentage))),
            "message": str(message),
            "step": int(step),
            "total": int(total)
        }
        cls._send_protocol(payload)

    @classmethod
    def return_table(cls, columns: List[str], rows: List[List[Any]], title: str = "Resultado do Plugin") -> None:
        """Retorna um conjunto de dados tabulares para ser renderizado no DataGrid do RUNIX."""
        table_data = []
        for row in rows:
            table_data.append({columns[i]: (row[i] if i < len(row) else None) for i in range(len(columns))})
        
        payload = {
            "type": "table",
            "title": title,
            "data": table_data
        }
        cls._send_protocol(payload)

    @classmethod
    def return_file(cls, file_path: str, mime_type: str = "application/octet-stream", title: Optional[str] = None) -> None:
        """Notifica o RUNIX de que um arquivo foi gerado no disco."""
        abs_path = os.path.abspath(file_path)
        payload = {
            "type": "file",
            "title": title or os.path.basename(abs_path),
            "path": abs_path,
            "mime_type": mime_type
        }
        cls._send_protocol(payload)

    @classmethod
    def return_image(cls, image_data_or_path: Union[str, bytes], mime_type: str = "image/png", title: str = "Gráfico do Plugin") -> None:
        """Retorna uma imagem (PNG, JPEG, SVG) codificada em Base64 para exibição na aba visual do RUNIX."""
        if isinstance(image_data_or_path, str) and os.path.isfile(image_data_or_path):
            with open(image_data_or_path, "rb") as f:
                b64 = base64.b64encode(f.read()).decode("ascii")
        elif isinstance(image_data_or_path, (bytes, bytearray)):
            b64 = base64.b64encode(image_data_or_path).decode("ascii")
        elif isinstance(image_data_or_path, str):
            b64 = image_data_or_path  # Já está em base64
        else:
            raise ValueError("image_data_or_path deve ser um caminho de arquivo, bytes brutos ou string base64")

        payload = {
            "type": "image",
            "title": title,
            "data": b64,
            "mime_type": mime_type
        }
        cls._send_protocol(payload)

    @classmethod
    def return_html(cls, html_content: str, title: str = "Relatório HTML") -> None:
        """Retorna um relatório ou visualização HTML para ser renderizado na aba visual do RUNIX."""
        payload = {
            "type": "html",
            "title": title,
            "html": html_content
        }
        cls._send_protocol(payload)

    @classmethod
    def log(cls, message: str) -> None:
        """Escreve uma linha de log comum no stdout (exibida no console do RUNIX)."""
        print(message, flush=True)

    @classmethod
    def _send_protocol(cls, payload: Dict[str, Any]) -> None:
        """Envia mensagem serializada no stdout com prefixo reconhecido pelo parser do RUNIX."""
        json_str = json.dumps(payload, ensure_ascii=False)
        sys.stdout.write(f"{_PROTOCOL_PREFIX}{json_str}\n")
        sys.stdout.flush()
