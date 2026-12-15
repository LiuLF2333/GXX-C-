#!/usr/bin/env python3
"""Compare the staged NpcCommon constants and active registries to Delphi."""

from __future__ import annotations

import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
PASCAL = ROOT / "M2Engine" / "NpcCommon.pas"
CSHARP = ROOT / "CSharpPort" / "staged" / "M2Engine" / "NpcCommon.cs"


def require_equal(label: str, expected: object, actual: object) -> None:
    if expected != actual:
        raise AssertionError(f"{label} differs\nDelphi: {expected!r}\nC#:     {actual!r}")


def pascal_constants(source: str) -> tuple[dict[str, int], dict[str, str]]:
    const_start = source.index("const\n")
    var_start = source.index("\nvar\n", const_start)
    values = source[const_start:var_start]
    integers: dict[str, int] = {}
    strings: dict[str, str] = {}
    for line in values.splitlines():
        match = re.match(r"\s*(\w+)\s*=\s*([^;]+);", line)
        if not match:
            continue
        name, value = match.groups()
        value = value.strip()
        if re.fullmatch(r"-?\d+", value):
            integers[name] = int(value)
        elif len(value) >= 2 and value[0] == "'" and value[-1] == "'":
            strings[name] = value[1:-1].replace("''", "'")
    return integers, strings


def csharp_constants(source: str) -> tuple[dict[str, int], dict[str, str]]:
    integers = {
        name: int(value)
        for name, value in re.findall(r"public const int (\w+) = (-?\d+);", source)
    }
    strings: dict[str, str] = {}
    pattern = r'public const string (\w+) = ("(?:\\.|[^"\\])*");'
    for name, literal in re.findall(pattern, source):
        strings[name] = bytes(literal[1:-1], "utf-8").decode("unicode_escape")
    return integers, strings


def registry_section(source: str, declaration: str) -> str:
    start = source.index(declaration)
    end = source.find("\nprocedure ", start + len(declaration))
    return source[start:] if end < 0 else source[start:end]


def pascal_registry(source: str, initializer: str, list_name: str,
                    integer_constants: dict[str, int],
                    string_constants: dict[str, str]) -> list[tuple[str, int]]:
    section = registry_section(source, f"procedure {initializer}")
    pattern = rf"^\s*{list_name}\.AddObject\((?:'((?:[^']|'')*)'|(\w+)),\s*TObject\((\w+)\)\)"
    entries: list[tuple[str, int]] = []
    for match in re.finditer(pattern, section, re.MULTILINE):
        literal, symbol, code_symbol = match.groups()
        name = literal.replace("''", "'") if literal is not None else string_constants[symbol]
        entries.append((name, integer_constants[code_symbol]))
    return entries


def csharp_registry(source: str, declaration: str,
                    integer_constants: dict[str, int],
                    string_constants: dict[str, str]) -> list[tuple[str, int]]:
    start = source.index(declaration)
    end = source.index("\n    ];", start)
    section = source[start:end]
    pattern = r'^\s*new\((?:"((?:\\.|[^"\\])*)"|(\w+)),\s*(\w+)\),?$'
    entries: list[tuple[str, int]] = []
    for match in re.finditer(pattern, section, re.MULTILINE):
        literal, symbol, code_symbol = match.groups()
        name = (bytes(literal, "utf-8").decode("unicode_escape") if literal is not None
                else string_constants[symbol])
        entries.append((name, integer_constants[code_symbol]))
    return entries


def main() -> None:
    pascal = PASCAL.read_text(encoding="utf-8-sig")
    csharp = CSHARP.read_text(encoding="utf-8-sig")
    pas_ints, pas_strings = pascal_constants(pascal)
    cs_ints, cs_strings = csharp_constants(csharp)
    require_equal("integer constants", pas_ints, cs_ints)
    require_equal("string constants", pas_strings, cs_strings)

    registries = [
        ("process labels", "InitNpcProcessCommoand", "g_NpcProcessCommand", "NpcProcessCommandEntries"),
        ("condition commands", "InitCmdConditionList", "g_CmdConditionList", "CmdConditionListEntries"),
        ("action commands", "InitCmdActionList", "g_CmdActionList", "CmdActionListEntries"),
        ("variable names", "InitNpcVarNameList", "g_NpcVarNameList", "NpcVarNameListEntries"),
    ]
    for label, initializer, list_name, csharp_name in registries:
        expected = pascal_registry(pascal, initializer, list_name, pas_ints, pas_strings)
        actual = csharp_registry(csharp, f"private static readonly NpcCommonEntry[] {csharp_name}",
                                 cs_ints, cs_strings)
        require_equal(label, expected, actual)
        print(f"{label}: {len(actual)} entries match")

    print(f"constants: {len(cs_ints)} integers and {len(cs_strings)} strings match")


if __name__ == "__main__":
    main()
