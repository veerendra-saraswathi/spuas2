# SPUAS2 · UAS simulation platform

**Unity 6.7 LTS · Interactive terrain atlas and recorded telemetry prototype**

Replay a time-stamped track over a Luxembourg elevation mesh, inspect altitude and battery history, and export a sample-by-sample validation report. The included five-minute recording takes about ten seconds at 30×. It contains a deliberate GPS gap so reviewers can check whether the displayed distance is trustworthy.

[Imagery overlays](#imagery-overlays) · [Raster explorer](#raster-explorer) · [Explore the atlas](#terrain-atlas) · [Run the demo](#run-the-demo) · [Architecture](#architecture) · [Technology stack](#technology-stack) · [Verify the result](#verify-the-result)

## RCI problem statement

**Article 1, Problem 5 — Unmanned Aerial Systems Simulation Platform** (summary)

RCI seeks a real-time 3D environment that combines geographic terrain, multi-aircraft scenario design and execution, extensible physics models, and telemetry analysis. Compatibility with existing Unity projects is desirable.

| Area | Current implementation | Still to demonstrate |
|---|---|---|
| Terrain | Luxembourg mesh, 2D/3D ASCII grid preview with local PNG overlays, XYZ and GeoTIFF conversion examples | General geographic coverage |
| Analysis | Single recorded track, adjustable playback, graphs and CSV export | Multi-aircraft scenario execution and analysis |
| Simulation | Separate static warehouse camera experiments | Versioned physics plug-in interface and full simulation performance |

The Unity demo replays recorded positions. Its timing and terrain benchmarks do not establish real-time fleet performance.

## Run the demo

### Downloads

1. Install [Git](https://git-scm.com/downloads) and [Unity Hub](https://unity.com/download).
2. Sign in to Hub and install **Unity 6.7 LTS (6000.7.0f1)** for your operating system and processor. Use the [Editor archive](https://unity.com/releases/editor/archive) if Hub does not list the pinned build. The [project version](SPUAS-Terrain-Check/ProjectSettings/ProjectVersion.txt) is authoritative.
3. Allow internet access on first open for Unity package resolution. The Editor demo needs no additional build targets, Python, Docker, map API key or Omniverse installation.

### Clone and open

```sh
git clone https://github.com/veerendra-saraswathi/spuas2.git
cd spuas2
```

1. In Unity Hub, choose **Projects → Add → Add project from disk** and select **SPUAS-Terrain-Check** inside the clone. It contains Assets, Packages and ProjectSettings.
2. Open the project with the pinned Editor. Wait for script compilation. In the Project panel, double-click **Assets → LuxembourgTerrain-ImportCheck**.
3. Select **Scene** and keep the main Unity Play button **off**. Choose **Tools → SPUAS → Luxembourg track preview**.
4. Click **Load recording CSV** and select [examples/luxembourg-30m-test.csv](examples/luxembourg-30m-test.csv) from the clone. Click **Frame track**, then **Reset**.
5. Set **Playback speed** to **30×** and click **Play recording (30×)** in the preview. When it finishes, scroll down to **Export validation CSV** and save to a separate file.

## Raster explorer

In the Unity Editor open **Tools → SPUAS → Raster explorer**. Switch between **2D map** and **3D terrain**. Drag the 3D view to rotate and click the surface to select a grid sample. Vertical scale changes only the display. Set it to 1× for natural relief.

The bundled [ASCII grid](SPUAS-Terrain-Check/Assets/Editor/Luxembourg.asc.txt) preserves the [terra elevation sample](spuas-geotiff/SOURCE.txt) at its original resolution. Its 95 × 90 cells include 4,608 measured values from 141 to 547 m and 3,942 missing values. The preview builds 8,835 triangles. Horizontal spacing in 3D is approximate. This preview leaves the separate replay scene unchanged.

| Search | Expected height |
|---|---:|
| North | 514 m |
| Central | 329 m |
| South | 260 m |

### Imagery overlays

Use **Tools → SPUAS → Raster explorer → Luxembourg**. Choose **Demo bands** to try the controls offline with six elevation bands, or save one of these NASA GIBS images locally and click **Import PNG**.

| Image | Use |
|---|---|
| [Terra MODIS true colour, 19 July 2022](https://gibs.earthdata.nasa.gov/wms/epsg4326/best/wms.cgi?SERVICE=WMS&VERSION=1.1.1&REQUEST=GetMap&LAYERS=MODIS_Terra_CorrectedReflectance_TrueColor&TIME=2022-07-19&STYLES=&SRS=EPSG:4326&BBOX=5.741666666666666,49.44166666666666,6.533333333333333,50.19166666666666&WIDTH=760&HEIGHT=720&FORMAT=image/png) | Compare land cover and terrain |
| [Blue Marble, August 2004](https://gibs.earthdata.nasa.gov/wms/epsg4326/best/wms.cgi?SERVICE=WMS&VERSION=1.1.1&REQUEST=GetMap&LAYERS=BlueMarble_ShadedRelief_Bathymetry&STYLES=&SRS=EPSG:4326&BBOX=5.741666666666666,49.44166666666666,6.533333333333333,50.19166666666666&WIDTH=760&HEIGHT=720&FORMAT=image/png) | Explore a historical composite with shaded relief |

Credit: NASA EOSDIS GIBS, NASA Worldview and NASA Earth Observatory. See [source requests and reference checksums](examples/luxembourg-imagery.txt). Images are downloaded separately. Keep a local copy for offline demonstrations.

1. Choose **Blend** and move **Overlay opacity** from 0% to 100%.
2. Choose **Split view** and move **Terrain on left**. Compare the same area in **2D map** and **3D terrain**. Check visually for shifts or flipped features.
3. Click **Verify PNG**. The 760 × 720 sample should report 547,200 matching pixels. This checks an in-memory encode/decode of the masked layer. It does not verify map alignment or the saved file.
4. **Save PNG** exports the masked image layer alone. To test disk import, use **Clear layer**, reimport the saved PNG and compare the same view.

For custom images, prepare a north-up WGS84 PNG covering exactly the current grid bounds. Width and height must use the same positive integer multiple of the grid dimensions, up to 4,096 pixels per side and 32 MiB. Use opaque pixels over valid elevations. The viewer masks missing elevations and assumes the supplied bounds are correct. It does not reproject imagery.

### Import a second grid

1. Click **Import ASCII grid** and open [examples/synthetic-hill.asc](examples/synthetic-hill.asc). These artificial elevations test missing data.
2. Search for `49.025, 6.025`. The centre should show **No data**.
3. Search for `49.035, 6.025`. The adjacent cell should read **150 m**. In 3D the mesh contains 24 vertices and 26 triangles.
4. Click **Luxembourg** to restore the default grid.

Use north-up WGS84 decimal degrees, square cells and heights in metres. Confirm the units and coordinate system before importing. Follow the six headers in the example in order, with one row per line starting at the north. Files are limited to 32 MiB and 1,024 cells per side. Grids above 65,536 total cells use 2D only. The importer reads ASCII grids directly. Convert GeoTIFF inputs first.

## Terrain atlas

In Edit mode choose **Tools → SPUAS → Terrain atlas**. The atlas contains three 9 × 9 windows from the [Luxembourg elevation raster](spuas-geotiff/SOURCE.txt).

1. Choose **Central → Centre sample → Pin as A**. The elevation is 329 m.
2. Select **North** for 514 m (+185 m), then **South** for 260 m (−69 m).
3. Click the 3D surface to select a grid sample. Drag to rotate. Check the selection in **2D grid**.
4. Use **Copy comparison** to copy coordinates and heights. **Clear A** ends comparison.

The default 6× vertical scale exaggerates relief. Set it to 1× for natural relief. Comparisons always use original heights. Horizontal spacing is approximate. The replay remains on Central.

### Inspect the replay mesh

With the import-check scene open, use **Tools → SPUAS → Terrain elevation** for the colour overlay. Choose **Inspect terrain** and Shift-click the mesh in Scene view for an interpolated ground height. The centre reads 329 m. The overlay uses the local range (200–351 m), while the atlas uses 200–520 m across all regions.

### Review a recording

In **Luxembourg track preview**, drag the timeline or a chart to pause at the nearest sample. Adjust **Chart height** to resize the graphs. The summary reports altitude above ground.

Reset and play the full example at a single speed. Export the validation report and choose **Tools → SPUAS → Validate demo export**. Select the exported CSV. The checker expects the original six-sample example and its filename.

## Verify the result

| Check | Expected value |
|---|---|
| Input | 6 samples over 0–300 s, 5 GPS fixes |
| Sample 3 at 180 s | Missing position, marker hidden, cumulative distance stays at 1,195.681 m |
| Sample 4 at 240 s | New segment at 30 m above ground, speed blank |
| Sample 5 at 300 s | 20 m above ground, battery 95%, cumulative distance 1,793.522 m |
| Full export | Six data rows marked `included` with playback rate `30×` |

Distance sums only consecutive valid fixes. The route across the missing interval is unknown. Use **Previous** and **Next** to inspect samples 2–4. The built-in **Load terrain anchors** example has a flat altitude profile. Use the supplied CSV for the 30 m peak.

## Architecture

```mermaid
flowchart TD
    A["Luxembourg OBJ + Unity scene"] --> D["Scene view"]
    B["Recording CSV"] --> C["Validate timestamps and GPS pairs"]
    C --> E["Split track at missing fixes"]
    E --> F["Align positions to the terrain mesh"]
    F --> D
    E --> G["Distance and speed"]
    G --> H["Preview timeline and graphs"]
    G --> I["Validation CSV"]
    J["Editor playback clock"] --> H
    J --> D
```

The [track preview](SPUAS-Terrain-Check/Assets/Editor/SpuasTrackPreview.cs) runs in the Editor. The mesh and example data are bundled. The Python conversion tools and warehouse experiments run separately.

## Technology stack

| Directory | Technology | Purpose |
|---|---|---|
| [SPUAS-Terrain-Check](SPUAS-Terrain-Check/) | Unity Editor, C#, OBJ, CSV | Terrain scene, playback controls, charts and export |
| [spuas-terrain](spuas-terrain/) and [spuas-geotiff](spuas-geotiff/) | Python, Pillow, pyproj, OpenUSD | Convert elevation grids and test mesh geometry |
| [spuas-unity-terrain](spuas-unity-terrain/) and [spuas-lod](spuas-lod/) | Python, OBJ, HTML | Terrain export and level-of-detail examples |
| [spuas-inspection](spuas-inspection/) and [spuas-lighting](spuas-lighting/) | Isaac Sim 5.1.0, OpenUSD, ROS 2 Humble | Optional static warehouse capture and replay experiments |
| [spuas-replay](spuas-replay/) | Python, NumPy, Pillow, HTML | Generate offline inspection pages from separately produced captures |

### Optional checks

With [Python 3](https://www.python.org/downloads/) installed, run the XYZ tests from the repository root. These use the standard library.

```sh
python3 -m unittest discover -s spuas-terrain -p test_terrain.py -v
```

For the optional GeoTIFF test on macOS or Linux, install the [OpenUSD tools](https://openusd.org/release/toolset.html) if `usdcat` is missing from your PATH. Use an isolated Python environment.

```sh
command -v usdcat
python3 -m venv .venv
.venv/bin/python -m pip install Pillow pyproj
.venv/bin/python spuas-geotiff/test_local.py
```

See [elevation provenance](spuas-geotiff/SOURCE.txt) for the terra example raster and checksum. See the [inspection guide](spuas-inspection/README.md) for the separate Linux RTX workflow. Generated capture runs and local caches are excluded.

## Using another recording

Use unquoted comma-separated numeric fields with a header. Times must be nonnegative and strictly increasing. Altitude is in metres above ground. Leave both coordinates empty when a fix is missing. Optional battery values range from 0 to 100.

```csv
time_s,altitude_m,battery_pct,latitude_deg,longitude_deg
0,20,100,49.82083333,6.1125
60,20,99,49.82083333,6.12083333
```

The preview is tied to the 9 × 9 Luxembourg grid. Coordinates outside that mesh are rejected. Exported validation reports have a different schema from input recordings.

## Troubleshooting

- **No cameras rendering** — Exit Unity Play mode and select the Scene tab. Use the preview window for playback.
- **Missing SPUAS menu** — Check the Editor version and the first red error in Console after package import finishes.
- **Play recording disabled** — Click Reset to return from the last sample to the start.
- **Track outside the view** — Reopen the import-check scene, reload the CSV and click Frame track.

[Scenario builder and four-vehicle example](docs/SCENARIO_BUILDER.md)
