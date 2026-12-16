import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

from tools.session_manifest import describe_file
from tools.session_index import build_index

class SessionIndexTests(unittest.TestCase):

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = Path(self.tmp.name)
        self.evidence = self.root / "evidence.txt"
        self.evidence.write_text("Validation evidence")

        self.manifest = self.root / "session-test.json"
        self.manifest.write_text(json.dumps({
            "session_id": "TEST-001",
            "created_utc": "2026-12-16T12:00:00Z",
            "software": {"commit": "abc123"},
            "artifacts": [describe_file(self.evidence)]
        }))

    def tearDown(self):
        self.tmp.cleanup()

    def test_verified_session(self):
        records = build_index(self.root)
        self.assertEqual(len(records), 1)
        self.assertEqual(records[0]["status"], "PASS")

    def test_modified_evidence(self):
        self.evidence.write_text("Modified")
        records = build_index(self.root)
        self.assertEqual(records[0]["status"], "FAIL")

    def test_invalid_manifest(self):
        self.manifest.write_text("invalid JSON")
        records = build_index(self.root)
        self.assertEqual(records[0]["status"], "INVALID")

    def test_session_dashboard(self):
        csv = self.root / "benchmark.csv"
        csv.write_text(
            "milestone,status,fps,rendered_frames,resolution\n"
            "P4i,PASS,100,1000,1920x1080\n"
        )

        index = self.root / "index.json"
        index.write_text(json.dumps({
            "total_sessions": 1,
            "verified_sessions": 1,
            "sessions": build_index(self.root)
        }))

        output = self.root / "dashboard.html"

        subprocess.run([
            sys.executable,
            "tools/unity_dashboard.py",
            str(csv), str(output),
            "--sessions", str(index)
        ], check=True, capture_output=True)

        page = output.read_text()
        self.assertIn("Session registry", page)
        self.assertIn("TEST-001", page)
        self.assertIn("abc123", page)

if __name__ == "__main__":
    unittest.main()
