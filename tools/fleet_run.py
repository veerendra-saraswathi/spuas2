"""Observe a Unity Editor benchmark and validate its completed four-stream capture."""
import csv
import json
import math
from pathlib import Path
import re
import statistics
import subprocess
import sys
import time


def resources(pid):
    sample = {}
    try:
        out = subprocess.check_output(["/bin/ps", "-p", str(pid), "-o", "%cpu=", "-o", "rss="],
                                      text=True, timeout=2)
        cpu, rss = out.split()
        sample.update(editor_cpu_pct=float(cpu), editor_rss_mib=round(int(rss)/1024, 2))
    except (OSError, ValueError, subprocess.SubprocessError) as exc:
        sample["editor_unavailable"] = str(exc)
    try:
        stats = subprocess.check_output(["/usr/sbin/ioreg", "-c", "IOAccelerator", "-r", "-d", "1", "-w0"],
                                        text=True, timeout=2)
        gpu = {}
        for block in stats.split("+-o ")[1:]:
            value = re.search(r'"Device Utilization %"=(\d+)', block)
            if value and int(value[1]) <= 100:
                name = block.split()[0]
                gpu[name] = max(gpu.get(name, 0), int(value[1]))
        sample["device_utilization_pct"] = gpu or None
    except (OSError, subprocess.SubprocessError):
        sample["device_utilization_pct"] = None
    return sample


def validate(path):
    profiles = ["Takeoff", "Hover", "Climb", "Land"]
    n = 0
    with path.open(encoding="utf-8-sig") as stream:
        for row in csv.DictReader(stream):
            frame, index = divmod(n, 4)
            if (row["vehicle"] != f"D{index+1}" or row["profile"] != profiles[index]
                    or not math.isclose(float(row["time_s"]), frame/50, abs_tol=1e-6)):
                raise ValueError(f"Unexpected vehicle, profile or time at record {n+1}")
            for key in ("lat_deg","lon_deg","elevation_m","height_above_start_cell_m",
                        "speed_3d_m_s","climb_m_s","charge_pct","used_wh","nearest_m",
                        "roll_deg","pitch_deg","heading_deg"):
                if not math.isfinite(float(row[key])):
                    raise ValueError(f"Invalid {key} at record {n+1}")
            n += 1
    if n != 5904:
        raise ValueError(f"Expected 5904 records, got {n}")
    return n


def measure(path):
    with path.open() as stream:
        rows = list(csv.DictReader(stream))
    ready = [r for r in rows if int(r["available"]) > 0]
    t = [float(r["elapsed_s"]) for r in ready]
    frames = [int(r["frame"]) for r in ready]
    if len(t) < 2 or frames[-1] != 1475 or int(ready[-1]["available"]) != 1476:
        raise ValueError("Incomplete preview")
    if any(b < a for a,b in zip(frames,frames[1:])) or any(not math.isfinite(x) for x in t):
        raise ValueError("Invalid clock or playback order")
    gaps = sorted((b-a)*1000 for a,b in zip(t,t[1:]))
    if gaps[0] < 0 or t[-1] <= t[0]:
        raise ValueError("Invalid draw times")
    return dict(editor_redraws_per_s=round(len(gaps)/(t[-1]-t[0]),2),
                first_ready_s=t[0], total_wall_s=t[-1], simulation_s=29.5,
                redraw_interval_p95_ms=round(gaps[math.ceil(.95*len(gaps))-1],2),
                repeated_draws=len(frames)-len(set(frames)),
                simulation_frames_not_shown=1476-len(set(frames)),
                preview_sizes=sorted({r["width_px"]+"x"+r["height_px"] for r in ready}))


def monitor(pid, folder):
    start = time.monotonic()
    samples = []
    with (folder/"resources.jsonl").open("x") as stream:
        while not (folder/"complete").exists():
            if (folder/"cancelled").exists() or time.monotonic()-start > 120:
                raise ValueError("Cancelled or timed out")
            try:
                sample = resources(pid)
                sample["monitor_s"] = round(time.monotonic()-start,3)
                samples.append(sample)
                print(json.dumps(sample),file=stream,flush=True)
            except (OSError, subprocess.SubprocessError) as exc:
                print(json.dumps({"unavailable":str(exc)}),file=stream,flush=True)
            time.sleep(.95)
    report = measure(folder/"draws.csv")
    report["telemetry_records"] = validate(folder/"telemetry.csv")
    report["resource_samples"] = len(samples)
    cpu = [s for s in samples if "editor_cpu_pct" in s]
    if cpu:
        report["editor_cpu_pct_mean"] = round(statistics.mean(r["editor_cpu_pct"] for r in cpu),2)
        report["editor_peak_rss_mib"] = max(r["editor_rss_mib"] for r in cpu)
    if samples:
        gpu = {}
        for row in samples:
            for name, value in (row["device_utilization_pct"] or {}).items():
                gpu[name] = max(gpu.get(name,0),value)
        report["device_peak_pct"] = gpu or None
    return dict(capture_validation="PASS", **report)


if __name__ == "__main__":
    folder = Path(sys.argv[2])
    try:
        report = monitor(int(sys.argv[1]), folder)
    except Exception as exc:
        report = {"capture_validation":"FAIL", "reason":str(exc)}
    (folder/"summary.json").write_text(json.dumps(report,indent=2)+"\n")
