"""Agreement for two pseudonymous reviewers of a single ordinal skill."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import random
import re

from analyze import weighted_kappa

EXPERT = re.compile(r"[A-Za-z0-9_-]{3,32}\Z")
DIGEST = re.compile(r"[0-9a-f]{64}\Z")


def measure(records, reviewers, skill, seed=202611, draws=2000):
    if len(set(reviewers)) != 2 or any(not EXPERT.fullmatch(name) for name in reviewers):
        raise ValueError("Two distinct reviewer aliases are required")
    if not 0 <= skill < 10:
        raise ValueError("Invalid skill")
    by_key = {}
    previous = set()
    excluded = Counter()
    for record_id, row in records:
        if not isinstance(row, dict) or row.get("expert") not in reviewers or type(row.get("skill")) is not int or row["skill"] != skill:
            excluded["other reviewer or skill"] += 1
            continue
        digest = row.get("source_sha256")
        if (row.get("instruction") != "expert-ordinal-1" or not isinstance(digest, str)
                or not DIGEST.fullmatch(digest) or row.get("attempt") != digest[:12]
                or type(row.get("rating")) is not int or not 0 <= row["rating"] <= 3
                or type(row.get("cannot_rate")) is not bool
                or type(row.get("possible_unblinding")) is not bool):
            excluded["missing or incompatible data"] += 1
            continue
        old = row.get("previous")
        key = (row["expert"], digest)
        by_key.setdefault(key, []).append((record_id, row))
        if isinstance(old, str) and old:
            previous.add((key, old))

    chosen = {}
    for key, rows in by_key.items():
        current = [row for record_id, row in rows if (key, record_id) not in previous]
        if len(current) != 1:
            excluded["ambiguous or duplicate rating"] += len(rows)
        elif current[0]["cannot_rate"] or current[0]["possible_unblinding"]:
            excluded["cannot rate or potentially unblinded"] += 1
        else:
            chosen[key] = current[0]["rating"]

    a, b = reviewers
    pairs = []
    for digest in sorted({digest for _, digest in chosen}):
        if (a, digest) in chosen and (b, digest) in chosen:
            pairs.append((chosen[a, digest], chosen[b, digest]))
        else:
            excluded["missing counterpart"] += 1
    matrix = [[pairs.count((a, b)) for b in range(4)] for a in range(4)]
    agreement = sum(x == y for x, y in pairs) / len(pairs) if pairs else None
    kappa = weighted_kappa([p[0] for p in pairs], [p[1] for p in pairs], 4)
    interval = None
    valid_draws = 0
    if len(pairs) >= 10 and kappa is not None:
        rng = random.Random(seed)
        values = []
        for _ in range(draws):
            sample = rng.choices(pairs, k=len(pairs))
            statistic = weighted_kappa([p[0] for p in sample], [p[1] for p in sample], 4)
            if statistic is not None:
                values.append(statistic)
        valid_draws = len(values)
        if valid_draws >= .95 * draws:
            values.sort()
            interval = [values[int(.025 * (valid_draws - 1))], values[int(.975 * (valid_draws - 1))]]
    matches = sum(x == y for x, y in pairs)
    return {"pairs": len(pairs), "reviewers_requested": len(reviewers), "matches": matches,
            "disagreements": len(pairs) - matches, "matrix": matrix,
            "exact_agreement": agreement, "weighted_kappa": kappa,
            "bootstrap_ci_95": interval, "bootstrap_valid_draws": valid_draws, "seed": seed,
            "icc": "NOT RUN (ordinal ratings)", "exclusions": dict(sorted(excluded.items()))}


def demo_records():
    for i in range(24):
        digest = hashlib.sha256(str(i).encode()).hexdigest()
        for who, rate in (("demo-a", i % 4), ("demo-b", (i + (i % 5 == 0)) % 4)):
            yield f"{who}-{i}", dict(expert=who, skill=0, rating=rate, attempt=digest[:12], source_sha256=digest,
                                    instruction="expert-ordinal-1", cannot_rate=False, possible_unblinding=False)


def read_records(folder):
    for path in sorted(folder.glob("*.json")):
        try:
            if path.stat().st_size > 16384:
                raise ValueError("oversize")
            yield path.stem, json.loads(path.read_text(encoding="utf-8-sig"))
        except (OSError, ValueError):
            yield path.stem, None


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    source = parser.add_mutually_exclusive_group(required=True)
    source.add_argument("--input", type=Path)
    source.add_argument("--demo", action="store_true")
    parser.add_argument("--reviewers", nargs=2)
    parser.add_argument("--skill", type=int, default=0)
    parser.add_argument("--seed", type=int, default=202611)
    args = parser.parse_args()
    if not args.demo and (not args.reviewers or not args.input.is_dir()):
        parser.error("Local analysis needs a review directory and two reviewer aliases")
    if args.demo and (args.reviewers or args.skill != 0):
        parser.error("Demo uses fixed synthetic aliases and skill 0")
    result = measure(demo_records() if args.demo else read_records(args.input),
                     args.reviewers or ("demo-a", "demo-b"), args.skill, args.seed)
    result["source"] = "synthetic" if args.demo else "local_unverified"
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
