import argparse
import hashlib
import json
import zipfile
from pathlib import Path

def export_session(manifest_path, output):
    raw = manifest_path.read_bytes()
    manifest = json.loads(raw)
    artifacts = manifest["artifacts"]

    if not artifacts:
        raise ValueError("No evidence available")

    files = {}

    for artifact in artifacts:
        name = artifact["filename"]

        if (not name or "/" in name or "\\" in name
                or name in (".", "..") or name in files):
            raise ValueError("Invalid or duplicate filename")

        path = manifest_path.parent / name

        if path.is_symlink() or not path.is_file():
            raise ValueError(f"Missing evidence: {name}")

        data = path.read_bytes()

        if (hashlib.sha256(data).hexdigest() != artifact["sha256"]
                or len(data) != artifact["size_bytes"]):
            raise ValueError(f"Integrity failure: {name}")

        files[name] = data

    output.parent.mkdir(parents=True, exist_ok=True)

    with zipfile.ZipFile(output, "x", zipfile.ZIP_DEFLATED) as z:
        z.writestr("manifest.json", raw)

        for name, data in sorted(files.items()):
            z.writestr("evidence/" + name, data)

    return {
        "session_id": manifest["session_id"],
        "verified_artifacts": len(files),
        "archive": output.name,
        "size_bytes": output.stat().st_size,
        "sha256": hashlib.sha256(output.read_bytes()).hexdigest()
    }

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("manifest", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()

    print(json.dumps(
        export_session(args.manifest, args.output),
        indent=2
    ))
