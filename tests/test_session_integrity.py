import tempfile
import unittest
from pathlib import Path

from tools.session_manifest import describe_file
from tools.verify_session import verify

class SessionIntegrityTests(unittest.TestCase):

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = Path(self.tmp.name)
        self.file = self.root / "evidence.txt"
        self.file.write_text("Original evidence\n")
        self.manifest = {
            "artifacts": [describe_file(self.file)]
        }

    def tearDown(self):
        self.tmp.cleanup()

    def test_original(self):
        result = verify(self.manifest, self.root)
        self.assertEqual(result[0]["status"], "PASS")

    def test_modified(self):
        self.file.write_text("Modified evidence\n")
        result = verify(self.manifest, self.root)
        self.assertEqual(result[0]["status"], "FAIL")

    def test_missing(self):
        self.file.unlink()
        result = verify(self.manifest, self.root)
        self.assertEqual(result[0]["status"], "MISSING")

    def test_invalid_filename(self):
        self.manifest["artifacts"][0]["filename"] = "../outside.txt"
        with self.assertRaises(ValueError):
            verify(self.manifest, self.root)

if __name__ == "__main__":
    unittest.main()
