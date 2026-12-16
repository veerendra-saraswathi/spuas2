import argparse
import json
from pathlib import Path

from tools.verify_session import verify

def build_index(directory):
    sessions = []

    for path in sorted(directory.glob("session-*.json")):
        try:
            manifest = json.loads(path.read_text())
            results = verify(manifest, directory)

            passed = sum(
                r["status"] == "PASS" for r in results
            )

            sessions.append({
                "session_id": manifest["session_id"],
                "created_utc": manifest["created_utc"],
                "commit": manifest["software"]["commit"],
                "artifacts": len(results),
                "verified": passed,
                "status": (
                    "PASS" if results and passed == len(results)
                    else "FAIL"
                ),
                "manifest": path.name
            })

        except (OSError, ValueError, KeyError, TypeError) as error:
            sessions.append({
                "manifest": path.name,
                "status": "INVALID",
                "error": str(error)
            })

    return sessions

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("directory", type=Path)
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()

    sessions = build_index(args.directory)

    report = {
        "total_sessions": len(sessions),
        "verified_sessions": sum(
            s["status"] == "PASS" for s in sessions
        ),
        "sessions": sessions
    }

    text = json.dumps(report, indent=2)

    if args.output:
        args.output.write_text(text + "\n")

    print(text)

if __name__ == "__main__":
    main()
