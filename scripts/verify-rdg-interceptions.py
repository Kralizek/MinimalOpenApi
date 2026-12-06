#!/usr/bin/env python3
"""Checks that the Request Delegate Generator intercepted every MinimalOpenAPI-generated endpoint mapping.

Usage: verify-rdg-interceptions.py <generated-files-root> [<generated-files-root> ...]

Each root is one project's CompilerGeneratedFilesOutputPath (EmitCompilerGeneratedFiles=true); TFM subdirectories
are searched as well, and each directory holding a MinimalOpenAPI generator folder is one compilation. Every supplied
root must contain at least one compilation with MinimalOpenAPI endpoint mappings: pass one root per project that is
expected to generate endpoints, so missing evidence fails instead of being skipped.

For each compilation, every generated mapping call site (the Map* method name of each group.Map*( call in
*.EndpointMapping.g.cs, and in *.MappedForms.g.cs, which holds forms bound by the framework's complex form mapper in
the regular generator phase and is never intercepted, MOA029) must be the target of exactly one RDG interceptor.
An interceptor's InterceptsLocation (version 1: base64 of a 16-byte content checksum, a 4-byte little-endian position
and the file name) is decoded and matched by file name and position (UTF-16 offset of the method name, as Roslyn
reports it), one to one. Its checksum must equal the checksum of the generated file as written: Roslyn's
SourceText.GetContentHash(), the XXH3-128 hash (canonical, big-endian) of the text's UTF-16 code units, computed
here from the file's exact characters (line endings preserved, byte order mark excluded). Locations that match no
call site, or carry another checksum (a stale or different version of the file), fail. Call sites are only counted
in code: text in comments and string or character literals (for example an operation description containing
"app.MapGet(") is ignored. Successful HTTP requests alone do not show interception: an unintercepted mapping still
works under JIT.

Requires the Python xxhash package (pip install xxhash, or the python3-xxhash system package).
"""
import base64
import collections
import pathlib
import re
import struct
import sys

try:
    import xxhash
except ImportError:  # pragma: no cover - environment check
    print("verify-rdg-interceptions.py needs the xxhash package: pip install xxhash (or apt install python3-xxhash)",
          file=sys.stderr)
    sys.exit(2)

# The names MinimalOpenAPI emits: Map + the PascalCase HTTP method, or MapMethods.
MAP_CALL = re.compile(r"\.(Map(?:Get|Post|Put|Delete|Patch|Head|Options|Trace|Methods))\(")
LOCATION = re.compile(r'InterceptsLocationAttribute\(1, "([^"]+)"\)')


def utf16_offset(text: str, index: int) -> int:
    return len(text[:index].encode("utf-16-le")) // 2


def read_source(path: pathlib.Path) -> str:
    """The file's text as the compiler saw it: decoded without newline translation, byte order mark removed."""
    return path.read_bytes().decode("utf-8-sig")


def content_checksum(text: str) -> bytes:
    """Roslyn's SourceText.GetContentHash(): XXH3-128 of the UTF-16 code units, canonical (big-endian) form."""
    return xxhash.xxh3_128_digest(text.encode("utf-16-le"))


def code_only(text: str) -> str:
    """The text with comments and string/character literals blanked out, keeping every offset."""
    out = list(text)
    i, n = 0, len(text)

    def blank(start, end):
        for k in range(start, min(end, n)):
            if out[k] not in "\r\n":
                out[k] = " "

    while i < n:
        c = text[i]
        if text.startswith("//", i):
            end = text.find("\n", i)
            end = n if end < 0 else end
            blank(i, end)
            i = end
        elif text.startswith("/*", i):
            end = text.find("*/", i + 2)
            end = n if end < 0 else end + 2
            blank(i, end)
            i = end
        else:
            m = re.match(r'(\$+@?|@\$*)?("{3,})', text[i:])
            if m:  # raw string literal: closes with the same number of quotes
                quotes = m.group(2)
                end = text.find(quotes, i + m.end())
                end = n if end < 0 else end + len(quotes)
                blank(i, end)
                i = end
                continue
            m = re.match(r'(\$?@|@\$)"', text[i:])
            if m:  # verbatim string: "" escapes a quote
                j = i + m.end()
                while j < n:
                    if text[j] == '"':
                        if j + 1 < n and text[j + 1] == '"':
                            j += 2
                            continue
                        break
                    j += 1
                blank(i, j + 1)
                i = j + 1
                continue
            m = re.match(r'\$?"', text[i:])
            if m or c == "'":  # regular (or interpolated) string, or character literal: backslash escapes
                quote = '"' if m else "'"
                j = i + (m.end() if m else 1)
                while j < n and text[j] != quote and text[j] != "\n":
                    j += 2 if text[j] == "\\" else 1
                blank(i, j + 1)
                i = j + 1
                continue
            i += 1
    return "".join(out)


def compilations(root: pathlib.Path):
    """Yields directories holding one compilation's generator output (the parent of the generator folders)."""
    for mapping in root.rglob("*.EndpointMapping.g.cs"):
        for parent in mapping.parents:
            if parent.name == "MinimalOpenAPI" and parent.parent != parent:
                yield parent.parent
                break


def check(compilation: pathlib.Path) -> bool:
    generated = compilation / "MinimalOpenAPI"
    mappings = list(generated.rglob("*.EndpointMapping.g.cs")) + list(generated.rglob("*.MappedForms.g.cs"))
    sites = set()
    expected_checksums = {}
    problems = []
    for mapping in mappings:
        text = read_source(mapping)
        if mapping.name in expected_checksums:
            problems.append(f"several generated files named {mapping.name}")
        expected_checksums[mapping.name] = content_checksum(text)
        for match in MAP_CALL.finditer(code_only(text)):
            sites.add((mapping.name, utf16_offset(text, match.start(1))))
    names = set(expected_checksums)

    located = collections.Counter()
    checksums = collections.defaultdict(set)
    for rdg in compilation.glob("Microsoft.AspNetCore.Http.RequestDelegateGenerator/**/*.cs"):
        for data in LOCATION.findall(read_source(rdg)):
            raw = base64.b64decode(data)
            checksum, position = raw[:16], struct.unpack("<i", raw[16:20])[0]
            name = pathlib.PurePath(raw[20:].decode("utf-8").replace("\\", "/")).name
            if name in names:
                located[(name, position)] += 1
                checksums[name].add(checksum)

    missing = sorted(sites - set(located))
    unknown = sorted(set(located) - sites)
    duplicated = sorted(site for site, count in located.items() if count > 1)
    stale = sorted(name for name, values in checksums.items() if values != {expected_checksums[name]})
    if not sites:
        problems.append("no generated mapping call sites")
    if missing:
        problems.append("not intercepted: " + ", ".join(f"{n}@{p}" for n, p in missing))
    if unknown:
        problems.append("interceptors at no generated call site (stale or foreign): " + ", ".join(f"{n}@{p}" for n, p in unknown))
    if duplicated:
        problems.append("intercepted more than once: " + ", ".join(f"{n}@{p}" for n, p in duplicated))
    if stale:
        problems.append("content checksum differs from the generated file (stale or foreign): " + ", ".join(stale))
    intercepted = len(sites & set(located))
    status = "FAIL" if problems else "ok  "
    print(f"{status} {compilation}: {intercepted}/{len(sites)} MinimalOpenAPI mapping call sites intercepted")
    for problem in problems:
        print(f"     {problem}")
    return not problems


def main(roots):
    if not roots:
        print("usage: verify-rdg-interceptions.py <generated-files-root> [...]", file=sys.stderr)
        return 2
    failures = 0
    checked = set()
    for root in map(pathlib.Path, roots):
        found = sorted(set(compilations(root))) if root.exists() else []
        if not found:
            print(f"FAIL {root}: no compilation with MinimalOpenAPI endpoint mappings", file=sys.stderr)
            failures += 1
            continue
        for compilation in found:
            if compilation in checked:
                continue
            checked.add(compilation)
            if not check(compilation):
                failures += 1
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
