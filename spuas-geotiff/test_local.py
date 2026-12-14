from pathlib import Path
from tempfile import TemporaryDirectory
from PIL import Image,TiffImagePlugin
from dem_window import convert

with TemporaryDirectory() as name:
    root=Path(name)
    im=Image.new("I",(5,5))
    im.putdata([100+i if i!=12 else -9999 for i in range(25)])
    tags=TiffImagePlugin.ImageFileDirectory_v2()
    for k,v,t in [(33550,(0.001,0.001,0.),12),(33922,(0.,0.,0.,6.,50.,0.),12),(34735,(1,1,0,3,1024,0,1,2,1025,0,1,1,2048,0,1,4326),3),(42113,"-9999",2)]:
        tags.tagtype[k]=t
        tags[k]=v
    im.save(root/"fixture.tif",tiffinfo=tags)
    convert(root/"fixture.tif",root/"fixture.usda",5)
    import ast
    def attr(key):
        return ast.literal_eval(next(l.split(" = ")[1] for l in (root/"fixture.usda").read_text().splitlines() if l.partition(" = ")[0].split()[-1:]==[key]))
    assert len(attr("points"))==24 and len(attr("faceVertexCounts"))==26
