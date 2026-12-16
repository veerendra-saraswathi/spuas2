import json
import statistics
import sys
from pathlib import Path

def summarize(records):
    if not records:
        raise ValueError("No resource samples")

    cpu = [r["cpu_percent"] for r in records]
    ram = [r["rss_mib"] for r in records]
    elapsed = [r["elapsed_s"] for r in records]

    return {
        "samples": len(records),
        "duration_s": round(max(elapsed) - min(elapsed), 2),
        "cpu_mean_percent": round(statistics.mean(cpu), 2),
        "cpu_peak_percent": max(cpu),
        "ram_mean_mib": round(statistics.mean(ram), 2),
        "ram_peak_mib": max(ram)
    }

if __name__ == "__main__":
    path = Path(sys.argv[1])

    records = [
        json.loads(line)
        for line in path.read_text().splitlines()
        if line.strip()
    ]

    print(json.dumps(summarize(records), indent=2))
