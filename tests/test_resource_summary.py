import unittest
from tools.resource_summary import summarize

class ResourceSummaryTests(unittest.TestCase):

    def test_summary(self):
        records = [
            {"elapsed_s": 0, "cpu_percent": 10, "rss_mib": 100},
            {"elapsed_s": 2, "cpu_percent": 30, "rss_mib": 120},
        ]

        result = summarize(records)

        self.assertEqual(result["samples"], 2)
        self.assertEqual(result["duration_s"], 2)
        self.assertEqual(result["cpu_mean_percent"], 20)
        self.assertEqual(result["cpu_peak_percent"], 30)
        self.assertEqual(result["ram_peak_mib"], 120)

    def test_empty(self):
        with self.assertRaises(ValueError):
            summarize([])

if __name__ == "__main__":
    unittest.main()
