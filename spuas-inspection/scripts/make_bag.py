"""Convert the native RGB captures into a ROS 2 Humble sqlite3 bag."""
import argparse
import json
from pathlib import Path

import rosbag2_py
from rclpy.serialization import serialize_message
from sensor_msgs.msg import CompressedImage

parser = argparse.ArgumentParser()
parser.add_argument("capture", type=Path)
parser.add_argument("bag", type=Path)
args = parser.parse_args()
if args.bag.exists():
    parser.error("bag destination already exists")
cfg = json.loads((args.capture / "config.json").read_text())
rows = [json.loads(row) for row in (args.capture / "frames.jsonl").read_text().splitlines()]
if [row["frame"] for row in rows] != list(range(cfg["frames"])):
    parser.error("capture manifest is incomplete or out of order")
streams = {}
for name in cfg["cameras_m"]:
    paths = (args.capture / name).glob("rgb_*.png")
    stream = {int(p.stem.split("_")[-1]): p for p in paths}
    if set(stream) != set(range(cfg["frames"])):
        parser.error(f"incomplete image sequence for {name}")
    streams[name] = stream

writer = rosbag2_py.SequentialWriter()
writer.open(rosbag2_py.StorageOptions(uri=str(args.bag), storage_id="sqlite3"),
            rosbag2_py.ConverterOptions("", ""))
for name in streams:
    writer.create_topic(rosbag2_py.TopicMetadata(
        name=f"/inspection/{name}/image/compressed", type="sensor_msgs/msg/CompressedImage",
        serialization_format="cdr"))
for row in rows:
    for name, stream in streams.items():
        msg = CompressedImage()
        msg.header.stamp.sec, msg.header.stamp.nanosec = divmod(row["stamp_ns"], 10**9)
        msg.header.frame_id = name + "_optical"
        msg.format = "png"
        msg.data = stream[row["frame"]].read_bytes()
        writer.write(f"/inspection/{name}/image/compressed", serialize_message(msg), row["stamp_ns"])
del writer
