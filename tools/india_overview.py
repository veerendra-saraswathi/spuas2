"""Display-only country overview using DataMeet's India composite and WorldClim elevation."""
import io
import json
import sys
import urllib.request
import zipfile
from pathlib import Path
from PIL import Image
import numpy as np
from pakistan_terrain import write_grid

DEM = "https://geodata.ucdavis.edu/climate/worldclim/2_1/base/wc2.1_2.5m_elev.zip"
BORDER = "https://raw.githubusercontent.com/datameet/maps/master/Country/india-composite.geojson"
STEP=1/24
WEST,NORTH=67,39
WIDTH,HEIGHT=32*24,34*24


def read(url):
    print("Downloading",url,flush=True)
    with urllib.request.urlopen(url,timeout=120) as response:
        return response.read()


def polygons(item):
    kind=item["type"]
    if kind=="FeatureCollection":
        for feature in item["features"]:
            yield from polygons(feature)
    elif kind=="Feature":
        yield from polygons(item["geometry"])
    elif kind=="GeometryCollection":
        for geometry in item["geometries"]:
            yield from polygons(geometry)
    elif kind=="MultiPolygon":
        yield from item["coordinates"]
    elif kind=="Polygon":
        yield item["coordinates"]
    else:
        raise ValueError("Expected polygon outline")


def mask(data):
    # Even-odd scan lines sampled at raster cell centres, including interior holes.
    result=np.zeros((HEIGHT,WIDTH),bool)
    for poly in polygons(data):
        edges={}
        for ring in poly:
            x,y=ring[-1][:2]
            for pt in ring:
                u,v=pt[:2]
                if y!=v:
                    a,b=sorted(((NORTH-y)/STEP-.5,(NORTH-v)/STEP-.5))
                    for row in range(max(0,int(np.ceil(a))),min(HEIGHT,int(np.ceil(b)))):
                        lat=NORTH-(row+.5)*STEP
                        cross=x+(lat-y)*(u-x)/(v-y)
                        edges.setdefault(row,[]).append(int(np.ceil((cross-WEST)/STEP-.5)))
                x,y=u,v
        for row,cols in edges.items():
            cols.sort()
            if len(cols)%2:
                raise ValueError("Open outline")
            for a,b in zip(cols[::2],cols[1::2]):
                result[row,max(0,a):max(0,min(WIDTH,b))]=True
    return result


def crop(im):
    sx,sy,_=im.tag_v2[33550]
    i,j,_,x,y,_=im.tag_v2[33922]
    if not np.allclose([sx,sy],[STEP,STEP]) or len(im.getbands())!=1 or 34264 in im.tag_v2:
        raise ValueError("Expected north-up 2.5 arc-minute elevation TIFF")
    left,top=(WEST-x)/sx+i,(y-NORTH)/sy+j
    if not np.allclose([left,top],[round(left),round(top)],rtol=0,atol=.001):
        raise ValueError("Unaligned elevation grid")
    left,top=round(left),round(top)
    if left<0 or top<0 or left+WIDTH>im.width or top+HEIGHT>im.height:
        raise ValueError("Raster has insufficient coverage")
    return np.asarray(im.crop((left,top,left+WIDTH,top+HEIGHT)),dtype=float)


def validate(inside,values):
    keep=inside & np.isfinite(values) & (values>=-500) & (values<=9000)
    count=int(keep.sum())
    total=int(inside.sum())
    lat=NORTH-(np.arange(HEIGHT)+.5)*STEP
    north=lat>35.7
    expected=int(inside[north].sum())
    present=int(keep[north].sum())
    top=lat[keep.any(axis=1)].max() if count else float("nan")
    print(f"Elevation coverage: {count}/{total} ({count/max(total,1):.2%})")
    print(f"Beyond previous 35.7 N grid: {present}/{expected} | above 37 N: {keep[lat>37].sum()} | top cell: {top:.4f} N")
    errors=[]
    if count<140000: errors.append("fewer than 140000 valid cells")
    if count<.94*total: errors.append("overall coverage below 94%")
    if expected<100 or present<.94*expected: errors.append("insufficient northern coverage beyond 35.7 N")
    if count and top<36.9: errors.append("northern edge below 36.9 N")
    if errors:
        raise ValueError("; ".join(errors)+". Existing maps untouched.")
    return keep


def main():
    if len(sys.argv)==3:
        outline=json.loads(Path(sys.argv[1]).read_bytes())
        raw=Path(sys.argv[2]).read_bytes()
    else:
        cache=Path("results/india-inputs")
        cache.mkdir(parents=True,exist_ok=True)
        border=cache/"india-composite.geojson"
        archive=cache/"wc2.1_2.5m_elev.zip"
        if border.exists():
            outline=json.loads(border.read_bytes())
        else:
            try:
                blob=read(BORDER)
                outline=json.loads(blob)
            except (OSError,ValueError):
                blob=read("https://cdn.jsdelivr.net/gh/datameet/maps@master/Country/india-composite.geojson")
                outline=json.loads(blob)
            border.write_bytes(blob)
        if archive.exists() and zipfile.is_zipfile(archive):
            raw=archive.read_bytes()
        else:
            raw=read(DEM)
            if not zipfile.is_zipfile(io.BytesIO(raw)):
                raise ValueError("Expected WorldClim ZIP")
            archive.write_bytes(raw)
    inside=mask(outline)
    with zipfile.ZipFile(io.BytesIO(raw)) as z:
        name=next(n for n in z.namelist() if n.lower().endswith("elev.tif"))
        with Image.open(io.BytesIO(z.read(name))) as im:
            values=crop(im)
    keep=validate(inside,values)
    path=Path("results/India-Composite.asc")
    write_grid(path,(np.where(keep,np.rint(values),-32768),WEST,NORTH-HEIGHT*STEP,STEP))
    print("Valid cells:",keep.sum())


if __name__=="__main__":
    main()
