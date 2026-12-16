import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

class ComparisonDashboardTests(unittest.TestCase):

    def test_visualization(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)

            csv = root / "benchmark.csv"
            csv.write_text(
                "milestone,status,fps,rendered_frames,resolution\n"
                "P4i,PASS,100,1000,1920x1080\n"
            )

            comparison = root / "comparison.json"
            comparison.write_text(json.dumps({
                "comparisons": [{
                    "milestone": "P4i",
                    "resolution": "1920x1080",
                    "baseline_fps": 100,
                    "candidate_fps": 100,
                    "change_percent": 0.0
                }]
            }))

            output = root / "dashboard.html"

            subprocess.run([
                sys.executable,
                "tools/unity_dashboard.py",
                str(csv), str(output),
                "--comparison", str(comparison)
            ], check=True, capture_output=True)

            page = output.read_text()
            self.assertIn("Benchmark comparison", page)
            self.assertIn("Baseline FPS", page)
            self.assertIn("Candidate FPS", page)
            self.assertIn("+0.00%", page)

if __name__ == "__main__":
    unittest.main()
