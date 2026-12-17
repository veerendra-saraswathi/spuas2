import csv
import json
from pathlib import Path
import tempfile
import unittest

from tools.verify_fleet import FIELDS, verify


class FleetVerification(unittest.TestCase):
    def test_corruption(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp) / "fleet-example"
            folder.mkdir()
            log = folder / "Editor.log"
            log.write_text(f"SPUAS export | 5904 rows | {'0'*64} | {folder}\n")
            samples = []
            for i in range(5904):
                t, j = (25+i//4)/50, i%4
                row = [t, j+1, j, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0,
                       100-(36+6*j)*t/360, 1, 0, 0, 0]
                samples.append(dict(zip(FIELDS, row, strict=True)))
            with (folder / "telemetry.csv").open("w", newline="") as stream:
                writer = csv.DictWriter(stream, FIELDS)
                writer.writeheader()
                writer.writerows(samples)

            def write_json():
                (folder / "telemetry.json").write_text(json.dumps(
                    {"schema": "spuas.fleet.v1", "samples": samples}))

            write_json()
            with self.assertRaisesRegex(ValueError, "digest mismatch"):
                verify(folder, log)
            samples[0]["speed_mps"] = 8
            write_json()
            with self.assertRaisesRegex(ValueError, "mismatched row"):
                verify(folder, log)
            samples.pop()
            write_json()
            with self.assertRaisesRegex(ValueError, "Incomplete JSON"):
                verify(folder, log)
