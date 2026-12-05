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
reports it), one to one. All interceptors of one file must carry the same checksum. Locations that match no call
site (for example from a stale or different version of the file) fail. Successful HTTP requests alone do not show
interception: an unintercepted mapping still works under JIT.
"""
import base64
import collections
import pathlib
import re
import struct
import sys

# The names MinimalOpenAPI emits: Map + the PascalCase HTTP method, or MapMethods.
MAP_CALL = re.compile(r"\.(Map(?:Get|Post|Put|Delete|Patch|Head|Options|Trace|Methods))\(")
LOCATION = re.compile(r'InterceptsLocationAttribute\(1, "([^"]+)"\)')


def utf16_offset(text: str, index: int) -> int:
    return len(text[:index].encode("utf-16-le")) // 2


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
    for mapping in mappings:
        text = mapping.read_text(encoding="utf-8-sig")
        for match in MAP_CALL.finditer(text):
            sites.add((mapping.name, utf16_offset(text, match.start(1))))
    names = {name for name, _ in sites} | {m.name for m in mappings}

    located = collections.Counter()
    checksums = collections.defaultdict(set)
    for rdg in compilation.glob("Microsoft.AspNetCore.Http.RequestDelegateGenerator/**/*.cs"):
        for data in LOCATION.findall(rdg.read_text(encoding="utf-8-sig")):
            raw = base64.b64decode(data)
            checksum, position = raw[:16], struct.unpack("<i", raw[16:20])[0]
            name = pathlib.PurePath(raw[20:].decode("utf-8").replace("\\", "/")).name
            if name in names:
                located[(name, position)] += 1
                checksums[name].add(checksum)

    problems = []
    missing = sorted(sites - set(located))
    unknown = sorted(set(located) - sites)
    duplicated = sorted(site for site, count in located.items() if count > 1)
    inconsistent = sorted(name for name, values in checksums.items() if len(values) > 1)
    if not sites:
        problems.append("no generated mapping call sites")
    if missing:
        problems.append("not intercepted: " + ", ".join(f"{n}@{p}" for n, p in missing))
    if unknown:
        problems.append("interceptors at no generated call site (stale or foreign): " + ", ".join(f"{n}@{p}" for n, p in unknown))
    if duplicated:
        problems.append("intercepted more than once: " + ", ".join(f"{n}@{p}" for n, p in duplicated))
    if inconsistent:
        problems.append("different content checksums for one file: " + ", ".join(inconsistent))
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
