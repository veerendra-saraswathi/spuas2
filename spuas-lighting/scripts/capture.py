"""Run with Isaac Sim 5.1.0 python.sh."""
import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument("--config", type=Path, default=ROOT / "lighting.json")
parser.add_argument("--out", type=Path, required=True)
args = parser.parse_args()
cfg = json.loads(args.config.read_text())
if cfg["frames"] <= 0 or cfg["rate_hz"] <= 0 or min(cfg["resolution"]) <= 0:
    parser.error("frames, rate_hz and resolution must be positive")
out = args.out.resolve()
out.mkdir(parents=True, exist_ok=False)

from isaacsim import SimulationApp

app = SimulationApp({"headless": True, "renderer": "RayTracedLighting"})
try:
    import omni.replicator.core as rep
    import omni.usd
    from isaacsim.core.utils.semantics import add_labels
    from isaacsim.core.utils.stage import open_stage
    from pxr import Gf, UsdGeom, UsdLux

    if not open_stage(str(ROOT / "scenes/inspection.usda")):
        raise RuntimeError("Could not open inspection scene")
    stage = omni.usd.get_context().get_stage()
    crate = stage.GetPrimAtPath("/World/Bay/Crate")
    add_labels(crate, labels=["crate"], instance_name="class")
    sky = UsdLux.DomeLight.Get(stage, "/World/Sky")
    rep.orchestrator.set_capture_on_play(False)
    if len(cfg["intensities"]) != cfg["frames"]:
        raise ValueError("Expected one intensity per frame")
    writers, products = [], []
    for name, xyz in cfg["cameras_m"].items():
        camera = UsdGeom.Camera.Define(stage, "/World/" + name)
        camera.AddTranslateOp().Set(Gf.Vec3d(*xyz))
        camera.CreateFocalLengthAttr(18)
        product = rep.create.render_product(str(camera.GetPath()), tuple(cfg["resolution"]))
        writer = rep.writers.get("BasicWriter")
        writer.initialize(output_dir=str(out / name), rgb=True, distance_to_image_plane=True,
                          semantic_segmentation=True, instance_segmentation=True,
                          colorize_semantic_segmentation=True, colorize_instance_segmentation=True,
                          bounding_box_2d_tight=True, camera_params=True)
        writer.attach([product])
        writers.append(writer)
        products.append(product)

    (out / "config.json").write_text(json.dumps(cfg, indent=2))
    with (out / "frames.jsonl").open("w") as log:
        for index in range(cfg["frames"]):
            intensity = cfg["intensities"][index]
            center = cfg["crate_center_m"]
            sky.GetIntensityAttr().Set(intensity)
            crate.GetAttribute("xformOp:translate").Set(Gf.Vec3d(*center))
            rep.orchestrator.step(delta_time=0.0, rt_subframes=4)
            record = dict(frame=index, stamp_ns=round(index * 1e9 / cfg["rate_hz"]),
                          crate_center_m=center, dome_intensity=intensity)
            log.write(json.dumps(record) + "\n")
    rep.orchestrator.wait_until_complete()
    for writer in writers:
        writer.detach()
    for product in products:
        product.destroy()
finally:
    app.close()
