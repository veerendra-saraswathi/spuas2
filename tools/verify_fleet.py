"""Check the stock four-F450 run against the live sample digest in Unity's log."""
import argparse
import csv
import hashlib
import json
import math
from pathlib import Path
import re
import struct

FIELDS = "time_s vehicle x_m y_m z_m qx qy qz qw v_east_mps v_up_mps v_north_mps speed_mps battery_est_pct nearest_view_m agl_m map_clearance_m altimeter_local_m".split()


def check(condition, detail):
    if not condition:
        raise ValueError(detail)


def verify(folder, log):
    folder = Path(folder).resolve()
    matches = re.findall(r"^SPUAS export \| 5904 rows \| ([a-f0-9]{64}) \| (.+)$",
                         Path(log).read_text(errors="replace"), re.MULTILINE)
    digests = {d for d, path in matches if Path(path.strip()).name == folder.name}
    check(len(digests) == 1, "Missing or conflicting Unity digest for this run")
    data = json.loads((folder / "telemetry.json").read_text())
    check(data["schema"] == "spuas.fleet.v1", "Wrong schema")
    samples = data["samples"]
    check(len(samples) == 5904, "Incomplete JSON")
    sha = hashlib.sha256()
    group = []
    with (folder / "telemetry.csv").open(newline="") as stream:
        rows = csv.reader(stream)
        check(next(rows, []) == FIELDS, "Wrong CSV header")
        for i, (row, sample) in enumerate(zip(rows, samples, strict=True)):
            check(set(sample) == set(FIELDS), f"Wrong JSON fields at {i}")
            values = [float(x) for x in row]
            check(all(type(x) in (int, float) for x in sample.values()) and
                  values == [sample[k] for k in FIELDS] and all(map(math.isfinite, values)),
                  f"Invalid or mismatched row {i}")
            sha.update(struct.pack("<18d", *values))
            t, vehicle = values[:2]
            check(vehicle == i % 4 + 1 and abs(t - (25 + i//4)/50) < 2e-6, f"Clock or ID at {i}")
            check(abs(math.hypot(*values[5:9])-1) < 1e-5, f"Orientation at {i}")
            check(abs(math.hypot(*values[9:12])-values[12]) < 1e-5, f"Speed at {i}")
            check(abs(100-(36+6*(vehicle-1))*t/360-values[13]) < 2e-5, f"Charge at {i}")
            check(values[3] == values[17], f"Local altitude at {i}")
            group.append(values)
            if len(group) == 4:
                for a in group:
                    distance = min(math.dist(a[2:5], b[2:5]) for b in group if a is not b)
                    check(abs(distance-a[14]) < 2e-5, f"Distance at {i}")
                group.clear()
    check(sha.hexdigest() in digests, "Live sample digest mismatch")
    return sha.hexdigest()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--log", type=Path, default=Path("SPUAS-Terrain-Check/Logs/Editor.log"))
    args = parser.parse_args()
    print("PASS 5904 rows, 1476 timestamps, CSV/JSON/live SHA-256", verify(args.folder, args.log))
