# SPUAS inspection simulation starter

A four-view warehouse inspection benchmark for the sensor-data portion of RCI Article 1, Problem 5. The stage contains a floor, a labelled crate, a dome light, static colliders and a physics scene. The capture script adds four downward-looking cameras at configured offsets. The crate position and dome intensity change between independent exposures. These are static snapshots. Vehicle dynamics, airframes, articulated payloads, weather, motion blur, calibrated sensor noise and navigation sensors are outside this build.

## Architecture and responsibilities

| Component | Owner | Contract |
|---|---|---|
| Reusable geometry | assets/bay.usda | Reference the bay into larger stages. Replace geometry independently of camera configuration. |
| World | scenes/inspection.usda | Metres, right-handed, Z up. Local warehouse coordinates have no geodetic origin. |
| Scenario and sensors | config/capture.json, scripts/capture.py | Record the seed, resolution and mounts once per run. Place the crate and set the light once for all views in each capture. |
| Synthetic data | Replicator BasicWriter | One render product and writer directory per viewpoint. RGB, optical-axis depth in metres, colorized class and instance masks, tight image-plane boxes and camera parameters. Retain the writer label maps with the masks. |
| Evidence | frames.jsonl | One JSON object per exposure with zero-based frame, nominal stamp_ns, crate centre [x,y,z] in metres and dome intensity. Config and manifest together reconstruct static sensor and crate poses. |
| Edge | ROS 2 Humble, scripts/make_bag.py and launch/replay.launch.py | Decode and evaluate the inspection images on Linux or Jetson. The renderer and ground-truth writers run on the RTX machine. ROS bag contains RGB only. Keep annotations on the host for scoring. |

USD camera looks down local -Z with +Y image-up. Mounts have identity rotation. For the associated ROS optical frame, +X points right, +Y down, +Z forward. The optical-to-world rotation is a half-turn about X, quaternion xyzw = [1,0,0,0]. The starter publishes image frame IDs. It does not broadcast TF or CameraInfo.

## Run the capture on Linux RTX

Use the standalone Python environment bundled with Isaac Sim **5.1.0**. Run the commands from this directory. Choose a new output directory for every run.

```bash
/path/to/isaac-sim/python.sh scripts/capture.py --out runs/inspection-001
python3 scripts/check_capture.py runs/inspection-001
```

The first run should produce 12 manifest rows and 48 RGB images. The checker verifies the sequence IDs for six outputs on each camera, scheduled timestamps and RGB dimensions. For image-level acceptance, inspect at least one overlay from every view, check that the box encloses the crate mask, and check the depth at the centre of the visible crate top against 4.95 m (6 m camera height minus 1.05 m top height). Document tolerances and observed errors before claiming calibrated depth.

## Replay on ROS 2

On Ubuntu with ROS 2 Humble, rosbag2_py, the sqlite3 storage plugin, sensor_msgs and launch installed, run:

```bash
source /opt/ros/humble/setup.bash
python3 scripts/make_bag.py runs/inspection-001 runs/inspection-bag
ros2 bag info runs/inspection-bag
ros2 launch "$PWD/launch/replay.launch.py" bag:="$PWD/runs/inspection-bag"
```

Topics are /inspection/{view}/image/compressed, type sensor_msgs/msg/CompressedImage, PNG. Each message uses the manifest timestamp and the matching {view}_optical frame. The launch command also publishes /clock. On a networked Jetson use the same ROS_DOMAIN_ID and a DDS configuration supporting discovery between hosts. Start the subscriber before playback. A minimal verification is to check bag info for 12 messages per topic, then inspect one PNG at each subscriber. The bag can also be copied to the Jetson for local replay.

## PoC to MVP gates

1. **PoC, static inspection.** Open the composed scene, render the default configuration headlessly on a single Linux RTX instance, verify outputs and image alignment, record exact GPU, driver and application build. Static USD checks alone do not establish rendering performance.
2. **Sensor validation.** Add calibrated lens and noise profiles from measured camera data. Compare masks, depth and calibration against a measured fixture. Add a second scene and reserve distinct seeds for evaluation.
3. **Edge replay MVP.** Verify ROS topic counts, decoding and synchronized frame identity on Jetson. At 10 Hz each replay period is 100 ms. Measure host capture throughput separately from edge replay latency. For live inspection streaming, a proposed target is p95 capture-to-consumer under one period. Measure render/readback, encode, transport and subscriber processing separately with synchronized host clocks. File export speed is not a network latency measurement.
4. **Batch scale.** Run independent scenarios per worker with distinct seeds and output directories. Profile GPU memory, wall time per frame, dropped messages and disk throughput before increasing view count or image size.

Recommended official components for this pin are omni.usd, omni.physx and omni.replicator.core. The optional isaacsim.sensors.camera wrapper is useful for intrinsic calibration experiments. Use isaacsim.ros2.bridge for future live inspection streams. Bag generation in this starter runs externally and needs no bridge. The scenario calls Replicator with zero timeline advance so all four cameras share one scene state. Its timestamps define the replay schedule. Seeded inputs permit repeat comparisons, while exact rendered pixels may vary with GPU and driver.

NVIDIA references: https://docs.isaacsim.omniverse.nvidia.com/5.1.0/replicator_tutorials/tutorial_replicator_getting_started.html and https://docs.isaacsim.omniverse.nvidia.com/5.1.0/py/index.html
