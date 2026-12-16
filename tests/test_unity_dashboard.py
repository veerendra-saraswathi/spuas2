import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

class DashboardTests(unittest.TestCase):

    def test_dashboard_generation(self):
        with tempfile.TemporaryDirectory() as tmp:
            source = Path(tmp) / "input.csv"
            output = Path(tmp) / "dashboard.html"

            source.write_text(
                "milestone,status,fps,rendered_frames,resolution\n"
                "P4h,PASS,376.9,11131,1920x1080\n"
            )

            subprocess.run([
                sys.executable,
                "tools/unity_dashboard.py",
                str(source),
                str(output)
            ], check=True, capture_output=True)

            page = output.read_text()

            self.assertIn("SPUAS2", page)
            self.assertIn("376.9", page)
            self.assertIn("1920x1080", page)
            self.assertIn("PASS", page)

if __name__ == "__main__":
    unittest.main()
