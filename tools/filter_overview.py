"""Create a reversible display mask for the country overview. Run from SPUAS2."""
import json
import re
import sys
import tempfile
import urllib.request
from pathlib import Path
import numpy as np

URL = 'https://www.geoboundaries.org/data/snapshots/1c423398df24ddf6e730b116567d2181c9782778d0459c3f3b76ca2f9f12b6bc/gbOpen/PAK/ADM1/geoBoundaries-PAK-ADM1.geojson'
API = "https://www.geoboundaries.org/api/current/gbOpen/PAK/ADM1/"
MIRROR = "https://raw.githubusercontent.com/wmgeolab/geoBoundaries/main/releaseData/gbOpen/PAK/ADM1/geoBoundaries-PAK-ADM1.geojson"


def fetch(url):
    with urllib.request.urlopen(url, timeout=25) as response:
        return json.load(response)


def boundaries():
    for url in (URL, API, MIRROR):
        try:
            data = fetch(url)
            if url == API:
                data = fetch(data["gjDownloadURL"])
            if data.get("features"):
                return data
        except (OSError, ValueError, KeyError) as error:
            print(error)
    raise SystemExit("Boundary download unavailable. No terrain changed.")


def ring_mask(ring, xs, ys):
    inside = np.zeros((len(ys), len(xs)), dtype=bool)
    x0, y0 = ring[-1][:2]
    for vertex in ring:
        x1, y1 = vertex[:2]
        rows = (ys > min(y0, y1)) & (ys <= max(y0, y1))
        if rows.any():
            crossing = x0 + (ys[rows] - y0) * (x1 - x0) / (y1 - y0)
            inside[rows] ^= xs[None, :] < crossing[:, None]
        x0, y0 = x1, y1
    return inside


def mask(data, xs, ys):
    keep = np.zeros((len(ys), len(xs)), dtype=bool)
    groups = set()
    for item in data["features"]:
        props = item["properties"]
        name = props["shapeName"]
        key = re.sub("[^a-z]", "", name.lower())
        group = next((s for s in ("punjab","sindh","balochistan","baluchistan","khyberpakhtunkhwa","islamabad")
                      if s in key), None)
        if group is None:
            print("Excluded:", name)
            continue
        groups.add(group)
        print("Retained:", name)
        geom = item["geometry"]
        if geom["type"] not in ("Polygon","MultiPolygon"):
            raise ValueError("Unsupported polygon geometry")
        polys = geom["coordinates"]
        if geom["type"] == "Polygon":
            polys = [polys]
        for polygon in polys:
            part = ring_mask(polygon[0], xs, ys)
            for hole in polygon[1:]:
                part &= ~ring_mask(hole, xs, ys)
            keep |= part
    if len(groups) != 5:
        raise ValueError("Could not identify all five regions. Original preserved.")
    return keep


def apply(path, data):
    original = path.with_name("Pakistan-original.asc")
    raw = (original if original.exists() else path).read_bytes()
    lines = raw.decode().splitlines()
    w,h,x,y,d,missing = [float(line.split()[1]) for line in lines[:6]]
    a = np.loadtxt(lines[6:])
    if a.shape != (h,w) or (w,h)!=(416,332):
        raise ValueError("Expected the 416 × 332 overview.")
    inside = mask(data,x+(np.arange(w)+.5)*d,y+(h-np.arange(h)-.5)*d)
    valid = a != missing
    a[~inside] = missing
    n = int((a!=missing).sum())
    if not 0.75*valid.sum() < n < valid.sum():
        raise ValueError("Unexpected mask coverage. Original preserved.")
    if not original.exists():
        with original.open("xb") as out:
            out.write(raw)
    elif path.read_bytes()!=raw:
        previous = np.loadtxt(path,skiprows=6)
        if not np.array_equal(previous,a):
            raise ValueError("Terrain differs from the backup and masked result. Stopped.")
    with tempfile.NamedTemporaryFile('w',dir=path.parent,delete=False) as out:
        out.write("\n".join(lines[:6])+"\n")
        np.savetxt(out,a,fmt="%.12g")
    Path(out.name).replace(path)
    print("Updated",path,"| retained",n,"| removed",int(valid.sum())-n,"| backup",original)


if __name__ == "__main__":
    apply(Path("results/Pakistan.asc"), json.loads(Path(sys.argv[1]).read_bytes()) if len(sys.argv)>1 else boundaries())
