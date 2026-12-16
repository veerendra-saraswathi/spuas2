"""Run from the SPUAS2 repository root. No downloads, installs, staging or pushes."""
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
from datetime import datetime, timezone

PROJECT = "SPUAS-Terrain-Check"
FILES = (
    "imagery/Luxembourg/Luxembourg-Terra-2022-07-19.png",
    PROJECT + "/Assets/LuxembourgGLO30.xyz",
    PROJECT + "/Assets/LuxembourgGLO30.xyz.meta",
)


def digest(path):
    with path.open("rb") as stream:
        result = hashlib.sha256()
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            result.update(block)
        return result.hexdigest()


def git(root, *args):
    return subprocess.check_output(["git", "-C", str(root), *args], text=True).strip()


def review(source, dest, name):
    src, dst = source / name, dest / name
    for path, root in ((src, source), (dst, dest)):
        if path.is_symlink() or not path.resolve().is_relative_to(root.resolve()):
            raise ValueError("Unexpected link: " + name)
    if not src.is_file() or not src.stat().st_size:
        return {"path": name, "status": "missing or empty locally"}
    before = digest(src)
    origin = "tracked" if dst.exists() else "local copy"
    if not dst.exists():
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, dst)
    return dict(path=name, origin=origin, sha256=before, bytes=src.stat().st_size,
                status="PASS" if digest(dst) == before else "content mismatch")


def main():
    root = Path.cwd().resolve()
    if not (root / PROJECT / "ProjectSettings/ProjectVersion.txt").is_file():
        raise SystemExit("Run from the SPUAS2 repository root")
    if Path(git(root, "rev-parse", "--show-toplevel")).resolve() != root:
        raise SystemExit("Expected repository root")
    commit = git(root, "rev-parse", "HEAD")
    report = dict(commit=commit, python=sys.version.split()[0],
                  tracked_changes=bool(git(root, "status", "--porcelain", "-uno")),
                  unity_runtime="not tested", dependencies="existing Python interpreter")
    with tempfile.TemporaryDirectory(prefix="spuas-check-") as tmp:
        dest = Path(tmp).resolve() / "checkout"
        subprocess.run(["git", "clone", "--quiet", "--no-local", "--no-checkout",
                        str(root), str(dest)], check=True)
        git(dest, "checkout", "--quiet", "--detach", commit)
        if git(dest, "rev-parse", "HEAD") != commit:
            raise SystemExit("Revision mismatch")
        report["assets"] = [review(root, dest, name) for name in FILES]
        report["missing_tracked_files"] = [
            p for p in (PROJECT + "/ProjectSettings/ProjectVersion.txt",
                         PROJECT + "/Packages/manifest.json", "requirements-jsb.txt")
            if not (dest / p).is_file()]
        env = os.environ.copy()
        env.pop("PYTHONPATH", None)
        tests = subprocess.run([sys.executable, "-B", "-m", "unittest", "discover",
                                "-s", "tests", "-q"], cwd=dest, env=env,
                               capture_output=True, text=True)
        print(tests.stderr.strip())
        found = re.search(r"Ran (\d+) tests? in", tests.stderr)
        count = int(found[1]) if found else 0
        report.update(tests_run=count, tests_exit=tests.returncode)
        ok = (tests.returncode == 0 and count > 0 and not report["missing_tracked_files"]
              and all(a["status"] == "PASS" for a in report["assets"]))
    report["checkout_check"] = "PASS" if ok else "REVIEW"
    stamp = datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%S%fZ")
    output = Path.home() / ("spuas-check-" + stamp + ".json")
    text = json.dumps(report, indent=2)
    with output.open("x") as stream:
        stream.write(text + "\n")
    print(text)
    print("Report:", output)
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
