import argparse
import datetime
import json
import subprocess
import time
from pathlib import Path

def read_process(pid):
    result = subprocess.run(
        ["ps", "-p", str(pid), "-o", "%cpu=", "-o", "rss="],
        capture_output=True,
        text=True
    )

    if result.returncode != 0 or not result.stdout.strip():
        raise ProcessLookupError(f"Process {pid} not available")

    cpu, rss = result.stdout.split()

    return {
        "cpu_percent": float(cpu),
        "rss_mib": round(int(rss) / 1024, 2)
    }

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--pid", type=int, required=True)
    parser.add_argument("--samples", type=int, default=10)
    parser.add_argument("--interval", type=float, default=1)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()

    if args.pid <= 0 or args.samples <= 0 or args.interval <= 0:
        parser.error("PID, samples and interval must be positive")

    start = time.monotonic()
    args.output.parent.mkdir(parents=True, exist_ok=True)

    with args.output.open("x") as f:
        for index in range(args.samples):
            record = {
                "pid": args.pid,
                "timestamp": datetime.datetime.now(
                    datetime.timezone.utc
                ).isoformat(),
                "elapsed_s": round(time.monotonic() - start, 3),
                **read_process(args.pid)
            }

            line = json.dumps(record)
            f.write(line + "\n")
            f.flush()
            print(line)

            if index + 1 < args.samples:
                time.sleep(args.interval)

if __name__ == "__main__":
    main()
