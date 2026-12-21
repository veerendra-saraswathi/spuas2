import io
import unittest
import zipfile
from pathlib import Path
from tempfile import TemporaryDirectory

try:
    import numpy as np
    from PIL import Image, TiffImagePlugin
    from tools.pakistan_terrain import grid, write_grid
except ImportError:
    np = None


@unittest.skipIf(np is None, "Terrain tests require Pillow and NumPy")
class RegionTests(unittest.TestCase):
    def fixture(self, west, north, width, height):
        tags = TiffImagePlugin.ImageFileDirectory_v2()
        for key,value,kind in [(33550,(.05,.05,0.),12),(33922,(0.,0.,0.,west,north,0.),12),
                               (34735,(1,1,0,1,2048,0,1,4326),3)]:
            tags.tagtype[key]=kind
            tags[key]=value
        im=Image.new("I",(width,height),123)
        im.paste(-32768,(0,0,8,8))
        buf=io.BytesIO()
        im.save(buf, format="TIFF", tiffinfo=tags)
        return buf.getvalue()

    def test_india_zip_and_preservation(self):
        blob=io.BytesIO()
        with zipfile.ZipFile(blob,"w") as archive:
            archive.writestr("IND_elv_msk.tif",self.fixture(68,37,600,600))
        rows,x,y,step=grid(blob.getvalue(),"IND")
        self.assertEqual((rows.shape,x,y,step),((300,300),68,7,.1))
        self.assertEqual(rows[0,0],-32768)
        self.assertEqual(rows[-1,-1],123)
        with TemporaryDirectory() as tmp:
            root=Path(tmp)
            (root/"Pakistan.asc").write_bytes(b"existing")
            write_grid(root/"India.asc",(rows,x,y,step))
            self.assertEqual((root/"Pakistan.asc").read_bytes(),b"existing")
            np.testing.assert_array_equal(rows,np.loadtxt(root/"India.asc",skiprows=6))

    def test_wrong_country(self):
        with self.assertRaises(ValueError):
            grid(self.fixture(61,37,320,260),"IND")

    def test_legacy_source(self):
        rows,x,y,step=grid(self.fixture(61,37,320,260))
        self.assertEqual((rows.shape,x,y,step),((260,320),61,24,.05))
