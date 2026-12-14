"""Import a small north-up EPSG:4326 PixelIsArea DEM window, heights in metres."""
import argparse
import ast
import hashlib
import math
import subprocess
from pathlib import Path
from PIL import Image
from pyproj import Transformer


def check_tags(tags):
    keys = tags[34735]
    direct = {key: val for key, location, count, val in zip(keys[4::4],keys[5::4],keys[6::4],keys[7::4])
              if location == 0 and count == 1}
    if direct.get(2048) != 4326 or direct.get(1024) != 2 or direct.get(1025,1) != 1 or 34264 in tags:
        raise ValueError("Expected north-up geographic WGS84, PixelIsArea, without a transformation matrix")


def convert(source, output, size):
    if size < 3 or size > 64:
        raise ValueError("Choose a 3 to 64 pixel square")
    with Image.open(source) as im:
        tags = im.tag_v2
        check_tags(tags)
        if len(im.getbands()) != 1 or min(im.size) < size:
            raise ValueError("Expected one elevation band and a window that fits")
        sx, sy, _ = tags[33550]
        i,j,_,x,y,_ = tags[33922]
        if min(sx,sy) <= 0:
            raise ValueError("Invalid pixel scale")
        nd = float(tags[42113]) if 42113 in tags else None
        col0,row0 = (im.width-size)//2,(im.height-size)//2
        def center(col,row):
            return x+(col-i+0.5)*sx, y-(row-j+0.5)*sy
        lon,lat = center(col0,row0)
        zone = min(60,1+math.floor((lon+180)/6))
        crs = (32600 if lat>=0 else 32700)+zone
        transform = Transformer.from_crs(4326,crs,always_xy=True)
        inverse = Transformer.from_crs(crs,4326,always_xy=True)
        ox,oy = transform.transform(lon,lat,errcheck=True)
        pts,ids,faces = [],{},[]
        for r in range(row0,row0+size):
            for c in range(col0,col0+size):
                z=float(im.getpixel((c,r)))
                if not math.isfinite(z) or z==nd:
                    continue
                east,north=transform.transform(*center(c,r),errcheck=True)
                ids[c,r]=len(pts)
                pts.append((east-ox,north-oy,z))
        cells = ((c,r) for r in range(row0,row0+size-1) for c in range(col0,col0+size-1))
        for c,r in cells:
            for tri in [((c,r),(c,r+1),(c+1,r)),((c+1,r),(c,r+1),(c+1,r+1))]:
                if all(v in ids for v in tri):
                    faces.append(tuple(ids[v] for v in tri))
        if not faces:
            raise ValueError("No valid triangles in centre window")
        stage = f'''#usda 1.0
(
    defaultPrim = "Terrain"
    metersPerUnit = 1
    upAxis = "Z"
)
def Mesh "Terrain"
{{
    custom double3 sourceOrigin = ({ox}, {oy}, 0)
    custom string meshCRS = "EPSG:{crs}"
    point3f[] points = [{", ".join(map(str,pts))}]
    int[] faceVertexCounts = [{", ".join("3" for _ in faces)}]
    int[] faceVertexIndices = [{", ".join(str(v) for tri in faces for v in tri)}]
    uniform token subdivisionScheme = "none"
}}
'''
        with output.open("x") as out:
            out.write(stage)
        composed=subprocess.check_output(["usdcat","--flatten",str(output)],text=True)
        def attr(key):
            line=next(l for l in composed.splitlines() if l.partition(" = ")[0].split()[-1:]==[key])
            return ast.literal_eval(line.partition(" = ")[2])
        points=attr("points")
        ax,ay,_=attr("sourceOrigin")
        worst=0
        for (c,r),idx in ids.items():
            dx,dy,h=points[idx]
            lon,lat=inverse.transform(ax+dx,ay+dy,errcheck=True)
            # Independently map from geographic coordinates to fractional pixel indices.
            err=max(abs((lon-x)/sx+i-c-0.5),abs((y-lat)/sy+j-r-0.5))
            worst=max(err,worst)
            if err>1e-3 or abs(h-float(im.getpixel((c,r))))>1e-3:
                raise ValueError(f"Source pixel mismatch at {c},{r}")
        print(f"Verified {len(ids)} pixel centres and elevations; {len(faces)} triangles; {size*size-len(ids)} NoData cells")
        print(f"Mesh EPSG:{crs}; max centre error {worst:.8f} pixels; source NoData {nd}")
        print("Source SHA256",hashlib.sha256(source.read_bytes()).hexdigest())


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source",type=Path)
    parser.add_argument("output",type=Path)
    parser.add_argument("--size",type=int,default=9)
    a=parser.parse_args()
    convert(a.source,a.output,a.size)
