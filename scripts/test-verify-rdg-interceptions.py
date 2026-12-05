#!/usr/bin/env python3
"""Self-test of verify-rdg-interceptions.py on synthetic generator output (positive and negative fixtures).

Usage: test-verify-rdg-interceptions.py
"""
import base64
import pathlib
import struct
import subprocess
import sys
import tempfile

import xxhash

VERIFIER = pathlib.Path(__file__).with_name("verify-rdg-interceptions.py")
MAPPING_NAME = "Fixture.EndpointMapping.g.cs"

# Three real call sites; the other Map*( texts are in comments and string literals and must not be counted.
MAPPING = "\n".join([
    "// group.MapGet( in a comment",
    "/* group.MapPut( in a block comment */",
    'var a = group.MapGet("/a", h).WithDescription("app.MapPost( in a string \\" app.MapPut(");',
    'var b = group.MapPost(@"/b ""q"" app.MapPut(", h);',
    'var c = group.MapDelete("""raw app.MapPatch( text""", h);',
    "var d = 'x';",
    "",
])


def sites(text):
    """UTF-16 offsets of the method names of the real call sites in MAPPING."""
    result = []
    for line_start, needle in ((2, "group.MapGet("), (3, "group.MapPost("), (4, "group.MapDelete(")):
        offset = sum(len(line) + len(newline_of(text)) for line in text.split(newline_of(text))[:line_start])
        line = text.split(newline_of(text))[line_start]
        result.append(offset + line.index(needle) + len("group."))
    return result


def newline_of(text):
    return "\r\n" if "\r\n" in text else "\n"


def location(checksum, position):
    data = checksum + struct.pack("<i", position) + ("/obj/generated/" + MAPPING_NAME).encode("utf-8")
    return f'[global::System.Runtime.CompilerServices.InterceptsLocationAttribute(1, "{base64.b64encode(data).decode()}")]'


def write(root, text, positions, checksum=None):
    generator = root / "MinimalOpenAPI" / "MinimalOpenAPI.Generator.MinimalOpenApiGenerator"
    generator.mkdir(parents=True)
    (generator / MAPPING_NAME).write_bytes(b"\xef\xbb\xbf" + text.encode("utf-8"))
    rdg = root / "Microsoft.AspNetCore.Http.RequestDelegateGenerator" / "Generator"
    rdg.mkdir(parents=True)
    checksum = checksum or xxhash.xxh3_128_digest(text.encode("utf-16-le"))
    (rdg / "GeneratedRouteBuilderExtensions.g.cs").write_text("\n".join(location(checksum, p) for p in positions))


def run(name, text, positions, expect_ok, checksum=None):
    with tempfile.TemporaryDirectory() as directory:
        root = pathlib.Path(directory)
        write(root, text, positions, checksum)
        result = subprocess.run([sys.executable, str(VERIFIER), str(root)], capture_output=True, text=True)
    ok = result.returncode == 0
    print(f"{'ok  ' if ok == expect_ok else 'FAIL'} {name}: verifier {'passed' if ok else 'failed'}")
    if ok != expect_ok:
        print(result.stdout + result.stderr)
    return ok == expect_ok


def main():
    lf = MAPPING
    crlf = MAPPING.replace("\n", "\r\n")
    wrong = bytes(16)
    results = [
        run("LF file, every call intercepted", lf, sites(lf), True),
        run("CRLF file, positions of the original text", crlf, sites(crlf), True),
        run("CRLF file, positions of LF-normalized text", crlf, sites(lf), False),
        run("consistent but incorrect checksum", lf, sites(lf), False, checksum=wrong),
        run("one call not intercepted", lf, sites(lf)[:-1], False),
        run("one call intercepted twice", lf, sites(lf) + sites(lf)[:1], False),
        run("interceptor at no call site", lf, sites(lf) + [1], False),
    ]
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
