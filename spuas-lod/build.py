"""Build a zoom-dependent LOD viewer for the verified complete 9x9 DEM window."""
import argparse
import ast
import json
import math
import subprocess
from pathlib import Path


def attribute(stage, name):
    for line in stage.splitlines():
        left, sep, right = line.strip().partition(" = ")
        if sep and left.split()[-1] == name:
            return ast.literal_eval(right)
    raise ValueError(f"Missing {name}")


def level(points, stride):
    triangles = []
    for r in range(0, 8, stride):
        for c in range(0, 8, stride):
            a = r * 9 + c
            b, d = a + stride, a + 9 * stride
            triangles.extend([[a, d, b], [b, d, d + stride]])
    errors = []
    for r in range(9):
        for c in range(9):
            top = min(r // stride * stride, 8-stride)
            left = min(c // stride * stride, 8-stride)
            u, v = (c-left)/stride, (r-top)/stride
            a = top*9+left
            za, zb, zd, ze = [points[k][2] for k in (a,a+stride,a+9*stride,a+10*stride)]
            estimate = (1-u-v)*za+u*zb+v*zd if u+v<=1 else (1-v)*zb+(1-u)*zd+(u+v-1)*ze
            errors.append(estimate-points[r*9+c][2])
    return dict(stride=stride, triangles=triangles, maximum=max(map(abs, errors)),
                rms=math.sqrt(sum(e*e for e in errors)/len(errors)))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    stage = subprocess.check_output(["usdcat","--flatten",str(args.source)],text=True)
    pts = attribute(stage,"points")
    if len(pts)!=81:
        parser.error("Expected a complete 9x9 window")
    levels = [level(pts,s) for s in (1,2,4)]
    indices = [i for t in levels[0]["triangles"] for i in t]
    if attribute(stage,"faceVertexIndices")!=indices:
        parser.error("Input topology differs from the verified DEM grid")
    for lev in levels:
        print(f"stride {lev['stride']}: {len(lev['triangles'])} triangles, max {lev['maximum']:.2f} m, RMS {lev['rms']:.2f} m")
    template = Path(__file__).with_name("template.html").read_text()
    args.output.write_text(template.replace("__DATA__", json.dumps([pts,levels],allow_nan=False)))
