# Phase 4 — Industrial CNC dashboard

Open **Assets/Scenes/CNCDigitalTwin.unity** in Unity **6000.3.24f1** and enter Play Mode. Press **Start** to run the simulated CNC. Right-drag over the model to orbit, scroll to zoom, and use **Reset view** to recover the home framing. Use the trend arrows to select any live measurement. The trend shows the most recent 60 simulation seconds, so changing Unity time scale changes how quickly the graph fills in wall-clock time.

## Layout and architecture

- The left workspace combines the project and machine header, CNC viewport, trend plot, latest events and reserved AI fields. The visualization uses the existing procedural CNC geometry, cutting animation and studio lighting. The machine root remains independent of the dashboard and camera.
- The center rail retains all seven simulated measurements with units and the fault controls. These controls show the selected scenario and injected ground truth, together with target and applied severity.
- The right rail retains machine state, axes, cycle count, commanded spindle speed and machine controls. Actual RPM appears in the sensor rail. Operating duration accumulates while Running and clears on Reset.
- **CncTrendGraph** draws grid lines, thresholds and a measurement trace through uGUI mesh geometry. It retains 301 samples spaced 0.2 simulation seconds apart in one fixed-size circular buffer and reuses those readings when switching sensors. RPM is a live reference without alarm thresholds.
- **CncOperationsMonitor** acquires samples, tracks operating duration, and journals changes in machine state, injected fault, and sensor alert level. The journal stores up to 64 entries and displays the latest five with elapsed-time stamps. Persistent states produce one event per transition. The journal and graph continue across machine Reset so the operator can see the transition.
- **CncCameraFraming** owns viewport framing and the bounded zoom range. The dashboard has no AR package dependency. The AI panel displays six reserved fields with no inference output.

## Changed files

- **Assets/Scenes/CNCDigitalTwin.unity** and **Assets/CNC/Editor/CncSceneBuilder.cs** for scene generation and layout.
- **Assets/CNC/CncTrendGraph.cs**, **CncOperationsMonitor.cs**, and their Unity metadata for trends and events. **CncCameraFraming.cs** adds orbit, zoom and home controls.
- **Assets/CNC/Editor/CncPlayModeVerification.cs** and **CncTelemetryVerification.cs** extend the existing regression harness.
- **Checkpoints/phase-04-before-cnc.zip** is the pre-change snapshot. It contains 259 entries. The source and settings audit used SHA-256 comparisons.
- The existing machine, sensor equations, fault logic, CSV schema and dataset generator were retained. The legacy conveyor Reset behavior and scene GUID collision remain.

## Verification procedure

For the full graphics-enabled verification, run the Unity editor with the project closed in other Unity processes. Phase04 explicitly regenerates the CNC scene before running the tests.

```text
Unity.exe -batchmode -force-d3d11 -projectPath "<project root>" -executeMethod CncTwin.EditorTools.CncPlayModeVerification.Phase04 -logFile "<log path>"
```

The automated sequence exercises the original conveyor fixture, the Phase 2 motion controls, Phase 3 sensor and fault behavior, and the Phase 4 dashboard. The render captures use Unity's render pipeline with the dashboard framed at fixed output dimensions. Sensor readings and alert thresholds remain illustrative and have no industrial safety validation.

## Executed results

Unity 6000.3.24f1 compiled the final scripts and exited with code 0 after the automated Play Mode run. See **Logs/phase-04-final.log**. The first run is retained in **Logs/phase-04-verification.log**. It exposed a missing CanvasRenderer and an assertion limited to the five visible journal entries. The final run used the corrected renderer and bounded journal.

- The conveyor regression reproduced the pre-existing Reset/slider behavior. The original conveyor scene, metadata and scripts were preserved.
- Phase 2 checks exercised Start, Stop, Emergency and Reset, spindle rotation, X/Y/Z travel, completed cycles, and the RPM slider. The emergency latch blocked Start until Reset.
- Phase 3 checks exercised the five fault signatures, all injection controls, seeded sensor behavior, heating and cooling, tool wear and Reset. The live verifier validated 201 matching CSV measurement and label rows.
- Phase 4 checks verified history growth to the 301-sample limit, selection of all seven graph channels, camera orbit/zoom and the Reset View button, operating time, and journal entries for start, stop, emergency, injected fault, clear, critical readings and recovery. Alerts require three stable samples. Noncritical transitions have a per-sensor three-second interval to reduce chatter. The output contains no missing-script or null-reference errors in the final run.
- The warning, critical and recovery behavior was demonstrated by the live dashboard and captured outputs. A thin horizontal seam crosses the lower portion of the offscreen batch images. Interactive Game View screenshots and standalone player builds were outside this verification.

## Screenshots

| Scenario | File |
| --- | --- |
| Full dashboard and normal machining at 1920 × 1080 | Screenshots/CNCPhase04-Normal-1920.png |
| Normal machining at 1366 × 768 | Screenshots/CNCPhase04-Normal-1366.png |
| Bearing degradation and vibration trace at 1920 × 1080 | Screenshots/CNCPhase04-Bearing-1920.png |
| Bearing degradation and vibration trace at 1024 × 768 | Screenshots/CNCPhase04-Bearing-1024.png |
| Spindle overheating and temperature trace at 1920 × 1080 | Screenshots/CNCPhase04-Overheat.png |
| Emergency-latched state at 1920 × 1080 | Screenshots/CNCPhase04-Emergency.png |

No external model, floor texture or material asset was imported.

## Independent headless replay

The standalone Unity batch export ran with graphics disabled and exited with code 0. It generated 30 sessions and 10,830 paired rows. The SHA-256 hashes of measurements.csv, ground_truth.csv and sessions.csv matched the three Phase 3 originals. See **Logs/phase-04-headless-replay.log**.

After restoring incidental editor and IDE changes, the checkpoint audit showed only the CNC scene and four CNC source files had changed among pre-existing files. Original conveyor files, CNC sensor and controller code, dataset inputs, Unity packages and shared project settings matched their pre-change hashes. **Checkpoints/phase-04-complete.zip** captures the completed source, documentation and screenshots.
