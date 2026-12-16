import unittest
from tools.benchmark_compare import compare

KEY = ("P4i", "1920x1080")

def record(fps, status="PASS"):
    return {KEY: {"status": status, "fps": fps}}

class ComparisonTests(unittest.TestCase):

    def test_equal(self):
        result = compare(record(100), record(100))
        self.assertEqual(result[0]["change_percent"], 0)

    def test_arithmetic(self):
        result = compare(record(100), record(80))
        self.assertEqual(result[0]["change_percent"], -20)

    def test_failure(self):
        result = compare(record(100), record(0, "FAIL"))
        self.assertNotIn("change_percent", result[0])

    def test_unmatched(self):
        self.assertEqual(compare(record(100), {}), [])

    def test_missing_fps(self):
        result = compare(record(100), record(""))
        self.assertEqual(
            result[0]["comparison_status"], "UNAVAILABLE"
        )

if __name__ == "__main__":
    unittest.main()
