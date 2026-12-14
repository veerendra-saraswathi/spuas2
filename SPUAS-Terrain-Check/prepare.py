"""Verify a Unity project OBJ against its USD source and request an Editor check."""
import argparse
import json
import re
import shutil
import tempfile
import uuid
from pathlib import Path
from export_terrain import read_stage, verify

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("project", type=Path)
parser.add_argument("source", type=Path)
parser.add_argument("model", help="OBJ filename already in Assets/")
args = parser.parse_args()
if not re.fullmatch(r"[A-Za-z0-9_-]+\.obj", args.model):
    parser.error("Expected a simple OBJ filename")
project = args.project.resolve()
assets = project / "Assets"
if not (project / "ProjectSettings/ProjectVersion.txt").is_file():
    parser.error("Unity project was not found")
points, faces, metadata = read_stage(args.source)
verify(assets / args.model, points, faces, metadata)
east,north,height = zip(*points)
request = dict(id=uuid.uuid4().hex, model=args.model, triangles=len(faces),
               width=max(east)-min(east), depth=max(north)-min(north),
               bottom=min(height), top=max(height))
editor = assets / "Editor"
editor.mkdir(exist_ok=True)
script = Path(__file__).with_name("TerrainImportProbe.cs")
destination = editor / script.name
if not destination.exists() or destination.read_bytes() != script.read_bytes():
    shutil.copyfile(script, destination)
with tempfile.NamedTemporaryFile("w", dir=project, delete=False) as f:
    json.dump(request, f, indent=2)
Path(f.name).replace(project / "terrain-check-request.json")
print("CHECK REQUEST",request["id"],"expected",request["triangles"],"triangles")
print("Switch to the open Unity Editor to let it refresh and compile.")
