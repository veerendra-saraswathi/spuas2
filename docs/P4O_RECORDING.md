# Scene recording and review

In Unity, open Tools → SPUAS → Recording and replay. Open CSV and select
`examples/p4o-demo.csv`. This synthetic ten-second clip has two objects and 101 frames.
Play, pause, step and reset affect only the preview. The top view displays X and Z.
The source scene stays unchanged.

For a live recording, enter Play mode first. Select moving scene objects in the
Hierarchy, then click Record. Unity selects top-level objects, so selecting a
parent and its child together captures the parent. Stop and export CSV before
leaving Play mode, closing the window or recompiling scripts. Recordings are
kept in memory until exported. Use short clips. Reopen the saved file to review.

Run `python3 tools/check_recording.py path/to/recording.csv` from the repository root.
Elapsed seconds use Unity's scaled simulation time relative to capture start.
The Editor samples at most ten times per simulated second. Intervals can vary.
Object IDs are local to the selection. XYZ are Unity world units. Rotation uses
world quaternion XYZW. No sensor samples, asset identities or absolute timestamps
are inferred. The checker validates structure and quaternion norms, not physical
accuracy or continuity of the original session.

This Editor-only prototype addresses part of SOW 4.4 and 4.5. It does not provide
runtime simulation controls, full 3D playback, mission import or a compiled player.
Record Unity compilation, live capture, export and replay results before claiming acceptance.
