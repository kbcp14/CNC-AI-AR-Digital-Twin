# Phase 2 — CNC milling simulation

Open **Assets/Scenes/CNCDigitalTwin.unity** in Unity **6000.3.24f1** and enter Play Mode. The dashboard and machine are serialized in the scene and need no Inspector setup. The prototype uses simulated motion and readings for education and demonstration. It has no connection to industrial equipment and has not been validated as an industrial controller.

## Machine and controls

The vertical mill includes a base and enclosure, tinted protective glazing, guideways, a spindle motor and rotor, an end mill, a nested X table and Y saddle, a Z head, an aluminium-coloured workpiece and clamps, a physical operator pendant, and a live status beacon. The model uses Unity primitives and CNC-specific URP materials. No external visual assets were imported. The pendant is a model. The on-screen dashboard handles the simulation controls.

| Control | Behaviour |
| --- | --- |
| Start | Starts from Stopped. The spindle ramps to the selected RPM before feed motion starts. A paused cycle resumes from its previous position. |
| Stop | Stops simulated spindle rotation and freezes the axes. It retains positions and completed cycles. |
| Emergency stop | Stops simulated motion immediately and latches the state. Start and Stop leave the latch in place. |
| Reset | Stops motion, clears a simulated fault or emergency latch, resets the cycle count and phase, restores the axes and spindle pose, sets the command to 2,400 RPM and leaves the machine Stopped. |
| Spindle setpoint | Selects 500–6,000 RPM. The actual RPM and setpoint appear separately on the dashboard. Dashboard updates synchronize the slider without invoking its callback. |

The approximately nine-second feed sequence positions the table, lowers the head, traverses two lanes, retracts, and returns home. The controller counts each completed cycle. The spindle rotates about its local Y axis. CNC X maps to Unity X, CNC Y maps to Unity Z, and CNC Z maps to vertical Unity Y. The simulation scale is 0.01 Unity units per simulated millimetre. Travel is clamped to X ±70 mm, Y ±40 mm and Z −75 to 0 mm. The cycle depicts cutting motion. The workpiece retains its original geometry.

## Files and maintenance

- **Assets/CNC/CncMachine.cs** owns machine state, simulated motion, travel limits and cycle counting.
- **Assets/CNC/CncDashboard.cs** binds the controls and displays live simulated telemetry. **CncCameraFraming.cs** adjusts the orthographic framing to fit the view.
- **Assets/CNC/CncFinish.asset** stores the scene's material assets. **Assets/CNC/Editor/CncSceneBuilder.cs** generates the machine, stage and dashboard using Unity Editor APIs. Use **Tools → CNC Twin → Rebuild CNC Scene** only to replace the saved CNC scene hierarchy deliberately.
- **Assets/CNC/Editor/CncPlayModeVerification.cs** contains the batch Play Mode checks.
- **Checkpoints/phase-02-before-cnc.zip** contains the pre-change source project, metadata, settings and documentation. Its 221 entries were compared against the original files by SHA-256. Extract it into a separate empty folder to restore the baseline.

## Original scene and GUID collision

The original **ConveyorDigitalTwin.unity.meta** and **SampleScene.unity.meta** both contain GUID **99c9720ab356a0642a771bea13969a05**. The original build entry also references this GUID. Phase 2 preserves both metadata files and the build configuration as requested. Open the CNC scene directly in the Editor. Resolve the collision separately before a player build and confirm the conveyor entry still resolves correctly.

## Verification procedure

The graphics-enabled batch verifier opens the original conveyor and then the saved CNC scene in separate Play Mode sessions. To rerun it, pass the project root to the installed Unity 6000.3.24f1 executable.

```text
Unity.exe -batchmode -force-d3d11 -projectPath "<project root>" -executeMethod CncTwin.EditorTools.CncPlayModeVerification.Run -logFile "<log path>"
```

The verifier exits the Editor itself. Add `-nographics` in place of `-force-d3d11` to exercise the controls without rendering screenshots. Use `RebuildAndRun` in place of `Run` only when the intention is to regenerate the CNC scene before testing.

## Executed results

Unity 6000.3.24f1 compiled the final scripts, regenerated the CNC scene, ran both Play Mode sessions, and exited with code 0. Evidence is in Logs/phase-02-verified.log.

- Conveyor Start, Stop and Emergency responded to their dashboard buttons. Moving the slider and pressing Reset reproduced the reported defect. The state returned to Stopped with an unexpected speed of 0 m/s. The original scene and scripts were preserved.
- CNC Start, Stop, Emergency and Reset responded to dashboard button events. The checks measured local spindle rotation and all three axis transforms, confirmed bounds throughout the run, counted a complete machining cycle, and inspected live dashboard text.
- Stop and Emergency held all moving transforms. Emergency blocked Start and Stop even when their listeners were invoked directly. Reset cleared the emergency latch and a separately injected simulated fault. It returned the axes and spindle to home, cleared the counter, and restored the 2,400 RPM setpoint without sending a slider event. A final check exercised Reset while running.
- No missing CNC scene scripts or runtime null-reference errors were observed. Standalone and Android player builds were outside the verification scope.
- Unity rendered Screenshots/CNCPhase02-Machine.png and Screenshots/CNCPhase02-Running.png at 1920 × 1080, and Screenshots/CNCPhase02-Running-4x3.png at 1024 × 768. The running dashboard was visually inspected at both sizes.
- After incidental editor and IDE files were restored, the CNC scene was the only pre-existing file that differed from the 221-entry checkpoint. Its original scene GUID was retained.
