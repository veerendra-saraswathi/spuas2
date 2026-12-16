import argparse
import datetime
import hashlib
import json
import platform
import subprocess
import uuid
from pathlib import Path

def describe_file(path):
    return {
        "filename": path.name,
        "size_bytes": path.stat().st_size,
        "sha256": hashlib.sha256(path.read_bytes()).hexdigest()
    }

def git_info():
    commit = subprocess.check_output(
        ["git", "rev-parse", "HEAD"], text=True
    ).strip()

    changes = subprocess.check_output(
        ["git", "status", "--porcelain", "--untracked-files=no"],
        text=True
    )

    return {
        "commit": commit,
        "tracked_changes": bool(changes.strip())
    }

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("files", type=Path, nargs="+")
    args = parser.parse_args()

    manifest = {
        "schema_version": 1,
        "session_id": str(uuid.uuid4()),
        "created_utc": datetime.datetime.now(
            datetime.timezone.utc
        ).isoformat(),
        "platform": {
            "os": platform.system(),
            "architecture": platform.machine(),
            "python": platform.python_version()
        },
        "software": git_info(),
        "artifacts": [describe_file(p) for p in args.files]
    }

    args.output.parent.mkdir(parents=True, exist_ok=True)

    with args.output.open("x") as f:
        json.dump(manifest, f, indent=2)

    print(json.dumps(manifest, indent=2))

if __name__ == "__main__":
    main()
