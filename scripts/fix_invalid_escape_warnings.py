#!/usr/bin/env python3
"""Fix Python SyntaxWarning: invalid escape sequence in vendor/tool scripts.

Converts non-raw string literals that contain invalid escapes (common in
regex patterns like \\s, \\., \\w, \\g) into raw strings (r"...").

Usage (from the Dev App root, or pass a path):
  python scripts/fix_invalid_escape_warnings.py
  python scripts/fix_invalid_escape_warnings.py "E:\\Zs_Database\\04_Projects\\My App\\Z-s-Multi_Tool_Dev_App"
"""

from __future__ import annotations

import argparse
import io
import py_compile
import sys
import tokenize
import warnings
from pathlib import Path

_VALID_ESCAPE_STARTERS = set("\\'\"abfnrtvNuxU0123456789\n\r")


def _string_needs_raw(token_text: str) -> bool:
    text = token_text
    prefixes = ""
    while text and text[0] in "rRuUbBfF":
        prefixes += text[0]
        text = text[1:]
    if "r" in prefixes.lower() or "b" in prefixes.lower():
        return False
    if len(text) < 2:
        return False

    if text.startswith("'''") or text.startswith('"""'):
        quote = text[:3]
        body = text[3 : -3 if text.endswith(quote) else None]
    else:
        quote = text[0]
        body = text[1:-1]

    i = 0
    while i < len(body):
        ch = body[i]
        if ch != "\\":
            i += 1
            continue
        if i + 1 >= len(body):
            return True
        nxt = body[i + 1]
        if nxt not in _VALID_ESCAPE_STARTERS:
            return True
        i += 2
    return False


def _to_raw_string(token_text: str) -> str:
    text = token_text
    prefixes = ""
    while text and text[0] in "uUbBfF":
        prefixes += text[0]
        text = text[1:]
    if text and text[0] in "rR":
        return token_text
    raw = "R" if prefixes and prefixes.isupper() else "r"
    return prefixes + raw + text


def fix_source(source: str) -> tuple[str, int]:
    raw = source.encode("utf-8")
    try:
        tokens = list(tokenize.tokenize(io.BytesIO(raw).readline))
    except tokenize.TokenError:
        return source, 0

    fixed_tokens = []
    changed = 0
    for tok in tokens:
        if tok.type == tokenize.STRING and _string_needs_raw(tok.string):
            tok = tok._replace(string=_to_raw_string(tok.string))
            changed += 1
        fixed_tokens.append(tok)

    if changed == 0:
        return source, 0

    fixed = tokenize.untokenize(fixed_tokens)
    if isinstance(fixed, bytes):
        fixed = fixed.decode("utf-8")
    if not source.endswith("\n") and fixed.endswith("\n"):
        fixed = fixed[:-1]
    return fixed, changed


def file_has_escape_warnings(path: Path) -> bool:
    with warnings.catch_warnings(record=True) as caught:
        warnings.simplefilter("always", SyntaxWarning)
        try:
            py_compile.compile(str(path), doraise=True)
        except py_compile.PyCompileError:
            return False
    return any(
        issubclass(w.category, SyntaxWarning)
        and "invalid escape sequence" in str(w.message)
        for w in caught
    )


def fix_file(path: Path, dry_run: bool = False) -> int:
    original = path.read_text(encoding="utf-8", errors="surrogateescape")
    fixed, n = fix_source(original)
    if n == 0 or fixed == original:
        return 0
    if dry_run:
        return n
    path.write_text(fixed, encoding="utf-8", errors="surrogateescape")
    return n


def iter_targets(root: Path) -> list[Path]:
    prefer = (
        "strip_asm.py",
        "approvalTests.py",
        "make.py",
        "gen_decomp_delta_stats.py",
        "gen_decomp_stats.py",
    )
    found: list[Path] = []
    for name in prefer:
        found.extend(root.rglob(name))
    cue = list(root.rglob("CUE4Parse*/**/*.py"))
    if not cue:
        cue = list(root.rglob("**/ACL/external/**/*.py"))
    for p in cue:
        if p not in found:
            found.append(p)
    seen = set()
    out = []
    for p in found:
        rp = p.resolve()
        if rp in seen:
            continue
        seen.add(rp)
        out.append(p)
    return out


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", nargs="?", default=".", help="Project root to scan")
    parser.add_argument("--dry-run", action="store_true")
    args = parser.parse_args()
    root = Path(args.root).expanduser().resolve()
    if not root.is_dir():
        print(f"Not a directory: {root}", file=sys.stderr)
        return 1

    targets = iter_targets(root)
    if not targets:
        scan_roots = [
            root / "modules" / "AI" / "ue_tools",
            root / "modules",
            root,
        ]
        for sr in scan_roots:
            if not sr.is_dir():
                continue
            for p in sr.rglob("*.py"):
                if file_has_escape_warnings(p):
                    targets.append(p)
            if targets:
                break

    if not targets:
        print(f"No matching Python files under {root}")
        return 0

    total_files = 0
    total_strings = 0
    still_warn = []

    for path in targets:
        if not path.is_file():
            continue
        known = path.name in {
            "strip_asm.py",
            "approvalTests.py",
            "make.py",
            "gen_decomp_delta_stats.py",
            "gen_decomp_stats.py",
        }
        if not known and not file_has_escape_warnings(path):
            continue
        n = fix_file(path, dry_run=args.dry_run)
        if n:
            total_files += 1
            total_strings += n
            action = "Would fix" if args.dry_run else "Fixed"
            print(f"{action} {n} string(s) in {path}")
        if not args.dry_run and file_has_escape_warnings(path):
            still_warn.append(path)

    print(
        f"Done. {total_files} file(s), {total_strings} string literal(s) "
        f"{'would be ' if args.dry_run else ''}updated."
    )
    if still_warn:
        print("Still warning after fix:", file=sys.stderr)
        for p in still_warn:
            print(f"  {p}", file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
