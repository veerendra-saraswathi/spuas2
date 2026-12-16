import tempfile
import unittest
from pathlib import Path
from tools.check_recording import HEADER, check


class RecordingTests(unittest.TestCase):
    def test_sample(self):
        self.assertEqual(check(Path(__file__).resolve().parents[1] / "examples/p4o-demo.csv"), (101, 2))

    def reject(self, rows):
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "test.csv"
            path.write_text(HEADER + "\n" + rows)
            with self.assertRaises(ValueError):
                check(path)

    def test_missing_object(self):
        self.reject("0,1,0,0,0,0,0,0,1\n0,2,0,0,0,0,0,0,1\n1,1,0,0,0,0,0,0,1")

    def test_invalid_rotation(self):
        self.reject("0,1,0,0,0,0,0,0,0")

    def test_time_order(self):
        self.reject("1,1,0,0,0,0,0,0,1\n0,1,0,0,0,0,0,0,1")

    def test_nonfinite(self):
        self.reject("0,1,nan,0,0,0,0,0,1")
