"""Prepare a coarse Pakistan terrain overview for Unity, without changing saved layouts."""
import argparse
import io
import math
from pathlib import Path
import tempfile
import urllib.request
import zipfile
import numpy as np
from PIL import Image

URL = "https://geodata.ucdavis.edu/geodata/elv/PAK_elv_msk.zip"


def grid(blob, country="PAK"):
    if blob.startswith(b"PK"):
        with zipfile.ZipFile(io.BytesIO(blob)) as z:
            files = [f for f in z.infolist() if f.filename.lower().endswith(".tif")]
            if len(files) != 1 or files[0].file_size > 64000000:
                raise ValueError("Expected one country elevation TIFF")
            blob = z.read(files[0])
    with Image.open(io.BytesIO(blob)) as im:
        tags = im.tag_v2
        sx, sy, _ = tags[33550]
        i, j, _, x, y, _ = tags[33922]
        keys = tags[34735]
        codes = {k:v for k,l,n,v in zip(keys[4::4],keys[5::4],keys[6::4],keys[7::4]) if l==0 and n==1}
        if codes.get(2048)!=4326 or codes.get(1025,1)!=1 or 34264 in tags or sx<=0 or not math.isclose(sx,sy,rel_tol=1e-6):
            raise ValueError("Expected a north-up WGS84 pixel-area DEM with square cells")
        west, north = x-i*sx, y+j*sy
        if country=="IND":
            if not (66<west<71 and 34<north<40 and 95<west+sx*im.width<100 and 5<north-sy*im.height<10):
                raise ValueError("Expected country-wide India coverage")
        elif country!="PAK" or not (59<west<63 and 36<north<39 and 74<west+sx*im.width<80 and 22<north-sy*im.height<26):
            raise ValueError("Expected country-wide Pakistan coverage")
        if im.width*im.height>16000000 or len(im.getbands())!=1:
            raise ValueError("Expected one coarse elevation band")
        a=np.array(im,dtype=float)
        if 42113 in tags:
            a[a==float(tags[42113])]=np.nan
    a[(a<-500)|(a>9000)]=np.nan
    stride=math.ceil(max(a.shape)/512)
    h,w=[math.ceil(n/stride) for n in a.shape]
    padded=np.full((h*stride,w*stride),np.nan)
    padded[:a.shape[0],:a.shape[1]]=a
    blocks=padded.reshape(h,stride,w,stride)
    count=np.isfinite(blocks).sum(axis=(1,3))
    means=np.nansum(blocks,axis=(1,3))/np.maximum(1,count)
    if (count>0).sum()<100:
        raise ValueError("Too few valid cells")
    step=stride*sx
    return np.where(count, np.rint(means), -32768),west,north-h*step,step


def write_grid(path, result):
    rows,x,y,step=result
    h,w=rows.shape
    path.parent.mkdir(exist_ok=True)
    with tempfile.NamedTemporaryFile(mode="w",dir=path.parent,delete=False) as f:
        f.write(f"ncols {w}\nnrows {h}\nxllcorner {x}\nyllcorner {y}\ncellsize {step}\nNODATA_value -32768\n")
        np.savetxt(f,rows,fmt="%d")
    Path(f.name).replace(path)
    print(path.stem,"terrain ready:",path.resolve(),w,h)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source",nargs="?",type=Path,help="Local masked Pakistan GeoTIFF or ZIP")
    args=parser.parse_args()
    if args.source:
        data=args.source.read_bytes()
    else:
        with urllib.request.urlopen(URL,timeout=60) as f:
            data=f.read(64000001)
    write_grid(Path("results/Pakistan.asc"), grid(data))


if __name__=="__main__":
    main()
