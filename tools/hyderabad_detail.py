"""Build a separate Hyderabad preview from the AWS Terrain Tiles Skadi grid."""
import gzip
import io
from pathlib import Path
from urllib.request import urlopen
import numpy as np
from pakistan_terrain import write_grid

URL = "https://s3.amazonaws.com/elevation-tiles-prod/skadi/N17/N17E078.hgt.gz"
SIZE = 3601


def crop(data):
    expected = 2 * SIZE * SIZE
    with gzip.GzipFile(fileobj=io.BytesIO(data)) as stream:
        raw = stream.read(expected + 1)
    if len(raw) != expected:
        raise ValueError("Expected a 3601 × 3601 HGT tile")
    tile = np.frombuffer(raw, dtype=">i2").reshape(SIZE, SIZE)
    # HGT samples lie on grid posts. ASC corners are half a cell outside them.
    row = round((18 - 17.385) * 3600)
    col = round((78.487 - 78) * 3600)
    r, c = row - 300, col - 300
    cells = tile[r:r+601, c:c+601].copy()
    cells[(cells < -500) | (cells > 9000)] = -32768
    if cells[300, 300] == -32768 or np.count_nonzero(cells == -32768) > cells.size * .01:
        raise ValueError("Insufficient terrain coverage")
    return cells, 78 + (c-.5)/3600, 18 - (r+600.5)/3600, 1/3600


if __name__ == "__main__":
    dest = Path(__file__).resolve().parents[1] / "results" / "Hyderabad-Detail.asc"
    print("Downloading", URL, flush=True)
    try:
        with urlopen(URL, timeout=90) as response:
            result = crop(response.read(30000000))
    except (OSError, EOFError, ValueError) as exc:
        raise SystemExit(f"Detail unavailable ({exc}). Existing terrain untouched.")
    write_grid(dest, result)
