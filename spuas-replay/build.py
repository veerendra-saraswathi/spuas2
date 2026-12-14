"""Build an offline replay page for a SPUAS inspection capture."""
import argparse
import ast
import base64
import json
from pathlib import Path

import numpy as np
from PIL import Image


def sample(root, view, mount, frame):
    stem = f"{frame['frame']:04d}"
    folder = root / view
    rgb_path = folder / f"rgb_{stem}.png"
    labels = json.loads((folder / f"semantic_segmentation_labels_{stem}.json").read_text())
    color, = [ast.literal_eval(key) for key, label in labels.items() if label.get("class") == "crate"]
    with Image.open(folder / f"semantic_segmentation_{stem}.png") as image:
        mask = (np.asarray(image.convert("RGBA")) == color).all(axis=-1)
    y, x = np.where(mask)
    if not x.size:
        raise ValueError(f"Missing crate in {view} frame {stem}")
    with Image.open(rgb_path) as image:
        luma = np.asarray(image.convert("RGB"))[mask].mean(axis=0) @ [0.2126, 0.7152, 0.0722]
    depth = np.load(folder / f"distance_to_image_plane_{stem}.npy")
    center = ((y.min() + y.max()) // 2, (x.min() + x.max()) // 2)
    row = dict(frame=frame["frame"], stamp_ns=frame["stamp_ns"], view=view,
               camera_x_m=mount[0], camera_y_m=mount[1], camera_z_m=mount[2],
               dome_intensity=frame["dome_intensity"], crate_luma=round(float(luma), 3),
               crate_center_depth_m=float(depth[center]))
    return dict(row=row, image="data:image/png;base64," + base64.b64encode(rgb_path.read_bytes()).decode())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("capture", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    cfg = json.loads((args.capture / "config.json").read_text())
    frames = [json.loads(line) for line in (args.capture / "frames.jsonl").read_text().splitlines()]
    if not frames or [f["frame"] for f in frames] != list(range(cfg["frames"])):
        parser.error("Incomplete or unordered capture")
    data = [[sample(args.capture, view, mount, f) for view, mount in cfg["cameras_m"].items()] for f in frames]
    template = Path(__file__).with_name("template.html").read_text()
    payload = json.dumps(data, allow_nan=False).replace("<", r"\u003c")
    args.output.write_text(template.replace("__CAPTURE__", payload))


if __name__ == "__main__":
    main()
