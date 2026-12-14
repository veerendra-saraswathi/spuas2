"""Measure display-space brightness and validate fixed geometry across exposures."""
import argparse
import ast
import json
from pathlib import Path

import numpy as np
from PIL import Image


def measure(folder, index):
    suffix = f"{index:04}"
    labels = json.loads((folder / f"semantic_segmentation_labels_{suffix}.json").read_text())
    color, = [ast.literal_eval(k) for k, v in labels.items() if v.get("class") == "crate"]
    def pixels(prefix, mode):
        with Image.open(folder / f"{prefix}_{suffix}.png") as image:
            return np.array(image.convert(mode))
    mask = (pixels("semantic_segmentation", "RGBA") == color).all(axis=-1)
    y, x = np.where(mask)
    if not x.size:
        raise ValueError(f"No crate pixels in {folder.name}/{suffix}")
    box = np.load(folder / f"bounding_box_2d_tight_{suffix}.npy")
    if len(box) != 1 or tuple(int(box[0][k]) for k in ("x_min","y_min","x_max","y_max")) != (x.min(),y.min(),x.max(),y.max()):
        raise ValueError(f"Box and mask disagree in {folder.name}/{suffix}")
    depth = np.load(folder / f"distance_to_image_plane_{suffix}.npy")
    center_depth = float(depth[(y.min()+y.max())//2,(x.min()+x.max())//2])
    rgb = pixels("rgb","RGB")[mask]
    luma = float(rgb.mean(axis=0) @ [0.2126,0.7152,0.0722])
    return mask, center_depth, luma


def main(root):
    cfg = json.loads((root / "config.json").read_text())
    rows = [json.loads(s) for s in (root / "frames.jsonl").read_text().splitlines()]
    if [r["dome_intensity"] for r in rows] != [100,400,1000] or any(r["crate_center_m"] != [0,0,0.55] for r in rows):
        raise ValueError("Expected fixed crate and three scheduled light levels")
    for name in ("northwest","northeast","southwest","southeast"):
        values = [measure(root/name,i) for i in range(3)]
        expected_depth = cfg["cameras_m"][name][2] - 1.05
        brightness = [round(v[2],3) for v in values]
        print(f"{name}: crate mean luma (0-255) {brightness}", flush=True)
        if not all(np.array_equal(m,values[0][0]) and abs(d-expected_depth)<=0.001 for m,d,_ in values):
            raise ValueError(f"{name}: mask changed or centre depth outside 1 mm tolerance")
        if not brightness[0] < brightness[1] < brightness[2]:
            raise ValueError(f"{name}: rendered brightness did not rise at both steps")
    print("PASS: all four views passed geometry and brightness checks")


if __name__ == "__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("capture", type=Path)
    main(parser.parse_args().capture)
