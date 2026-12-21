# Mission file preview

In Unity choose **Tools → SPUAS → Mission import preview**. The window starts with [four synthetic points](../examples/preview-mission.txt). Choose **Open mission…** to inspect a local file. Select an index in the table to highlight that point and inspect its flags and parameters. **Load example** restores the fixture. Cancel keeps the previous preview. A rejected file clears the preview and shows the error.

## Supported input

This read-only importer accepts a subset of the [QGC WPL plain-text format](https://mavlink.io/en/file_formats/). Use a QGC WPL 110 header, then 12 tab-separated fields per item in the order shown in the example. Use decimal points and finite numbers. The file limit is 4 MiB. Blank lines after the header are ignored.

- Indices start at zero and increase by one. Current and auto-continue are binary flags. At most one row may be current.
- Only waypoint command 16 is supported. The importer retains all four parameters. Unsupported commands reject the entire file.
- Latitude and longitude use decimal degrees. The [coordinate frame](https://mavlink.io/en/messages/common.html#MAV_FRAME) defines height in metres relative to mean sea level (0), home (3) or terrain (10). Heights retain their original reference. No conversion or implicit home selection occurs.
- The schematic uses approximate local coordinates. Longitude spans above 180 degrees show only the table. Points connected in file order do not establish a flyable path. The preview neither changes the scene nor executes a mission.

Run `bash tools/test_physics.sh` from the repository root for the C# checks. The bundled file is synthetic. Compatibility with a representative client-exported Mission Planner file remains to be checked.

## 3D terrain review

In the same window select **3D demo** for the synthetic Luxembourg route.
Press **Play**, drag the timeline to inspect a segment, and drag the map to orbit.
Switch to **Waypoint table** for original values. The 3D overlay supports up to
2,048 points on the bundled grid. It uses a local projection, cell elevations
for frame 10, and an explicitly supplied home elevation for frame 3. Enable
**Use home elevation**, enter metres above mean sea level and press **Apply**.
Frame 0 is already MSL. The display accepts resolved elevations from -1,000
to 30,000 metres. Outside and missing cells at waypoints are rejected.

A yellow cursor interpolates in file order for five seconds per leg. This is
presentation time. The overlay does not check intervening terrain, simulate
vehicle dynamics, evaluate command parameters or control the fleet.
