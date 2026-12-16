import json
import subprocess
import sys
import tempfile
import unittest

from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch
from tools.resource_monitor import read_process

class ResourceIntegrationTests(unittest.TestCase):

    @patch("tools.resource_monitor.subprocess.run")
    def test_process_sample(self, run):
        run.return_value = SimpleNamespace(
            returncode=0, stdout="25.5 102400"
        )

        result = read_process(123)
        self.assertEqual(result["cpu_percent"], 25.5)
        self.assertEqual(result["rss_mib"], 100.0)

    @patch("tools.resource_monitor.subprocess.run")
    def test_missing_process(self, run):
        run.return_value = SimpleNamespace(
            returncode=1, stdout=""
        )

        with self.assertRaises(ProcessLookupError):
            read_process(123)

    def test_combined_dashboard(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            csv = root / "benchmarks.csv"
            session = root / "session.jsonl"
            output = root / "dashboard.html"

            csv.write_text(
                "milestone,status,fps,rendered_frames,resolution\n"
                "P4i,PASS,200,1000,1920x1080\n"
            )

            session.write_text(json.dumps({
                "cpu_percent": 25.5,
                "rss_mib": 512,
                "elapsed_s": 0
            }) + "\n")

            subprocess.run([
                sys.executable,
                "tools/unity_dashboard.py",
                str(csv), str(output), str(session)
            ], check=True, capture_output=True)

            page = output.read_text()
            self.assertIn("Resource monitoring", page)
            self.assertIn("25.5%", page)
            self.assertIn("512", page)

if __name__ == "__main__":
    unittest.main()
