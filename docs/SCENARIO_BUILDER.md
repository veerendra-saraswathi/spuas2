# Scenario builder

In Unity Edit mode, open **Tools → SPUAS → Scenario builder**. Choose **Demo 3D** for the four-vehicle example. Drag to orbit and click a label to inspect a vehicle. **True scale** and **Relief ×24** change the displayed vertical scale only. Switch to **2D placement** to edit the map.

Alternatively, select **Open…** and choose [luxembourg-demo.csv](../scenarios/luxembourg-demo.csv) to inspect four placements on the bundled elevation grid.

1. Click a coloured terrain cell to add a vehicle. Dark areas have no elevation. Click a marker to select it and Shift-click another measured cell to move it.
2. Edit starting height above the cell and battery charge. **Remove selected** deletes that placement from the working layout and renumbers the remaining vehicles.
3. **Step** advances the independent sample models by 20 ms. **Start** and **Pause** control the preview. **Reset** clears elapsed time. Edits restart the preview. The 2D markers show initial positions. In **3D preview**, enlarged symbols follow the simulated positions over the terrain. The numeric readout shows the selected vehicle's simulated state.
4. **Save copy** creates a new CSV in the checkout's scenarios directory and verifies it by reading it back. **Reload** restores that copy. Save before closing the window or recompiling. Runtime history is excluded.
5. To use another terrain, choose **Terrain…** or drop a compatible geographic ASCII elevation file on the map. Load the same grid before opening its saved layout. A SHA-256 fingerprint checks exact file bytes, including line endings.

The version 1 layout stores a zero-based cell index in north-to-south row order, starting height in metres and starting charge in percent. The preview accepts up to 256 placements, one per measured cell, 0–1000 m above ground and 0–100% charge. These are prototype limits. Horizontal coordinates use a local approximation around the grid centre. The preview runs point masses with fixed loads in an isolated Editor preview. It does not drive the JSBSim 3D scene, execute a mission or model terrain collisions.
