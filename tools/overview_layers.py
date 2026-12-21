"""Cache historical NASA overview imagery for local Scenario builder grids."""
import hashlib
from pathlib import Path
from urllib.parse import urlencode
from urllib.request import urlopen
import struct
import tempfile
import sys
from PIL import Image
from io import BytesIO

ROOT=Path(__file__).resolve().parents[1]
LUX=Path("SPUAS-Terrain-Check/Assets/Editor/Luxembourg.asc.txt")
TERRA=Path("imagery/Luxembourg/Luxembourg-Terra-2022-07-19.png")
BASE="https://gibs.earthdata.nasa.gov/wms/epsg4326/best/wms.cgi"


def request_for(path):
    with path.open() as reader:
        h=dict(reader.readline().split() for _ in range(6))
    w,r=int(h["ncols"]),int(h["nrows"])
    west,south,step=map(float,(h["xllcorner"],h["yllcorner"],h["cellsize"]))
    if not (1<=w<=1024 and 1<=r<=1024 and step>0):
        raise ValueError("Grid dimensions outside preview limits")
    box=','.join(map(str,(west,south,west+w*step,south+r*step)))
    size=(2*w,2*r)
    params=dict(SERVICE="WMS",VERSION="1.1.1",REQUEST="GetMap",
                LAYERS="BlueMarble_ShadedRelief_Bathymetry",STYLES="",
                SRS="EPSG:4326",BBOX=box,WIDTH=size[0],HEIGHT=size[1],FORMAT="image/png")
    if path.name=="Hyderabad-Detail.asc":
        params.update(LAYERS="MODIS_Terra_CorrectedReflectance_TrueColor",TIME="2022-01-15")
    return BASE+"?"+urlencode(params,safe=",:/"),size


def verify(data,size,detail=False):
    if data[:8]!=b"\x89PNG\r\n\x1a\n" or struct.unpack(">II",data[16:24])!=size:
        raise ValueError("Expected a matching NASA PNG")
    with Image.open(BytesIO(data)) as image:
        image.verify()
    if not detail:
        return
    with Image.open(BytesIO(data)) as image:
        rgba=image.convert("RGBA")
        if rgba.getchannel("A").getextrema()[0]<255 or rgba.convert("L").getextrema()[0]==rgba.convert("L").getextrema()[1]:
            raise ValueError("Missing or blank satellite coverage")


def cache(root,path):
    digest=hashlib.sha256(path.read_bytes()).hexdigest()
    directory=root/"results"/"satellite"
    directory.mkdir(parents=True,exist_ok=True)
    dest=directory/(digest+".png")
    url,size=request_for(path)
    detail=path.name=="Hyderabad-Detail.asc"
    if path==root/LUX and (root/TERRA).is_file():
        data=(root/TERRA).read_bytes()
        if hashlib.sha256(data).hexdigest()!="1af59cfc658bb97b9cefce97bf25f51e16dd3ed51236143d4cb0cecdb6fe8ca0":
            raise ValueError("Unexpected Luxembourg imagery checksum")
        size=(760,720)
    else:
        if dest.exists():
            verify(dest.read_bytes(),size,detail)
            print("Cached:",path.name)
            return
        with urlopen(url,timeout=90) as response:
            data=response.read(24000000)
    verify(data,size,detail)
    with tempfile.NamedTemporaryFile(dir=directory,delete=False) as f:
        f.write(data)
    Path(f.name).replace(dest)
    print("Ready:",path.name,*size)


if __name__=="__main__":
    failures=[]
    for rel in [Path("results/Hyderabad-Detail.asc"),Path("results/India-Composite.asc"),LUX,Path("results/India.asc"),Path("results/Pakistan.asc")]:
        if not (ROOT/rel).is_file():
            continue
        try:
            cache(ROOT,ROOT/rel)
        except (OSError,ValueError,struct.error,SyntaxError) as exc:
            failures.append(rel.name)
            print(rel.name,exc)
    sys.exit(1 if failures else 0)
