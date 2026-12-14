"""Export the SPUAS single-mesh DEM stage to a metre-scale, Y-up OBJ."""
import argparse
import ast
import json
import math
import subprocess
from pathlib import Path


def field(text, name):
    for line in text.splitlines():
        key, sep, value = line.strip().partition(" = ")
        if sep and key.split()[-1] == name:
            return ast.literal_eval(value)
    raise ValueError(f"Missing USD field {name}")


def read_stage(path):
    text = subprocess.check_output(["usdcat", "--flatten", str(path)], text=True)
    if field(text, "metersPerUnit") != 1 or field(text, "upAxis") != "Z":
        raise ValueError("Expected the metre-scale Z-up SPUAS terrain export")
    points = field(text, "points")
    counts = field(text, "faceVertexCounts")
    indices = field(text, "faceVertexIndices")
    if not counts or any(n != 3 for n in counts) or len(indices) != len(counts)*3:
        raise ValueError("Expected a triangle mesh")
    if any(i < 0 or i >= len(points) for i in indices):
        raise ValueError("Face index outside the vertex array")
    faces = [tuple(indices[i:i+3]) for i in range(0,len(indices),3)]
    meta = dict(crs=field(text,"meshCRS"), origin=field(text,"sourceOrigin"),
                obj_axes=["east","up","south"], units="metres")
    return points, faces, meta


def encode(points, faces, meta):
    lines = ["# georeference " + json.dumps(meta), "o LuxembourgTerrain"]
    for east,north,height in points:
        lines.append(f"v {east} {height} {-north}")
    for a,b,c in faces:
        lines.append(f"f {a+1} {b+1} {c+1}")
    return "\n".join(lines)+"\n"


def verify(path, source_points, source_faces, meta):
    points, faces = [], []
    metadata = None
    for line in path.read_text().splitlines():
        if line.startswith("# georeference "):
            metadata = json.loads(line.removeprefix("# georeference "))
        if line.startswith("v "):
            x,y,z = map(float,line.split()[1:])
            points.append((x,-z,y))
        if line.startswith("f "):
            faces.append(tuple(int(v)-1 for v in line.split()[1:]))
    if metadata != json.loads(json.dumps(meta)) or faces != source_faces or len(points)!=len(source_points):
        raise ValueError("Georeference, connectivity or vertex count changed")
    max_error = max(math.dist(p,q) for p,q in zip(points,source_points))
    if not math.isfinite(max_error) or max_error > 1e-5:
        raise ValueError(f"Vertex round-trip error {max_error} m")
    for a,b,c in faces:
        p,q,r = points[a],points[b],points[c]
        if (q[0]-p[0])*(r[1]-p[1]) <= (q[1]-p[1])*(r[0]-p[0]):
            raise ValueError("Degenerate or downward-facing triangle")
    heights=[p[2] for p in points]
    print(f"PASS: {len(points)} vertices, {len(faces)} upward-facing triangles; "
          f"elevations {min(heights):g} to {max(heights):g} m; max vertex error {max_error:g} m")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("source", type=Path)
    cli.add_argument("obj", type=Path)
    cli.add_argument("--verify-only", action="store_true")
    args = cli.parse_args()
    points,faces,meta = read_stage(args.source)
    if not args.verify_only:
        with args.obj.open("x") as output:
            output.write(encode(points,faces,meta))
    verify(args.obj,points,faces,meta)
