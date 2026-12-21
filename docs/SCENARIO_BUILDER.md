# Scenario builder

In Unity Edit mode, open **Tools → SPUAS → Scenario builder**. Choose **Demo 3D** for the four-vehicle example. Drag to orbit and click a label to inspect a vehicle. **True scale** and **Relief ×24** change the displayed vertical scale only. Switch to **2D placement** to edit the map.

Alternatively, select **Open…** and choose [luxembourg-demo.csv](../scenarios/luxembourg-demo.csv) to inspect four placements on the bundled elevation grid.

1. Click a coloured terrain cell to add a vehicle. Dark areas have no elevation. Click a marker to select it and Shift-click another measured cell to move it.
2. Edit starting height above the cell and battery charge. **Remove selected** deletes that placement from the working layout and renumbers the remaining vehicles.
3. **Step** advances the independent sample models by 20 ms. **Start** and **Pause** control the preview. **Reset** clears elapsed time. Edits restart the preview. The 2D markers show initial positions. In **3D preview**, enlarged symbols follow the simulated positions over the terrain. The numeric readout shows the selected vehicle's simulated state.
4. **Save copy** creates a new CSV in the checkout's scenarios directory and verifies it by reading it back. **Reload** restores that copy. Save before closing the window or recompiling. Runtime history is excluded.
5. To use another terrain, choose **Terrain…** or drop a compatible geographic ASCII elevation file on the map. Load the same grid before opening its saved layout. A SHA-256 fingerprint checks exact file bytes, including line endings.

The version 1 layout stores a zero-based cell index in north-to-south row order, starting height in metres and starting charge in percent. The preview accepts up to 256 placements, one per measured cell, 0–1000 m above ground and 0–100% charge. These are prototype limits. Horizontal coordinates use a local approximation around the grid centre. The default sample preview runs point masses with fixed loads in an isolated Editor preview. Neither preview executes a mission or models terrain collisions.

## Live JSBSim preview on Mac

With JSBSim 1.3.1 in the checkout's `.venv-jsb`, choose **Demo 3D → Live JSBSim F450 (1–4)**. Alternatively, open a saved layout containing one to four vehicles and switch to **3D preview**. Select a label to inspect elevation, climb, roll, pitch and heading.

Each vehicle runs a separate F450 model at 500 Hz with a 90° initial heading, stabilization enabled and fixed 0.49 throttle for a climb demonstration. The builder displays 50 Hz samples from 0 through 29.50 s. Playback starts at zero and advances only when every stream has the next frame. **Pause** holds playback while data continues to arrive. **Step** advances 20 ms. **Reset** rewinds the buffer. **Replay** starts again after 29.50 s. Editing the layout, switching to 2D or stopping releases the streams.

The builder initializes JSBSim with the saved cell centre, terrain elevation and absolute starting altitude (ground plus saved height). The first reported coordinates must match within 0.0000001° and altitude within 1 cm. The view projects reported geodetic positions onto the local map. Each process uses a constant terrain elevation from its starting cell. The procedural models are enlarged and raised for visibility, with illustrative rotor motion.

Estimated charge starts at the saved percentage of an ideal 10 Wh pack. The builder integrates positive engine power across all four motors at 500 Hz. This estimate excludes electrical losses and auxiliary loads. It does not constrain thrust, even at zero charge.

Run `SPUAS_LIVE_TEST=1 bash tools/test_physics.sh` from the repository root to include a full four-process run.

## Fleet telemetry (M2)

Choose **Demo 3D**, then **Live JSBSim F450 (1–4)**. Demo 3D loads
luxembourg-profiles.csv (Takeoff, Hover, Climb, Land). This supersedes the
single climb demonstration described above. Version 2 adds the profile
column. Version 1 layouts still load as Climb.

Switch between **3D preview** and **Telemetry** during the same run.
Select a row to highlight that vehicle. Pause, step, reset and replay
share the same clock. Each graph rescales to the displayed history.
Height is relative to the initial cell. Speed includes north, east and
vertical velocity. Nearest distance is Euclidean in the local grid with
true vertical scale. The table uses kilometres and the plot uses metres.
A single vehicle has no neighbour. Estimated charge assumes an ideal pack.

**Export CSV** saves synchronized frames from zero through the current
playback position, ordered by time then vehicle. At 29.50 s four vehicles
give 5,904 data rows plus a header. The nearest ID and distance are empty
for one vehicle. Coordinates are geodetic degrees. Orientation is the
simulator's roll, pitch and heading in degrees. Contact is a gear flag.

## Region selection

Save any edited layout before applying updates. Run `python3 tools/india_terrain.py`
from the repository with NumPy and Pillow installed. An optional local masked
GeoTIFF or ZIP can replace the download. The output is results/India.asc.
The Scenario builder's Regions menu discovers results/*.asc on each opening,
except files ending in -original.asc. It also includes the bundled Luxembourg
terrain. Terrain… opens another compatible grid. The last opened path is stored
per project. Each switch starts a fresh layout. Saved layouts require their
original terrain fingerprint. Lux demo still uses Luxembourg.

This is a coarse standalone overview. Regions are displayed one at a time.
Source masking determines coverage and may leave edge gaps. The separate
mission preview retains its Luxembourg fixture.
