import argparse
import hashlib
import json
from pathlib import Path

def verify(manifest, directory):
    results = []

    for artifact in manifest["artifacts"]:
        name = artifact["filename"]

        if Path(name).name != name or name in ("", ".", ".."):
            raise ValueError("Invalid artifact filename")

        path = directory / name

        if not path.is_file() or path.is_symlink():
            status = "MISSING"
        else:
            digest = hashlib.sha256(path.read_bytes()).hexdigest()

            valid = (
                digest == artifact["sha256"]
                and path.stat().st_size == artifact["size_bytes"]
            )

            status = "PASS" if valid else "FAIL"

        results.append({
            "filename": name,
            "status": status
        })

    return results

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("manifest", type=Path)
    parser.add_argument("--directory", type=Path, required=True)
    args = parser.parse_args()

    manifest = json.loads(args.manifest.read_text())
    results = verify(manifest, args.directory)

    passed = sum(r["status"] == "PASS" for r in results)

    print(json.dumps({
        "passed": passed,
        "total": len(results),
        "results": results
    }, indent=2))

    raise SystemExit(0 if results and passed == len(results) else 1)

if __name__ == "__main__":
    main()
