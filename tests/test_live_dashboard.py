import tempfile
import unittest
from pathlib import Path
from tools.live_dashboard import Monitor


class MonitorTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.m = Monitor(42, Path(tmp.name), lambda pid: dict(cpu_percent=110, rss_mib=40))
        self.addCleanup(self.m.stop)

    def test_replay(self):
        self.m.start()
        self.m.start()
        self.m.stop()
        self.assertEqual(len(self.m.replay(self.m.name)), 1)
        self.assertEqual(self.m.snapshot()["history"], [self.m.name])

    def test_process_exit(self):
        def gone(pid):
            raise ProcessLookupError("Process exited")
        self.m.reader = gone
        self.m.start()
        self.assertFalse(self.m.snapshot()["active"])
        self.assertIn("exited", self.m.error)

    def test_reject_other_paths(self):
        with self.assertRaises(ValueError):
            self.m.replay("../unity-monitor-other.jsonl")

    def test_live_window_retains_full_history(self):
        self.m.start()
        for _ in range(125):
            self.m.sample()
        self.m.stop()
        self.assertEqual(len(self.m.rows), 120)
        self.assertEqual(len(self.m.replay(self.m.name)), 126)
