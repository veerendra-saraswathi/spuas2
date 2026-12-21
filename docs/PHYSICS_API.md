# Physics API 1.0.0

The embedded Unity packages under `SPUAS-Terrain-Check/Packages` separate the contract (`com.spuas.physics`) from examples (`com.spuas.physics.samples`). They do not change the existing JSBSim fleet.

## Run the checks

From the repository root on the Mac with Unity 6000.7.0f1 installed, run `bash tools/test_physics.sh`. This builds separate assemblies and executes the contract tests outside Unity. To use another .NET 10 SDK installation, set DOTNET_ROOT to its root.

Open the checkout's SPUAS-Terrain-Check project in Unity. After package resolution and script compilation, select **Tools → SPUAS → Physics lab → Validate physics packages** in Edit mode. The expected Console result is `SPUAS physics 1.0.0 | PASS | 100 steps | 20 m | 9.99 Wh`. This is an in-memory test with no scene or terrain dependencies.

## Implement a model

1. Create a Unity package with a dependency on `com.spuas.physics` version `1.0.0`. Reference the `Spuas.PhysicsApi` assembly from your assembly definition. See the samples package for a complete example.
2. Implement IDynamics, IBattery or ISensor. Declare a literal ApiVersion matching the contract you tested. The Simulation constructor rejects missing models and any version mismatch, including a patch change.
3. Construct one Simulation per vehicle with mass (kg), effective drag area (m²), capacity (Wh) and the three models. Supply a normalized XYZW quaternion, local position (m), velocity (m/s) and remaining energy (Wh). Use System.Numerics vectors in the Unity local frame with Y up.
4. Call Step with the current state, world-frame force (N), torque (N·m), electrical load (W) and positive elapsed seconds. Pass Result.Next to the next step. TimeS starts at zero. Dynamics receives the start time, the altimeter samples the end state and the clock advances only after validation. Use stateless models because internal plug-in mutations cannot be rolled back.

The example uses a point mass with gravity, still-air quadratic drag and semi-implicit Euler integration. It preserves orientation and rejects nonzero torque. Use small time steps and check convergence. The battery integrates supplied power to a zero floor without cutting thrust. Altitude is height above the local origin. This example does not model ground clearance, attitude dynamics, sensor noise or hardware accuracy.

## Fleet preview

In Edit mode, open **Tools → SPUAS → Physics lab → Plug-in fleet preview**. Select 4, 8 or 16 vehicles. Start advances the simulation in 20 ms steps. Pause enables single stepping. Reset or a size change restores the initial 20 m height and 10 Wh per vehicle. The preview limits catch-up after an Editor stall to 250 ms. Use the simulation clock for comparisons.

Each vehicle runs its own sample models. Four vertical force settings repeat across groups and the electrical load increases by 6 W per row from 36 W. D1 should stay at 20 m while D4 climbs. D16 consumes more energy than D1. These are synthetic inputs for testing. The table runs separately from the JSBSim scene and measures no rendering rate.

## JSBSim fleet telemetry

Use **Tools → SPUAS → Physics lab → Fleet views (4 drones)** with the local JSBSim environment and the three external assets in the installation manifest. Each camera shows speed from the magnitude of the JSBSim velocity vector. The estimated battery percentage uses the ConstantLoad plug-in with a 10 Wh initial energy and illustrative loads of 36, 42, 48 and 54 W. It evaluates elapsed simulation time from zero, including the first half-second before the first sample. This value does not control the aircraft.

Nearest (view) measures the shortest 3D distance to another displayed drone, including local offsets and height differences. The four runs use the same stock scenario. These distances do not demonstrate independent coordination or collision avoidance.

### Live graphs

Fleet view charts D1. Select D1–D4 to show that vehicle's full history and enlarge its camera. New run clears all four histories. The shared 0–30 s axis starts receiving samples at 0.5 s. The plots use fixed ranges for this stock scenario. Values outside the labelled ranges clamp to the chart edge. Read numeric labels for exact values.

The display uses JSBSim altitude above ground and speed, estimated remaining charge and the nearest displayed distance. A nearly horizontal distance trace is expected for these offset copies. The graph texture refreshes after five new samples, on selection changes and at completion. All 1,476 matched samples per vehicle are retained in memory through the end of the run.

### Synchronized export (Python 3.10+ for verification)

Each successful **Fleet views (4 drones)** run writes telemetry.csv and telemetry.json together in a new SPUAS-Terrain-Check/Logs/Telemetry/fleet-… directory. Wait for **Saved** and use the path printed by the SPUAS export Console entry. A partial or stopped run produces no completed export. Logs are local and excluded from Git. Preserve the corresponding Editor.log before the next Editor session if verification will be needed later.

From the repository root run `python3 tools/verify_fleet.py PATH_TO_RUN_FOLDER`. Pass `--log PATH_TO_SAVED_EDITOR_LOG` for an archived run. Python checks the stock 1,476 timestamps and vehicle order, both formats, quaternion norms, velocity magnitudes, charge estimates, nearest displayed distances and local altitude. The log digest covers the in-memory numbers in CSV field order as little-endian binary64, including the vehicle ID. It verifies numeric fidelity, not authenticity or physical accuracy.

The JSON schema is spuas.fleet.v1. Each timestamp in simulation seconds has four rows (vehicle IDs 1–4). Positions in metres are Unity display coordinates including offsets, X east, Y up relative to the map centre elevation and Z north. Quaternion XYZW follows the displayed Unity rotation. Velocity components in m/s come from JSBSim. agl_m is JSBSim height above ground, map_clearance_m uses the displayed terrain, and altimeter_local_m is the ideal plug-in reading relative to the local origin. The battery and separation assumptions above apply.

### Repeatable Editor performance check

Use **Tools → SPUAS → Physics lab → Profile fleet twice** from Edit mode. Keep the Game view at Full HD and in focus. The command runs two stock four-vehicle trials with all five cameras, plots and telemetry. It locks view changes, waits two seconds after the first export, starts a new session and exits Play mode after the second export. Stop cancels the sequence. Normal Fleet views remains interactive.

On macOS, start `bash tools/mac_fleet_limits.sh 36 > /tmp/spuas-limits.csv` just before launch for roughly three minutes of five-second samples. Compare UTC timestamps to each SPUAS timing start and its P4i wall duration. Empty columns indicate unavailable values. These are system limits, not measured clock frequency, GPU utilization or temperature.

Each interval ends when all five cameras have reported a render in one frame. The first starts at the first matched batch. The timing log includes median, p95, p99 and maximum milliseconds, frames over 1/60 s, generation-zero collection count and flags for resizing or losing focus. pollPct measures synchronous telemetry polling including capture after the first batch. plotPct measures the plot refresh function. Neither measures asynchronous GPU work, full UI drawing or file serialization. Record both trials, including slow runs. A PASS checks data and render completion only.

## Synthetic altimeter test

Open **Tools → SPUAS → Sensor lab → Altimeter** in Unity Edit mode.
A test stand rises from 0 to 10 m, holds, then returns. The 20 s trace
includes both endpoints at 10 Hz. Blue shows reference height and amber
shows simulated readings. This standalone fixture uses ISensor 1.0.0 and
does not modify JSBSim, flight controls or the fleet CSV.

Select **Ideal** at sample 200 for 201 valid readings and zero error.
**Example** applies a +0.30 m offset and Gaussian noise with 0.15 m
standard deviation. Noise repeats per sampling interval for playback.
The fixture omits readings from 9.0 s through 10.9 s, leaving 181 valid
samples. Missing readings are represented outside the physics interface.
Mean error is measured minus reference. RMSE is root mean square error.
Both statistics omit missing readings.

Replay, pause or drag Sample. Export CSV includes rows through the current
sample. Missing rows keep the reference with empty reading and error fields
and valid=0. These parameters are illustrative and have no hardware calibration.

## Synthetic accelerometer test

Open **Tools → SPUAS → Sensor lab → Accelerometer**. This standalone
fixture leaves the altitude-only ISensor 1.0.0 contract and fleet unchanged.
The upright stand measures specific force in m/s². With **Ideal** selected,
check X and Z at zero and Y at +9.80665 during the first two seconds.
The stand applies one 2 m/s² sine pulse per axis over 2–4 s (X), 5–7 s (Y)
and 8–10 s (Z). The final two seconds are at rest.

Choose **Example** for illustrative X/Y/Z offsets of +0.12, −0.08 and
+0.05 m/s² and noise SD 0.06 m/s². The same noise sequence is reused
during replay. Bias and noise edits regenerate the entire trace.
Mean error is reading minus reference. The statistics include the cursor
sample. CSV export pauses playback and writes three rows per time point.
At 12 s there are 301 samples per axis and 903 data rows plus a header.
The fixture has fixed orientation and no hardware calibration.

## Synthetic gyroscope test

Choose **Tools → SPUAS → Sensor lab → Gyroscope**. The gyroscope and
accelerometer share one window. Switching instruments restores the selected
example. Export any readings you want to keep before switching.

The 12-second rotating stand shows angular rate in degrees per second.
In **Ideal**, all three axes start and end at zero. X turns during seconds
2–4, Y during 5–7 and Z during 8–10. Each sine cycle reverses direction
halfway through. Its nominal amplitude is 30 °/s. The 25 Hz samples fall
just short of the peaks. Check zero RMSE on all three channels.

**Example** adds X/Y/Z offsets of +0.8, −0.5 and +0.3 °/s with repeatable
Gaussian noise of 0.35 °/s standard deviation. Adjust offsets independently.
CSV columns use deg_s for angular rate. Export at 12 s for 903 data rows.
This fixed test waveform is independent of vehicle state. It has no
hardware calibration, temperature model or sensor fusion.
