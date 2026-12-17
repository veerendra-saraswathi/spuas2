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

Each vehicle runs the same stock F450 launch in a separate process at 500 Hz. The builder displays 50 Hz samples from 0.50 through 30.00 s. Playback starts at zero and advances only when every stream has the next frame. **Pause** holds playback while data continues to arrive. **Step** advances 20 ms. **Reset** rewinds the buffer. **Replay** starts again after 29.50 s. Editing the layout, switching to 2D or stopping releases the streams.

The saved position anchors each track in Unity. Height changes are relative to the first sample. Horizontal offsets integrate east and north velocity by the trapezoidal rule. The saved location, altitude and battery do not initialize the stock simulator. Charge stays at its configured value. The procedural models are enlarged and raised for visibility, with illustrative rotor motion. The overview covers many kilometres, so small displacements are easiest to see in the telemetry.

Run `SPUAS_LIVE_TEST=1 bash tools/test_physics.sh` from the repository root to include a full four-process run.
