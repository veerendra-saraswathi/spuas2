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


@unittest.skipIf(np is None, "Imagery tests require Pillow")
class DetailImageTests(unittest.TestCase):
    def test_extent_and_source(self):
        from tools.overview_layers import request_for
        from urllib.parse import parse_qs, urlsplit
        with TemporaryDirectory() as tmp:
            path=Path(tmp)/"Hyderabad-Detail.asc"
            path.write_text("ncols 601\nnrows 601\nxllcorner 78.40347222222222\n"
                            "yllcorner 17.30152777777778\ncellsize 0.0002777777777777778\nNODATA_value -32768\n")
            url,size=request_for(path)
            q=parse_qs(urlsplit(url).query)
            self.assertEqual(size,(1202,1202))
            self.assertEqual(q["TIME"],["2022-01-15"])
            self.assertIn("MODIS_Terra",q["LAYERS"][0])
            np.testing.assert_allclose(list(map(float,q["BBOX"][0].split(","))),
                                       [78.40347222,17.30152778,78.57041667,17.46847222])
            other=path.rename(path.with_name("India.asc"))
            self.assertIn("BlueMarble",request_for(other)[0])

    def test_cache_validation(self):
        from tools.overview_layers import cache
        from unittest.mock import patch
        def png(colour):
            im=Image.new("RGBA",(4,4),"black")
            im.putpixel((1,2),colour)
            buf=io.BytesIO()
            im.save(buf,format="PNG")
            buf.seek(0)
            return buf
        with TemporaryDirectory() as tmp:
            root=Path(tmp)
            path=root/"Hyderabad-Detail.asc"
            path.write_text("ncols 2\nnrows 2\nxllcorner 78\nyllcorner 17\ncellsize 0.01\nNODATA_value -32768\n")
            with patch("tools.overview_layers.urlopen") as get:
                for colour in [(0,0,0,255),(255,255,255,0)]:
                    get.return_value=png(colour)
                    with self.assertRaises(ValueError):
                        cache(root,path)
                    self.assertFalse(list((root/"results/satellite").glob("*.png")))
                get.return_value=png((255,255,255,255))
                cache(root,path)
                cache(root,path)
                self.assertEqual(get.call_count,3)
