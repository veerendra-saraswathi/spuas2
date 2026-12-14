"""Check per-camera registration of writer outputs before bag conversion."""
import json
import struct
import sys
from pathlib import Path

root = Path(sys.argv[1])
cfg = json.loads((root / "config.json").read_text())
expected = set(range(cfg["frames"]))
rows = [json.loads(row) for row in (root / "frames.jsonl").read_text().splitlines()]
if [r["stamp_ns"] for r in rows] != [round(i * 1e9 / cfg["rate_hz"]) for i in sorted(expected)]:
    sys.exit("Missing or inconsistent capture timestamps")
for camera in cfg["cameras_m"]:
    folder = root / camera
    for prefix, ext in [("rgb", "png"), ("distance_to_image_plane", "npy"),
                        ("semantic_segmentation", "png"), ("instance_segmentation", "png"),
                        ("bounding_box_2d_tight", "npy"), ("camera_params", "json")]:
        paths = list(folder.glob(f"{prefix}_*.{ext}"))
        ids = {int(p.stem.rsplit("_", 1)[1]) for p in paths}
        if ids != expected or len(paths) != len(expected) or any(p.stat().st_size == 0 for p in paths):
            sys.exit(f"Incomplete {prefix} sequence for {camera}")
        if prefix == "rgb":
            for path in paths:
                with path.open("rb") as image:
                    header = image.read(24)
                if header[:8] != b"\x89PNG\r\n\x1a\n" or list(struct.unpack(">II", header[16:24])) != cfg["resolution"]:
                    sys.exit(f"Invalid RGB image dimensions or signature in {path}")
print(f"Checked {len(expected)} captures across {len(cfg['cameras_m'])} viewpoints")
