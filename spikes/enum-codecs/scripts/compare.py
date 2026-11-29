#!/usr/bin/env python3
"""Compares matrix TSVs of an experimental mode against the baseline (#141 spike).

Usage: python scripts/compare.py [Mode ...]   (default: BodyFix Generic Specialized)
Writes results/compat-<Mode>.md and prints a summary. Experimental strategies (A, B, C) are
compared with the baseline generated mapping ("moa") for the same location and input.
"""
import collections
import csv
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
RESULTS = ROOT / "results"
TFMS = ["net10.0", "net11.0"]


def load(kind, mode, tfm):
    path = RESULTS / f"{kind}-{mode}-{tfm}.tsv"
    if not path.exists():
        return None, {}
    lines = path.read_text(encoding="utf-8").splitlines()
    header = lines[0]
    rows = {}
    for row in csv.reader(lines[2:], delimiter="\t", quoting=csv.QUOTE_NONE):
        area, location, strategy, value, outcome = row
        rows[(area, location, strategy, value)] = outcome
    return header, rows


def ok(outcome):
    return outcome.startswith("OK") or outcome.startswith("200")


def classify(before, after):
    if before == after:
        return "same"
    if before is None:
        return "new location"
    if ok(before) and not ok(after):
        return "now rejected"
    if not ok(before) and ok(after):
        return "now accepted"
    if ok(before) and ok(after):
        return "value/output changed"
    return "error changed"


def compare(mode):
    out = [f"# Compatibility: {mode} vs Baseline\n"]
    summary = collections.Counter()
    for kind in ["http", "json"]:
        # Framework divergence inside a mode.
        for m in ["Baseline", mode]:
            _, a = load(kind, m, TFMS[0])
            _, b = load(kind, m, TFMS[1])
            diff = [k for k in a if a.get(k) != b.get(k)]
            out.append(f"- `{kind}` {m}: {len(diff)} outcome(s) differ between {TFMS[0]} and {TFMS[1]}")
            for k in diff[:20]:
                out.append(f"  - {k}: {a.get(k)} / {b.get(k)}")
        out.append("")

        header, base = load(kind, "Baseline", TFMS[0])
        h2, exp = load(kind, mode, TFMS[0])
        out.append(f"## {kind} ({TFMS[0]})\n\n`{header}`  \n`{h2}`\n")
        out.append("| class | area | location | strategy | input | baseline | experimental |")
        out.append("|---|---|---|---|---|---|---|")
        for key, after in exp.items():
            area, location, strategy, value = key
            base_key = (area, location, "moa" if strategy in ("A", "B") else strategy, value)
            before = base.get(base_key)
            cls = classify(before, after)
            summary[(kind, strategy, cls)] += 1
            if cls != "same":
                cell = lambda s: (s or "").replace("|", "\\|")
                out.append(f"| {cls} | {area} | {cell(location)} | {strategy} | `{cell(value)}` | {cell(before)} | {cell(after)} |")
        out.append("")

    out.insert(1, "## Summary\n\n| kind | strategy | class | count |\n|---|---|---|---|\n"
               + "\n".join(f"| {k} | {s} | {c} | {n} |" for (k, s, c), n in sorted(summary.items())) + "\n")
    (RESULTS / f"compat-{mode}.md").write_text("\n".join(out), encoding="utf-8")
    return summary


if __name__ == "__main__":
    for mode in sys.argv[1:] or ["BodyFix", "Generic", "Specialized"]:
        s = compare(mode)
        print(f"== {mode}")
        for (k, strat, c), n in sorted(s.items()):
            print(f"  {k:5} {strat:45} {c:22} {n}")
