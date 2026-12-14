import ast
import re
from pathlib import Path
import tempfile
import unittest

from terrain import build


class GridTests(unittest.TestCase):
    def test_sample_geometry(self):
        source = Path(__file__).with_name("sample.xyz")
        text = build(source, "EPSG:32644")
        def attr(name):
            return ast.literal_eval(re.search(rf" {name} = (.*)", text)[1])
        points = attr("points")
        origin = attr("sourceOrigin")
        reconstructed = {(x+origin[0], y+origin[1], z+origin[2]) for x,y,z in points}
        expected = {tuple(map(float, line.split())) for line in source.read_text().splitlines() if not line.startswith("#")}
        self.assertEqual(reconstructed, expected)
        self.assertEqual(attr("faceVertexCounts"), [3]*8)
        indices = attr("faceVertexIndices")
        self.assertEqual(len(indices), 24)
        area = 0
        for offset in range(0,len(indices),3):
            a,b,c = (points[i] for i in indices[offset:offset+3])
            cross = (b[0]-a[0])*(c[1]-a[1]) - (c[0]-a[0])*(b[1]-a[1])
            self.assertGreater(cross,0)
            area += cross/2
        self.assertEqual(area,400)
        self.assertEqual(attr("sourceCRS"), "EPSG:32644")

    def test_bad_input(self):
        with tempfile.TemporaryDirectory() as folder:
            p = Path(folder)/"bad.xyz"
            for rows,reason in [("0 0 1\n0 0 2","duplicate"),("0 0 nan","nonfinite"),("0 0 0\n1 0 0\n0 1 0","complete")]:
                with self.subTest(reason=reason):
                    p.write_text(rows)
                    with self.assertRaisesRegex(ValueError,reason):
                        build(p,"EPSG:32644")


if __name__ == "__main__":
    unittest.main()
