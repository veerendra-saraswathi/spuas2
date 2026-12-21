# SPUAS2 | P5.1 requirements and MVP gap assessment

**Review date** 17 December 2026 · **Inventory revision** `d13f999` · **Branch** `feat/unity-physics-fleet`

**Decision:** Continue the macOS MVP. Hold the GPU booking until a second checkout can reproduce the demonstration and the benchmark workload is agreed. Windows 10/11 support remains open for delivery. Revisit it after the internal MVP or earlier if the client requests it.

## Basis of review

Source: RCI, *1st Article detailed(3).docx*, Problem 5, “Unmanned Aerial Systems (UAS) Simulation Platform”, pp. 6–8, §§1–9. The supplied SOW sets a 9–12 month schedule. It does not define a separate MVP score, a minimum qualifying swarm size or an FPS aggregation rule.

This assessment uses the supplied terminal inventory, Unity screenshots, recording results and development history. The revision identifies the inventory date. Earlier measurements have no verified run-to-commit mapping. A complete source inspection and witnessed acceptance test remain outstanding.

**Status key:** Demonstrated = observed for the stated case only. Partial = evidence covers some of the requirement. Unverified = insufficient evidence to decide. Deferred = planned later. Optional = excluded from required delivery. No percentage weighting is assumed.

## Evidence register

| ID | Observation | Scope and limitation |
|---|---|---|
| E1 | Git reported local and remote-tracking heads at d13f999, 155 tracked files and untracked `imagery/`. The two tracked docs were [Recording](../P4O_RECORDING.md) and [Technical references](../research/TECHNICAL_REFERENCES.md). | The working directory includes local files beyond the tracked revision. |
| E2 | Unity 6000.7.0f1 (ea2b73bb28cf), JSBSim pinned at 1.3.1. Python discovery ran 32 tests in 0.327 s, all passing. | Python tooling evidence. Unity API coverage and a clean installation have separate acceptance checks. |
| E3 | The 17 December Unity Console showed 58,081 XYZ points and a completed 30 s P4i run with 4 stock F450 instances, 5 cameras, 5,904/5,904 samples, 9,022 reported frames and 305.5 reported FPS at 1920×1080. | Mac Editor, visual offsets, visual-only terrain, after local imagery restoration. The application timer definition needs review. |
| E4 | The demo CSV round trip retained 202 rows with no numerical mismatches under the applied tolerance. The live CSV passed the structure check for 416 frames and 2 objects. Both objects had changing XYZ values. | Two different tests. The live file has 832 rows. Matching motion ranges do not establish independent behaviour. |
| E5 | Earlier GIS and rendering evidence includes [P4g–P4i results](../../results/unity/p4g-p4i-validation-2026-12-16.txt) and [benchmark summary](../../results/unity/benchmark-summary.csv). | Earlier P4i run reported 271.7 FPS. Keep it separate from E3. |
| E6 | A two-artifact evidence ZIP passed archive checks. The export utility was committed at d13f999. | Archive integrity alone cannot authenticate a run. The inventory does not establish S1.a or S2 ingestion. |

## Requirements matrix

The row suffixes below are local tracking IDs. The numerical prefixes correspond to SOW sections. The evidence column identifies what a reviewer can check today. The final column states what is still needed for closure.

| ID | SOW item | Status | Evidence and next review |
|---|---|---|---|
| 1–2 | Real-time geographic environment and compatibility with existing Unity work | Partial | E2–E3 show Unity execution. Confirm interoperability with a client-provided Unity project and the geographic accuracy criteria. |
| 3-A | Scene generation from raster and vector GIS sources | Partial | E3 and E5 cover raster/elevation work. Vector input evidence is outstanding. |
| 3-B | Group coordination | Unverified | E3 covers four visually offset runs. No independent coordination acceptance record was supplied. |
| 3-C | Deployment at the user location | Unverified | Obtain an installation record and site acceptance result. |
| 4.1-A | GeoTIFF, Shapefile or XYZ elevation import | Demonstrated | E3 shows XYZ loading. Record the supported formats explicitly. The SOW uses “or” here. |
| 4.1-B | Latitude/longitude georeferencing and named search | Partial | Earlier GIS demonstrations were reported. Capture a repeatable search and a comparison against known coordinates. |
| 4.1-C | Dynamic level of detail | Demonstrated | E5 records six transitions for one terrain case. Preserve the dataset identity with the next result. |
| 4.2-A | Create and manage variable-size groups | Partial | E3 shows a fixed four-instance demonstration. User-configurable group management remains unverified. |
| 4.2-B | Mission scripting, formations and behaviours | Unverified | No complete client-facing demonstration was supplied. |
| 4.2-C | Inter-object and terrain collision detection and avoidance | Unverified | E3 explicitly states visual-only terrain. No acceptance evidence was supplied. |
| 4.3-A | Versioned C# interface for configuration, updates and controls | Unverified | E2 identifies an engine dependency. Obtain a published interface contract and API test report. |
| 4.3-B | Sensor simulation | Unverified | E3 establishes rendered views only. Sensor model coverage and validation are unresolved. |
| 4.3-C | Managed DLL or Unity Package loading | Unverified | Require a documented plug-in installation and compatibility result. |
| 4.4-A | Scenario builder with terrain placement, object placement and parameter editing | Unverified | An Editor hierarchy screenshot establishes selection only. Demonstrate the user workflow. |
| 4.4-B | Start, pause, step, reset, replay and record | Partial | E4 supports capture and export. Verify each control separately for simulation and preview. The replay window shows an X–Z view. |
| 4.4-C | Live plots of altitude, speed, battery, inter-object distance and sensor data | Partial | E3 shows altitude labels. CPU/RAM plots are separate. The requested live plots remain unverified. |
| 4.5-A | CSV or JSON logs with time, position, orientation and sensor data | Partial | E4 covers elapsed time, XYZ and quaternion fields. Sensor fields are absent from the reviewed CSV format. |
| 4.5-B | Common-format mission import | Unverified | Recorded CSV replay does not demonstrate mission import. |
| 5-A | At least 60 FPS with swarms on a mid-range GPU, RTX 3060 or better as the example | Unverified | E3 is an Editor observation on different hardware. See the performance review below. |
| 5-B | Scalability and future extension | Unverified | Require evidence across multiple group sizes and an extension example. |
| 5-C | Learnability for users with basic Unity and Windows experience | Unverified | Record a walkthrough by a representative user without developer intervention. |
| 5-D | Windows 10/11 support | Deferred | Internal scheduling decision. Keep open for final delivery unless the client approves a scope change. |
| 5-E | Linux build | Optional | No current MVP commitment. |
| 5-F / 8 | Comprehensive API documentation and strict plug-in version compatibility | Unverified | E1 lists no dedicated API reference. Verify documentation and version checks together. |
| 6-A | Complete source and compiled builds | Partial | E1–E3 show source and Editor execution. Verify a clean installation and distributable build. |
| 6-B | User guide, developer API reference and plug-in tutorial | Partial | E1 provides a recording guide and bibliography. Complete the three delivery documents. |
| 6-C | Sample aerodynamic and battery-consumption plug-ins | Unverified | No separately loadable sample packages evidenced. |
| 6-D | API unit tests and benchmarks for various group sizes | Partial | E2 and E5 show general testing and measurements. Obtain API-specific coverage and comparable runs at multiple sizes. |
| 8 | Open GIS data and Unity compatibility | Partial | E3 depended on a local image. Verify dataset origin, attribution, permitted use and availability on another machine. |

**Administrative review (§§7–9):** Track the schedule separately from functionality. Maintain prior-work evidence, proposed engineers’ CVs and experience, collaborators and willingness to work on-site for the full project in the controlled submission pack. Keep personal CVs outside the public repository.

## P5.2 | Reproduce the Mac demonstration

1. Record the full Git revision, Unity version, Python version and installed dependencies. Check a fresh checkout without changing the working project.
2. Document each external asset below with its verified source, release, checksum, acquisition or conversion steps, attribution and distribution decision. Supply a private provisioning procedure where necessary.
3. Confirm that a new checkout can load the assets and start the review without absolute paths to the original workspace. Retain the log and document any manual prerequisite.
4. Save the Python test summary and the separate Unity runtime result. Record failures as well as successful attempts.

| Local dependency | Current observation |
|---|---|
| `imagery/Luxembourg/Luxembourg-Terra-2022-07-19.png` | A missing path previously interrupted initialization. The subsequent run succeeded after restoration. The inventory still reports the imagery directory as untracked. |
| `SPUAS-Terrain-Check/Assets/LuxembourgGLO30.xyz` | Local terrain file excluded from Git. Confirm origin and matching Unity metadata before handoff. |

## P5.3 | Performance review and rental decision

**SOW minimum:** ≥60 FPS with swarms on a mid-range GPU, with RTX 3060 or better given as an example. Section 6 also requires benchmarks at various swarm sizes.

**Clarify before acceptance:** Agree the qualifying scenario and group sizes, build type, resolution, graphics settings, duration, timing interval, FPS statistic and treatment of repeated runs. These details are proposed review fields. The SOW gives no fixed values for them beyond the stated threshold and hardware description.

**Timing discrepancy:** E3 reports 9,022 frames over 30 simulated seconds and 305.5 FPS. Dividing by 30 gives 300.7 frames per simulated second. The two figures may use different clocks. Check the actual wall-clock measurement window and frame counter before quoting a sustained rendering rate.

**Book only when** the package is reproducible, the hardware and graphics environment can run the intended build, and the benchmark conditions are documented. Prefer a reference-class machine if available. A faster GPU result applies to the hardware tested. Jetson is outside the specified hardware requirement. Windows remains deferred for the internal MVP. An interim run on another OS cannot establish Windows support.

**Keep with each result:** revision, build ID, platform, GPU and driver, display settings, dataset identifiers, scenario identifier, workload size, elapsed wall time, rendered frames, reported FPS, raw log and verdict. Separate internal observations from client-witnessed results.

## Scope and next review

Retain the evidence exporter as an optional handoff mechanism. S1.a and S2 integration, Jetson and Omniverse are outside the named deliverables for Problem 5. Give them no SOW credit. Revisit a row when new test evidence or client clarification is available. Preserve the earlier result and its limitations. Do not derive a completion percentage from these rows without agreed weights.

### Four-drone timing check (P4i)

Fleet Views counts a frame once all five camera callbacks occur in the same Unity frame. The wall clock starts when Unity processes the first matched telemetry batch and ends on the final complete camera set for a successful run. Startup is separate. This measures camera callbacks, not display refresh or physically presented frames.

Run `python3 tools/unity_benchmark.py SPUAS-Terrain-Check/Logs/Editor.log --csv /tmp/spuas-fps.csv` after a new run. The report divides complete frames by wall seconds and checks the logged FPS to its displayed precision. Exit code 2 indicates invalid or inconsistent timing. Earlier logs without wall time remain unverified. A consistent calculation alone does not establish SOW performance acceptance.

### Section 4.3 and 6 prototype update

[Physics API 1.0.0](../PHYSICS_API.md) adds a configuration and step contract, strict version checks, basic aerodynamic and battery examples and one ideal altitude sensor. The standalone suite passed 17 checks. The assemblies and Editor check compiled separately against Unity references. Unity package resolution and runtime execution remain unverified. The examples are independent of the existing fleet. Broader sensor coverage, integration and model validation remain open.

### 18 December 2026 · Unity 6.7 Editor verification on Intel Mac

Unity Hub opened the separate checkout after the sandboxed batch launch failed to bind the package manager socket. Unity resolved both embedded packages. The Editor log recorded `SPUAS physics 1.0.0 | PASS | 100 steps | 20 m | 9.99 Wh`.

The plug-in fleet preview showed 16 live rows. After pausing and stepping, the clock read 7.08 s at step 354. D1 showed 20.00 m and 9.9291 Wh. D16 showed 26.61 m and 9.7522 Wh. The standalone suite passed 30 checks including 1,500 steps per group size (4, 8, 16). The separate Python suite passed 33 tests.

This partially addresses §§4.2–4.4 and 6. The preview uses independent sample models with fixed inputs. Coordinated flight, integration with the 3D fleet, live plots, broader sensor models and the §5 FPS benchmark remain unverified.

### 18 December 2026 · Four-camera telemetry plus fleet overview

Mac Unity Editor, 1920×1080. The updated P4i run completed 5,904/5,904 samples. Unity reported 1,559 complete five-camera frames over 29.587001482 wall seconds (52.692 FPS calculated, 52.7 displayed). This is below 60 FPS. The functional PASS covers sample and camera completion only. The reference hardware benchmark remains open.

D1–D4 ended at estimated battery levels of 97.00%, 96.50%, 96.00% and 95.50%. Nearest displayed distances were 85.00, 85.00, 85.12 and 85.12 m respectively. The [measurement definitions](../PHYSICS_API.md) cover the fixed loads and display offsets. Numeric readings partially cover §4.4. Live time-series plots remain open.

### 18 December 2026 · §4.4 live plots

The Mac Editor displayed all four D1 graphs during the stock four-drone run. The implementation stores all matched samples, reuses a texture and GUI styles, and disables HDR and occlusion culling for the five unlit views. See [plot scales and selection](../PHYSICS_API.md#live-graphs). Sensor-specific plots remain open. Standalone checks passed (40 C# and 33 Python). History reset was unit tested. The repeat used the Physics lab menu, leaving the in-panel restart action unverified.

| 1920×1080 Mac Editor | Samples | Complete frames | Wall seconds | FPS |
|---|---:|---:|---:|---:|
| Graphs enabled | 5904/5904 | 1733 | 29.598187003 | 58.6 |
| Graphs enabled, repeat | 5904/5904 | 1065 | 29.585700811 | 36.0 |

Both rates reconcile with the frame counts. Neither meets 60 FPS. The variation prevents attributing a speedup to the rendering changes. Profile frame times under controlled load before claiming a gain.

### 18 December 2026 · §4.5-A synchronized log test

The Mac Editor P4i run produced 5,904 records (four vehicles × 1,476 timestamps from 0.50 to 30.00 s). CSV and JSON matched all 18 fields and the live numeric SHA-256 digest `3ee45bc11f4d7e5eca6b8f1d0b5a2471a7c02158936925ff58ae99bd32cc3095`. See [export verification](../PHYSICS_API.md#synchronized-export-python-310-for-verification). This demonstrates export for the stock scenario and an ideal local altimeter. Mission import remains separate.

The same run counted 611 five-camera frames in 29.573602464 wall seconds at 1920×1080 (20.7 FPS). Capture runs inside the timed interval. Hashing and file writing start after timing stops. This run falls below the 60 FPS requirement. The cause of variation remains unverified.

### 18 December 2026 IST · §5 paired performance profile

[Frame timings](../benchmarks/2026-12-18-fleet.log.txt) and [macOS power limits](../benchmarks/2026-12-18-limits.csv) use UTC. Both Unity 6.7 Editor trials used the Radeon Pro 5300M, Ultra quality, VSync 1, five cameras and 1920×1080. No resize or focus loss was recorded.

| Trial | FPS | Median ms | p95 ms | Max ms | Over 16.67 ms | CPU speed limit samples |
|---|---:|---:|---:|---:|---:|---:|
| First | 43.2 | 18.47 | 48.81 | 167.04 | 818/1278 | 28–35% |
| Repeat | 15.9 | 27.44 | 92.88 | 2089.52 | 449/457 | 24–26% |

Both exports matched the prior 5,904-row digest. The render window begins on receipt of the first matched batch, so delayed initial delivery can shorten the measured window. Polling and graph refresh together consumed 1.22% and 1.02% of the measured windows. The system limits decreased alongside throughput, but the data cannot establish a thermal cause or isolate GPU and Editor delays. Neither trial meets 60 FPS. Repeat after power limits recover, with CPU and GPU profiling, before attributing the difference to software changes.

### 18 December 2026 · §4.5-B mission import preview

Partial. The Unity 6.7 Editor opened a [four-waypoint WPL 110 fixture](../examples/preview-mission.txt). Selecting row 2 highlighted the matching point at 30 m relative to home. The [supported subset](../MISSION_IMPORT.md) includes command 16 and frames 0, 3 and 10. Sixteen new C# checks cover valid and rejected input. The full run passed 63 C# checks and 34 Python tests. The preview remains separate from simulation execution. A representative external Mission Planner export has not been verified.

### 18 December 2026 · §4.4-A scenario builder

Partial. In Unity 6.7 on Mac, four vehicles were placed on the bundled elevation grid. Save and reload preserved D4 at 35 m above a 317 m cell and 75% charge. One 20 ms sample step displayed 352.00 m and 7.4997 Wh. The [builder guide](../SCENARIO_BUILDER.md) links the tested layout. The suite passed 79 C# checks and 34 Python tests. Map placement and sample physics were exercised. Dragging a separate terrain file and driving the 3D scene from the layout remain unverified.

### 18 December 2026 · §4.4-A 3D layout preview

Partial. Unity 6.7 on Mac displayed D1–D4 over the bundled Luxembourg grid in [Demo 3D](../SCENARIO_BUILDER.md). At true scale, Step advanced 20 ms. Start and Pause reached 0.90 s with D4 at 352.12 m and 74.87% charge. Reset and Relief ×24 restored the initial display of 352.00 m and 75%. The suite passed 90 C# checks and 34 Python tests, including checks of all four initial positions and battery values. The Editor projects symbols over a terrain mesh using sample physics. Driving the JSBSim fleet from this layout remains open.

### 18 December 2026 · §4.4-A live F450 scenario preview

Partial. Unity 6.7 on Mac displayed four selectable 3D models in [the scenario builder](../SCENARIO_BUILDER.md) and logged 1,476 common frames from four JSBSim 1.3.1 processes. D4 rose from 352.00 m to 373.45 m at playback time 5.00 s. Reset followed by Step showed 352.00 m at 0.02 s. The live suite passed 96 C# checks and 34 Python tests. The saved placements anchor relative motion in Unity. Simulator initialization from the layout and battery coupling remain open.

### 18 December 2026 · §4.4-A geographic initialization

Partial. Four independent JSBSim F450 models reported the expected Luxembourg cell centres and starting elevations of 440, 440, 381 and 352 m. The live run passed 103 C# checks including initial position, rejection of a mismatched location and energy draw. All 34 Python tests passed. Unity reset D4 to 49.6208333° N, 6.0958333° E, 352.00 m and 75.00%. At 0.62 s the ideal charge estimate was 74.57%. The [builder guide](../SCENARIO_BUILDER.md) describes the fixed climb settings, constant local terrain elevation and limits of the energy estimate.

## 22 December 2026 | Mac Editor follow-up

The saved Luxembourg demo displayed four JSBSim profiles through 1,476 common
frames at 29.50 s. The telemetry panel showed height above the start cell,
3D speed, climb rate, estimated charge and nearest neighbour distance. The
landing profile indicated gear contact. Elevation, Satellite and Blend each
retained a 30-render timing result. The Hyderabad detail grid loaded with
601 × 601 samples and the named search displayed 504 m at the selected cell.

- 4.1-B remains partial. Offline city lookup and coordinates were observed.
  Independent geodetic accuracy is open.
- 4.4-A moves to partial. Loading and terrain selection were observed.
  Confirm creating, editing, saving and reopening a new layout.
- 4.4-C and 4.5-A remain partial. Vehicle telemetry is present. Sensor
  channels and validation are still open.
- 5-A remains unverified. Preview method timings exclude the full frame.
  Editor redraw measurements do not establish displayed FPS on target hardware.

### Repeatable capture

In Scenario builder, save changes first. Choose **Lux benchmark** and keep
the 3D view visible and unchanged until Replay appears. This loads the saved
four-profile fixture with Elevation. Allow two seconds for summary generation.
Use the newest directory in results/fleet-runs. Each run includes environment
details, redraw timestamps and preview dimensions, synchronized telemetry,
resource samples and a JSON summary. A cancellation is recorded separately.

Editor redraw rate uses the intervals from the first redraw with available
data through the last redraw. Multiple redraws of one physics state are
expected. Skipped visible states are distinct from missing telemetry.
CPU and RSS cover the Unity process only. CPU can exceed 100 percent.
GPU readings cover each device across applications. Missing counters are
unavailable. A capture PASS checks log order, count, finite values and draw
completion. It does not certify flight accuracy, GPU presentation or SoW acceptance.
