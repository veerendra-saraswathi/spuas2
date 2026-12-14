#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
: "${ACCEPT_EULA:?Set ACCEPT_EULA=Y if you accept NVIDIA container terms}"
[[ "$ACCEPT_EULA" == Y ]]
out=$(mktemp -d "$PWD/run-XXXXXX")
echo "Run directory: $out"
chown 1234:1234 "$out"
docker pull nvcr.io/nvidia/isaac-sim:5.1.0
nvidia-smi --query-gpu=timestamp,memory.used --format=csv -lms 500 > "$out/gpu.csv" &
monitor=$!
trap 'kill "$monitor" 2>/dev/null || true' EXIT
docker run --rm --gpus all -e ACCEPT_EULA -e NVIDIA_DRIVER_CAPABILITIES=all \
  -v "$PWD:/project:ro" -v "$out:/output" --entrypoint /isaac-sim/python.sh \
  nvcr.io/nvidia/isaac-sim:5.1.0 /project/scripts/capture.py --out /output/capture 2>&1 | tee "$out/isaac.log"
python3 scripts/check_capture.py "$out/capture"
