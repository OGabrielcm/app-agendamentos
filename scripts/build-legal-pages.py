#!/usr/bin/env python3
"""Gera as páginas públicas dos textos legais a partir dos documentos aprovados.

Uso: python3 scripts/build-legal-pages.py   (requer pandoc no PATH)

Cada versão tem endereço próprio e imutável (ADR-94). Para uma versão nova, acrescente
uma entrada em PAGES com o arquivo aprovado e o nome novo; não sobrescreva páginas antigas.
"""
from __future__ import annotations

import html
import pathlib
import re
import subprocess

ROOT = pathlib.Path(__file__).resolve().parents[1]
OUT = ROOT / "frontend" / "public" / "legal"

PAGES = [
    ("docs/propostas/aviso-privacidade-v1.0-2026-11-10.md", "privacidade-v1.0.html"),
    ("docs/propostas/termos-uso-v1.0-2026-11-10.md", "termos-v1.0.html"),
]

TEMPLATE = """<!doctype html>
<html lang="pt-BR">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="robots" content="index,follow">
<title>{title}</title>
<link rel="icon" href="/favicon.svg" type="image/svg+xml">
<link rel="stylesheet" href="legal.css">
</head>
<body>
<header class="legal-header"><a href="/">Atendaly</a></header>
<main class="legal">
<h1>{title}</h1>
{body}
</main>
<footer class="legal-footer">
<a href="privacidade-v1.0.html">Aviso de privacidade</a>
<a href="termos-v1.0.html">Termos de uso</a>
<a href="mailto:contato@atendaly.com">contato@atendaly.com</a>
</footer>
</body>
</html>
"""


def published_markdown(source: str) -> tuple[str, str]:
    lines = source.splitlines()
    title = lines[0].removeprefix("# ").strip()
    # O cabeçalho do documento (maturidade, endereço proposto) termina na primeira régua "---".
    rule = next(i for i, line in enumerate(lines) if line.strip() == "---")
    body = "\n".join(lines[rule + 1:]).strip() + "\n"
    body = body.replace("https://atendaly.com/legal/", "")
    if re.search(r"\]\((?!https?://|mailto:|#|privacidade-|termos-)", body):
        raise SystemExit(f"Link relativo ao repositório no texto publicado: {title}")
    return title, body


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    for source, target in PAGES:
        title, body = published_markdown((ROOT / source).read_text(encoding="utf-8"))
        rendered = subprocess.run(
            ["pandoc", "--from=gfm-raw_html", "--to=html5", "--wrap=none"],
            input=body, capture_output=True, text=True, check=True, encoding="utf-8",
        ).stdout
        (OUT / target).write_text(TEMPLATE.format(title=html.escape(title), body=rendered.strip()),
                                  encoding="utf-8", newline="\n")
        print(f"{target}: ok")


if __name__ == "__main__":
    main()
