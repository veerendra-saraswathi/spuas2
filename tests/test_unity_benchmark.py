import unittest
from tools.unity_benchmark import parse_log

class BenchmarkTests(unittest.TestCase):

    def test_pass(self):
        records = parse_log(
            "SPUAS P4h | PASS | 11131 three-camera frames "
            "| 376.9 FPS | 1920x1080"
        )
        self.assertEqual(len(records), 1)
        self.assertEqual(records[0]["status"], "PASS")
        self.assertEqual(records[0]["fps"], 376.9)
        self.assertEqual(records[0]["rendered_frames"], 11131)

    def test_wall_clock(self):
        line = "SPUAS P4i | PASS | 9022 five-camera frames | 305.5 FPS | 1920x1080"
        self.assertEqual(parse_log(line)[0]["timing"], "unverified")
        record = parse_log(line + " | wall 29.530000000 s")[0]
        self.assertEqual(record["timing"], "consistent")
        self.assertEqual(record["calculated_fps"], round(9022 / 29.53, 3))
        self.assertEqual(parse_log(line + " | wall 30 s")[0]["timing"], "mismatch")
        for value in ("0", "-1", "unknown"):
            self.assertEqual(parse_log(line + f" | wall {value} s")[0]["timing"], "invalid")

    def test_failure(self):
        records = parse_log("SPUAS P4i | FAIL | test error")
        self.assertEqual(records[0]["status"], "FAIL")

    def test_empty(self):
        self.assertEqual(parse_log("Unrelated Unity log"), [])

if __name__ == "__main__":
    unittest.main()
