import math
import csv
import json
import sys
from pathlib import Path

def load_csv(path):
    with path.open(newline="") as f:
        records = {}

        for row in csv.DictReader(f):
            key = (row["milestone"], row["resolution"])

            if key in records:
                raise ValueError(f"Duplicate benchmark: {key}")

            records[key] = row

        return records

def compare(baseline, candidate):
    results = []

    for key in sorted(baseline.keys() & candidate.keys()):
        old = baseline[key]
        new = candidate[key]

        record = {
            "milestone": key[0],
            "resolution": key[1],
            "baseline_status": old["status"],
            "candidate_status": new["status"]
        }

        if old["status"] == new["status"] == "PASS":
            try:
                before = float(old["fps"])
                after = float(new["fps"])

                if not (math.isfinite(before) and math.isfinite(after)):
                    raise ValueError("Non-finite FPS")

                if before <= 0 or after < 0:
                    raise ValueError("Invalid FPS")

            except (ValueError, TypeError):
                record["comparison_status"] = "UNAVAILABLE"
                results.append(record)
                continue

            record.update({
                "baseline_fps": before,
                "candidate_fps": after,
                "fps_change": round(after - before, 2),
                "change_percent": (
                    round((after - before) / before * 100, 2)
                    if before > 0 else None
                )
            })

        results.append(record)

    return results

if __name__ == "__main__":
    baseline = load_csv(Path(sys.argv[1]))
    candidate = load_csv(Path(sys.argv[2]))

    print(json.dumps({
        "comparisons": compare(baseline, candidate),
        "baseline_only": sorted(baseline.keys() - candidate.keys()),
        "candidate_only": sorted(candidate.keys() - baseline.keys())
    }, indent=2))
