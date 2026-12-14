# XYZ terrain import

From this directory, run:

    python3 -m unittest -v test_terrain
    python3 terrain.py sample.xyz terrain.usda --crs EPSG:32644
    usdchecker terrain.usda

The synthetic 3 by 3 grid represents a 20 by 20 metre patch in WGS 84 / UTM zone 44N. Its elevations are artificial and use an arbitrary vertical datum. Input is whitespace-separated easting, northing and elevation in metres. Lines may be unordered. Blank lines and # comments are accepted. Every combination of X and Y must occur once.

The mesh uses Z up, with local X east and local Y north. Add the sourceOrigin vector to a vertex to recover its source coordinates. Horizontal coordinates are shifted before writing single-precision mesh points. Elevations retain their input values. The CRS label records the caller's declaration. The importer performs no reprojection. Each cell is split along its southwest-to-northeast diagonal.

The CLI requires a fresh output filename. Tests cover point reconstruction, triangle count and winding, projected area, duplicate coordinates, missing cells and nonfinite values. This small-grid importer serves the XYZ portion of the GIS requirement. Raster/vector import, geographic coordinate conversion, named-location lookup, LOD and Unity import are future work.
