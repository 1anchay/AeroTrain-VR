"""Participant-level analysis. Python 3.10+ standard library."""
import argparse
import csv
import json
import math
import random
import re
import statistics as stats
from collections import Counter
from pathlib import Path
from statistics import NormalDist

FIELDS = {"participant", "condition", "synthetic", "eligible", "qa", "protocol",
          "configuration", "input_mode", "baseline_observed", "baseline_errors",
          "control_observed", "repeated_errors"}
ID = re.compile(r"[A-Za-z0-9_-]{1,80}\Z")


def load(path, protocol, demo):
    included = []
    excluded = []
    with path.open(encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream)
        if reader.fieldnames is None or set(reader.fieldnames) != FIELDS or len(reader.fieldnames) != len(FIELDS):
            raise ValueError("Unexpected columns. See docs/DATA_DICTIONARY.md.")
        rows = list(enumerate(reader, start=2))
    identifiers = Counter(r["participant"] for _, r in rows)
    for line, row in rows:
        try:
            if None in row or not all(isinstance(value, str) for value in row.values()):
                raise ValueError("missing/extra columns")
            if not ID.fullmatch(row["participant"]) or identifiers[row["participant"]] != 1:
                raise ValueError("invalid or duplicate participant")
            if any(row[key] not in {"0", "1"} for key in ("synthetic", "eligible", "qa")):
                raise ValueError("invalid flag")
            if row["qa"] == "1" or (row["synthetic"] == "1") != demo or (not demo and row["eligible"] != "1"):
                raise ValueError("QA, source or eligibility")
            if row["protocol"] != protocol or row["condition"] not in {"A", "B"} or row["input_mode"] not in {"desktop", "vr"} or not ID.fullmatch(row["configuration"]):
                raise ValueError("protocol or condition mismatch")
            n0, e0, n1, r1 = (int(row[key]) for key in ("baseline_observed", "baseline_errors", "control_observed", "repeated_errors"))
            if not 0 <= r1 <= n1 <= e0 <= n0:
                raise ValueError("invalid nested denominator")
            if not n0 or not n1:
                raise ValueError("no evaluable paired goals")
            included.append({"condition": row["condition"], "configuration": row["configuration"], "mode": row["input_mode"],
                             "baseline": e0 / n0, "repeat": r1 / n1})
        except (ValueError, TypeError) as error:
            excluded.append((line, str(error)))
    return included, excluded


def effect(a, b, seed):
    if min(len(a), len(b)) < 2:
        return None
    diff = stats.mean(b) - stats.mean(a)
    rng = random.Random(seed)
    draws = sorted(stats.mean(rng.choices(b, k=len(b))) - stats.mean(rng.choices(a, k=len(a))) for _ in range(5000))
    return {"B_minus_A": diff, "bootstrap_ci_95": [draws[125], draws[4874]], "bootstrap_replicates": len(draws)}


def power_assumption(effect_size, power, alpha, attrition):
    if not (effect_size > 0 and .5 < power < 1 and 0 < alpha < .5 and 0 <= attrition < 1):
        raise ValueError("Invalid power assumptions")
    z = NormalDist().inv_cdf
    return math.ceil(2 * ((z(1-alpha/2) + z(power)) / effect_size) ** 2 / (1-attrition))


def weighted_kappa(a, b, levels):
    if levels < 2 or len(a) != len(b) or len(a) < 2 or any(not 0 <= v < levels for v in [*a, *b]):
        return None
    rows, cols = Counter(a), Counter(b)
    n = len(a)
    observed = sum((x-y)**2 for x, y in zip(a, b)) / n
    expected = sum((x-y)**2 * rows[x] * cols[y] for x in rows for y in cols) / (n*n)
    return 1 - observed / expected if expected else None


def write_svg(path, groups):
    lines = ['<svg xmlns="http://www.w3.org/2000/svg" width="640" height="230" viewBox="0 0 640 230">',
             '<rect width="640" height="230" fill="white"/>',
             '<text x="30" y="25" font-size="16">Repeated-error fraction per participant</text>']
    for group_index, group in enumerate(sorted(groups)):
        data = groups[group]
        y = 81 + group_index * 62
        lines.append(f'<path d="M75 {y}h520" stroke="#667788"/>')
        lines.append(f'<text x="34" y="{y+4}">{group}</text>')
        for i, value in enumerate(sorted(data)):
            lines.append(f'<circle cx="{75+520*value:.2f}" cy="{y-4-(i%5)*6}" r="3" fill="#187992" fill-opacity=".72"/>')
    lines += ['<text x="75" y="193">0</text>', '<text x="590" y="193">1</text>', '</svg>']
    path.write_text("\n".join(lines), encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--protocol", required=True)
    parser.add_argument("--demo", action="store_true")
    parser.add_argument("--seed", type=int, default=202610)
    parser.add_argument("--effect-size", type=float)
    parser.add_argument("--power", type=float, default=.8)
    parser.add_argument("--alpha", type=float, default=.05)
    parser.add_argument("--attrition", type=float, default=.10)
    args = parser.parse_args()
    rows, excluded = load(args.input, args.protocol, args.demo)
    args.output.mkdir(parents=True, exist_ok=True)
    summaries = []
    for mode, config in sorted({(row["mode"], row["configuration"]) for row in rows}):
        stratum = [row for row in rows if row["mode"] == mode and row["configuration"] == config]
        groups = {g: [row["repeat"] for row in stratum if row["condition"] == g] for g in ("A", "B")}
        descriptions = {}
        for g, group in groups.items():
            baseline = [row["baseline"] for row in stratum if row["condition"] == g]
            descriptions[g] = {"n": len(group), "baseline_mean": stats.mean(baseline) if baseline else None,
                               "repeated_mean": stats.mean(group) if group else None,
                               "repeated_sd": stats.stdev(group) if len(group) > 1 else None}
        summaries.append({"mode": mode, "configuration": config, "conditions": descriptions,
                          "effect": effect(groups["A"], groups["B"], args.seed)})
        write_svg(args.output / f"distribution-{mode}-{config}.svg", groups)
    result = {"source": "synthetic" if args.demo else "declared-eligible", "protocol": args.protocol,
              "included": len(rows), "excluded": len(excluded), "strata": summaries}
    if args.effect_size is not None:
        result["power_assumptions"] = {"standardized_effect": args.effect_size, "alpha": args.alpha,
            "power": args.power, "attrition": args.attrition,
            "approximate_enrollment_per_arm": power_assumption(args.effect_size, args.power, args.alpha, args.attrition)}
    (args.output / "summary.json").write_text(json.dumps(result, indent=2, allow_nan=False), encoding="utf-8")
    with (args.output / "exclusions.csv").open("w", newline="", encoding="utf-8") as stream:
        writer = csv.writer(stream)
        writer.writerow(("line", "reason"))
        writer.writerows(excluded)
    with (args.output / "conditions.csv").open("w", newline="", encoding="utf-8") as stream:
        writer = csv.writer(stream)
        writer.writerow(("input_mode", "configuration", "condition", "n", "baseline_mean", "repeated_mean", "repeated_sd"))
        for item in summaries:
            for condition, row in item["conditions"].items():
                writer.writerow((item["mode"], item["configuration"], condition, *row.values()))


if __name__ == "__main__":
    main()
