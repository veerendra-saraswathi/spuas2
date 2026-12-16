"""Check an SPUAS scene recording without launching Unity."""
import argparse
import csv
import math
from pathlib import Path

HEADER = "elapsed_s,object_id,x,y,z,qx,qy,qz,qw"


def check(path):
    previous = None
    frames = count = 0
    expected = None
    with Path(path).open(encoding="utf-8-sig", newline="") as stream:
        rows = csv.reader(stream)
        if next(rows, []) != HEADER.split(","):
            raise ValueError("Unexpected header")
        for line, row in enumerate(rows, 2):
            if len(row) != 9:
                raise ValueError(f"Line {line}: expected nine fields")
            values = list(map(float, row))
            if not all(map(math.isfinite, values)):
                raise ValueError(f"Line {line}: nonfinite value")
            t = values[0]
            if t != previous:
                if t < 0 or (previous is not None and t < previous):
                    raise ValueError(f"Line {line}: time decreased")
                if frames == 1:
                    expected = count
                if expected is not None and count != expected:
                    raise ValueError(f"Line {line}: object count changed")
                previous = t
                frames += 1
                count = 0
            count += 1
            if int(row[1]) != count:
                raise ValueError(f"Line {line}: invalid object order")
            if abs(sum(q*q for q in values[5:]) - 1) > 0.002:
                raise ValueError(f"Line {line}: invalid rotation")
    if not frames or (expected is not None and count != expected):
        raise ValueError("Missing or incomplete frame")
    return frames, count


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("path")
    args = parser.parse_args()
    try:
        frames, count = check(args.path)
    except (ValueError, OSError, csv.Error) as error:
        parser.error(str(error))
    print(f"PASS: {frames} frames, {count} objects per frame")
