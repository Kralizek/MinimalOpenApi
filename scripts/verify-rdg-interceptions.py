#!/usr/bin/env python3
"""Checks that the Request Delegate Generator intercepted every MinimalOpenAPI-generated endpoint mapping.

Usage: verify-rdg-interceptions.py <generated-files-root> [<generated-files-root> ...]

Each root is a project's CompilerGeneratedFilesOutputPath (EmitCompilerGeneratedFiles=true), one per compilation;
TFM subdirectories are searched as well. For every compilation that contains MinimalOpenAPI endpoint mapping
sources (*.EndpointMapping.g.cs), the number of Map* calls in them must equal the number of RDG interceptors whose
InterceptsLocation (version 1: base64 of a 16-byte content checksum, a 4-byte position and the file name) points
into those files. Successful HTTP requests alone do not show this: an unintercepted mapping still works under JIT.
Multipart forms bound by the framework's complex form mapper are mapped in *.MappedForms.g.cs, in the regular
generator phase that the Request Delegate Generator cannot see (MOA029): they count as mappings and are never
intercepted, so a compilation with such a form fails.
"""
import base64
import pathlib
import re
import sys

MAP_CALL = re.compile(r"\.Map(?:Get|Post|Put|Delete|Patch|Methods)\(")
LOCATION = re.compile(r'InterceptsLocationAttribute\(1, "([^"]+)"\)')


def compilations(root: pathlib.Path):
    """Yields directories holding one compilation's generator output (the parent of the generator folders)."""
    for mapping in root.rglob("*.EndpointMapping.g.cs"):
        for parent in mapping.parents:
            if parent.name == "MinimalOpenAPI" and parent.parent != parent:
                yield parent.parent
                break


def main(roots):
    failures = 0
    checked = set()
    for root in map(pathlib.Path, roots):
        if not root.exists():
            print(f"FAIL {root}: no generated files", file=sys.stderr)
            failures += 1
            continue
        for compilation in sorted(set(compilations(root))):
            if compilation in checked:
                continue
            checked.add(compilation)
            generated = compilation / "MinimalOpenAPI"
            mappings = list(generated.rglob("*.EndpointMapping.g.cs")) + list(generated.rglob("*.MappedForms.g.cs"))
            names = {m.name for m in mappings}
            expected = sum(len(MAP_CALL.findall(m.read_text(encoding="utf-8"))) for m in mappings)
            intercepted = 0
            for rdg in compilation.glob("Microsoft.AspNetCore.Http.RequestDelegateGenerator/**/*.cs"):
                for data in LOCATION.findall(rdg.read_text(encoding="utf-8")):
                    target = base64.b64decode(data)[20:].decode("utf-8")
                    if pathlib.PurePath(target.replace("\\", "/")).name in names:
                        intercepted += 1
            status = "ok  " if intercepted == expected and expected > 0 else "FAIL"
            print(f"{status} {compilation}: {intercepted}/{expected} MinimalOpenAPI mappings intercepted")
            if status == "FAIL":
                failures += 1
    if not checked:
        print("FAIL: no MinimalOpenAPI endpoint mappings found", file=sys.stderr)
        failures += 1
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
