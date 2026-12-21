"""Create a reversible display mask for the country overview. Run from SPUAS2."""
import json
import re
import sys
import tempfile
import urllib.request
from pathlib import Path
import numpy as np

MEDIA = "https://media.githubusercontent.com/media/wmgeolab/geoBoundaries/main/releaseData/gbOpen/PAK/ADM1/geoBoundaries-PAK-ADM1.geojson"
EARTH = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/ne_10m_admin_1_states_provinces.geojson"
CDN = "https://cdn.jsdelivr.net/gh/wmgeolab/geoBoundaries@main/releaseData/gbOpen/PAK/ADM1/geoBoundaries-PAK-ADM1.geojson"


def fetch(url):
    request = urllib.request.Request(url, headers={"User-Agent":"SPUAS2-Terrain/1.1", "Accept":"application/geo+json,application/json,*/*"})
    with urllib.request.urlopen(request, timeout=60) as response:
        raw = response.read(55000001)
    if len(raw)>55000000:
        raise ValueError("Boundary file exceeds 55 MB")
    if raw.lstrip().startswith(b"version https://git-lfs"):
        raise ValueError("Git LFS pointer instead of polygons")
    if not raw.lstrip().startswith(b"{"):
        raise ValueError("Server returned non-JSON content")
    return json.loads(raw)


def prepare(data):
    features=[]
    for item in data["features"]:
        props=item["properties"]
        country=props.get("shapeGroup") or props.get("adm0_a3") or props.get("ADM0_A3")
        if country != "PAK":
            continue
        name=props.get("shapeName") or props.get("name_en") or props.get("name") or props.get("NAME")
        if not name:
            raise ValueError("Missing province name")
        features.append({"properties":{"shapeName":name},"geometry":item["geometry"]})
    if not features:
        raise ValueError("Missing Pakistan province data")
    return {"features":features}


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
        if key in ("northwestfrontierprovince","nwfp","khyberpakhtoonkhwa"):
            group="khyberpakhtunkhwa"
        if key in ("federallyadministeredtribalareas","fata","federaladministeredtribalareas"):
            group="former-fata"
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
    if len(groups - {"former-fata"}) != 5:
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


def main():
    path=Path("results/Pakistan.asc")
    if not path.is_file():
        raise SystemExit("Run from the SPUAS2 directory containing results/Pakistan.asc")
    if len(sys.argv)>1:
        apply(path,prepare(json.loads(Path(sys.argv[1]).read_bytes())))
        return
    for url in (MEDIA,EARTH,CDN):
        print("Trying",url,flush=True)
        try:
            data=prepare(fetch(url))
        except (OSError,ValueError,KeyError,TypeError) as exc:
            print("Download failed:",exc)
            continue
        try:
            apply(path,data)
        except (ValueError,KeyError,TypeError) as exc:
            print("Mask rejected:",exc)
            continue
        return
    raise SystemExit("No usable boundaries found. Terrain unchanged.")


if __name__=="__main__":
    main()
