import csv
import argparse
import json
import re
from pathlib import Path

def parse_log(text):
    records = []

    for line in text.splitlines():
        match = re.search(
            r"SPUAS (P4[a-z]) \| (PASS|FAIL|INCOMPLETE) \|",
            line
        )
        if not match:
            continue

        fps = re.search(r"([\d.]+) FPS", line)
        frames = re.search(r"(\d+) [\w-]+ frames", line)
        resolution = re.search(r"(\d+x\d+)", line)

        wall = re.search(r"\| wall (\d+(?:\.\d+)?) s(?:\s*\||\s*$)", line)
        seconds = float(wall[1]) if wall else None
        timing = "unverified"
        calculated = None
        if "| wall " in line:
            timing = "invalid"
            if seconds and frames and fps and int(frames[1]) > 0:
                calculated = int(frames[1]) / seconds
                # Unity reports one decimal place.
                timing = "consistent" if abs(calculated - float(fps[1])) <= 0.050001 else "mismatch"

        records.append({
            "milestone": match.group(1),
            "status": match.group(2),
            "fps": float(fps.group(1)) if fps else None,
            "rendered_frames": int(frames.group(1)) if frames else None,
            "resolution": resolution.group(1) if resolution else None,
            "wall_seconds": seconds,
            "calculated_fps": round(calculated, 3) if calculated is not None else None,
            "timing": timing
        })

    return records

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("log", type=Path)
    parser.add_argument("--csv", type=Path)
    args = parser.parse_args()

    records = parse_log(args.log.read_text(errors="replace"))

    print(json.dumps({
        "source": args.log.name,
        "total_records": len(records),
        "benchmarks": records
    }, indent=2))

    if args.csv:
        with args.csv.open("w", newline="") as f:
            writer = csv.DictWriter(f, lineterminator="\n", fieldnames=[
                "milestone", "status", "fps",
                "rendered_frames", "resolution", "wall_seconds", "calculated_fps", "timing"
            ])
            writer.writeheader()
            writer.writerows(records)

    if any(r["timing"] in ("invalid", "mismatch") for r in records):
        raise SystemExit(2)
    raise SystemExit(0 if records else 1)
