import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch
from tools.fleet_run import measure, resources, validate


class RunTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.path = Path(tmp.name)/"fixture.csv"

    def test_repeats_and_skips(self):
        self.path.write_text("elapsed_s,frame,available,width_px,height_px\n"+
            "".join(f"{i/100},{frame},1476,800,600\n" for i,frame in
                    enumerate([0,0,2]+list(range(3,1476)))))
        result = measure(self.path)
        self.assertEqual(result["editor_redraws_per_s"],100)
        self.assertEqual(result["repeated_draws"],1)
        self.assertEqual(result["simulation_frames_not_shown"],1)

    def test_truncated_draws(self):
        self.path.write_text("elapsed_s,frame,available,width_px,height_px\n0,0,1,800,600\n")
        with self.assertRaises(ValueError):
            measure(self.path)

    def test_incomplete_log(self):
        self.path.write_text("time_s,vehicle,profile\n")
        with self.assertRaisesRegex(ValueError,"5904"):
            validate(self.path)

    def test_wrong_profile(self):
        self.path.write_text("time_s,vehicle,profile\n0,D1,Land\n")
        with self.assertRaisesRegex(ValueError,"profile"):
            validate(self.path)

    @patch("tools.fleet_run.subprocess.check_output")
    def test_resource_availability(self, cmd):
        cmd.side_effect=["175.5 204800",PermissionError()]
        data=resources(10)
        self.assertEqual(data["editor_rss_mib"],200)
        self.assertEqual(data["editor_cpu_pct"],175.5)
        self.assertIsNone(data["device_utilization_pct"])
