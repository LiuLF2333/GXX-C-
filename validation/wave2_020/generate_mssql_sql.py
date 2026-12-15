"""Generate the C# constant unit from the Pascal concatenation expressions."""
from __future__ import annotations

import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
SOURCE = ROOT / "Common" / "MsSqlCreateTableSql.pas"
OUTPUT = ROOT / "CSharpPort" / "staged" / "Common" / "MsSqlCreateTableSql.cs"


def pascal_assignments(text: str) -> list[tuple[str, list[tuple[str, str]]]]:
    declarations = list(re.finditer(r"(?im)^\s*(MSSQL_[A-Z0-9_]+)\s*=", text))
    result: list[tuple[str, list[tuple[str, str]]]] = []
    for declaration in declarations:
        i = declaration.end()
        tokens: list[tuple[str, str]] = []
        while i < len(text):
            ch = text[i]
            if ch.isspace():
                i += 1
                continue
            if text.startswith("//", i):
                end = text.find("\n", i)
                i = len(text) if end < 0 else end + 1
                continue
            if ch == "'":
                i += 1
                value: list[str] = []
                while i < len(text):
                    if text[i] == "'":
                        if i + 1 < len(text) and text[i + 1] == "'":
                            value.append("'")
                            i += 2
                            continue
                        i += 1
                        break
                    value.append(text[i])
                    i += 1
                else:
                    raise ValueError(f"Unterminated Pascal string in {declaration.group(1)}")
                tokens.append(("str", "".join(value)))
                continue
            if ch == "+":
                tokens.append(("plus", ch))
                i += 1
                continue
            if ch == ";":
                break
            identifier = re.match(r"[A-Za-z_][A-Za-z0-9_]*", text[i:])
            if identifier:
                tokens.append(("id", identifier.group(0)))
                i += len(identifier.group(0))
                continue
            raise ValueError(f"Unexpected token {ch!r} in {declaration.group(1)} at offset {i}")
        if i >= len(text) or text[i] != ";":
            raise ValueError(f"Missing semicolon in {declaration.group(1)}")
        result.append((declaration.group(1), tokens))
    return result


def main() -> None:
    assignments = pascal_assignments(SOURCE.read_text(encoding="utf-8-sig"))
    chunks = [
        "// Generated from Common/MsSqlCreateTableSql.pas; preserve its SQL text and CRLF line breaks.",
        "namespace GameOfGeeM2.CSharp.Common;",
        "",
        "/// <summary>Microsoft SQL Server schema/version text ported verbatim from the Delphi source.</summary>",
        "public static class MsSqlCreateTableSql",
        "{",
        '    private const string LineBreak = "\\r\\n";',
    ]
    known: set[str] = set()
    evaluated: dict[str, str] = {}
    for name, tokens in assignments:
        parts: list[str] = []
        value_parts: list[str] = []
        for kind, token in tokens:
            if kind == "str":
                parts.append(json.dumps(token, ensure_ascii=True))
                value_parts.append(token)
            elif kind == "id":
                if token.lower() == "slinebreak":
                    parts.append("LineBreak")
                    value_parts.append("\r\n")
                elif token in known:
                    parts.append(token)
                    value_parts.append(evaluated[token])
                else:
                    raise ValueError(f"Unknown constant reference {token!r} in {name}")
        if not parts:
            raise ValueError(f"Empty expression in {name}")
        chunks.append(f"    public static readonly string {name} =")
        for index, part in enumerate(parts):
            suffix = ";" if index == len(parts) - 1 else " +"
            chunks.append(f"        {part}{suffix}")
        chunks.append("")
        known.add(name)
        evaluated[name] = "".join(value_parts)
    chunks.append("}")
    OUTPUT.write_text("\n".join(chunks) + "\n", encoding="utf-8")
    (OUTPUT.parent.parent.parent / "validation" / "wave2_020" / "expected.json").write_text(
        json.dumps(evaluated, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    print(f"generated {OUTPUT.relative_to(ROOT)} with {len(assignments)} constants")


if __name__ == "__main__":
    main()
