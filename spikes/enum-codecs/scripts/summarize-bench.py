#!/usr/bin/env python3
"""Condenses BenchmarkDotNet CSVs (results/bench/<tfm>/results) into results/bench-summary.md."""
import csv
import pathlib

ROOT = pathlib.Path(__file__).resolve().parent.parent
BENCH = ROOT / "results" / "bench"
PARAMS = ["Category", "Strategy"]
out = ["# Benchmark summary (#141 spike)\n",
       "Mean ± error (99.9% CI half-width), allocated bytes per operation. Ratio is against the class baseline",
       "row *within the same parameter group*. In-process toolchain, 4 warmup + 12 x 150 ms iterations.\n"]

files = sorted({p.name for tfm in BENCH.iterdir() for p in (tfm / "results").glob("*-report.csv")})
for name in files:
    title = name.replace("EnumSpike.Benchmarks.", "").replace("-report.csv", "")
    out.append(f"## {title}\n")
    rows = {}
    for tfm in ["net10.0", "net11.0"]:
        path = BENCH / tfm / "results" / name
        if not path.exists():
            continue
        with path.open(encoding="utf-8-sig") as f:
            for r in csv.DictReader(f):
                key = (r["Method"].strip("'"), " ".join(r.get(p, "") for p in PARAMS if r.get(p)))
                rows.setdefault(key, {})[tfm] = r
    out.append("| method | params | net10 mean ± err | net10 ratio | net10 alloc | net11 mean ± err | net11 ratio | net11 alloc |")
    out.append("|---|---|---:|---:|---:|---:|---:|---:|")
    for (method, params), by in rows.items():
        cells = []
        for tfm in ["net10.0", "net11.0"]:
            r = by.get(tfm)
            if r is None:
                cells += ["", "", ""]
            else:
                cells += [f"{r['Mean']} ± {r['Error']}", r.get("Ratio", ""), r.get("Allocated", "")]
        out.append(f"| {method} | {params} | " + " | ".join(cells) + " |")
    out.append("")

(ROOT / "results" / "bench-summary.md").write_text("\n".join(out), encoding="utf-8")
print("wrote results/bench-summary.md")
