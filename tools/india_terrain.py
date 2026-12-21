"""Import the separate India overview. Optional argument: local archive or TIFF."""
import argparse
from pathlib import Path
import urllib.request
from pakistan_terrain import grid, write_grid

URL = "https://geodata.ucdavis.edu/geodata/elv/IND_elv_msk.zip"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", nargs="?", type=Path)
    args = parser.parse_args()
    dest = Path(__file__).resolve().parents[1] / "results" / "India.asc"
    if args.source:
        data = args.source.read_bytes()
    else:
        with urllib.request.urlopen(URL, timeout=90) as response:
            data = response.read(64000001)
    if len(data)>64000000:
        raise ValueError("Overview file exceeds 64 MB")
    write_grid(dest, grid(data, "IND"))


if __name__ == "__main__":
    main()
