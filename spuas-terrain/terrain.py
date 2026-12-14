"""Import a complete rectilinear XYZ grid with projected metre coordinates."""
import argparse
import json
import math
from pathlib import Path


def build(source, crs):
    samples = {}
    for number, line in enumerate(source.read_text().splitlines(), 1):
        fields = line.partition("#")[0].split()
        if not fields:
            continue
        if len(fields) != 3:
            raise ValueError(f"line {number}: expected three whitespace-separated numbers")
        x, y, z = map(float, fields)
        if not all(map(math.isfinite, (x, y, z))):
            raise ValueError(f"line {number}: nonfinite coordinate")
        if (x, y) in samples:
            raise ValueError(f"line {number}: duplicate XY coordinate")
        samples[x, y] = z
    xs = sorted({x for x, y in samples})
    ys = sorted({y for x, y in samples})
    if min(len(xs), len(ys)) < 2 or len(samples) != len(xs) * len(ys):
        raise ValueError("expected a complete rectilinear grid with at least two rows and columns")
    points = [(x-xs[0], y-ys[0], samples[x, y]) for y in ys for x in xs]
    width = len(xs)
    faces = []
    for j in range(len(ys)-1):
        for i in range(width-1):
            a = j*width+i
            faces.extend([(a, a+1, a+width+1), (a, a+width+1, a+width)])
    return f'''#usda 1.0
(
    defaultPrim = "Terrain"
    upAxis = "Z"
    metersPerUnit = 1
)
def Mesh "Terrain"
{{
    custom string sourceCRS = {json.dumps(crs)}
    custom double3 sourceOrigin = ({xs[0]}, {ys[0]}, 0)
    point3f[] points = [{", ".join(map(str, points))}]
    int[] faceVertexCounts = [{", ".join("3" for face in faces)}]
    int[] faceVertexIndices = [{", ".join(str(v) for face in faces for v in face)}]
    uniform token subdivisionScheme = "none"
}}
'''


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--crs", required=True, help="source projected CRS identifier; coordinates must be metres")
    args = parser.parse_args()
    try:
        stage = build(args.source, args.crs)
        with args.output.open("x") as out:
            out.write(stage)
    except (ValueError, OSError) as exc:
        parser.exit(1, f"{exc}\n")
    print(f"Wrote {args.output}")
