# Phase 3 — Simulated CNC telemetry and fault dataset

Open **Assets/Scenes/CNCDigitalTwin.unity** in Unity **6000.3.24f1**, enter Play Mode, and press **Start**. The sensor panel displays synthetic readings and demonstration thresholds. The machine remains an educational simulation with no industrial safety validation.

## Inject a fault

Choose a scenario in **Fault injection**, set the severity, and press **Inject**. The card shows the active injected ground-truth label and the applied and target severity. Changing the slider while a fault is active updates its target. Selecting **Normal operation** and pressing **Inject**, or pressing **Clear**, returns to the normal scenario. Clear removes the injected effect immediately. Existing heat, tool damage, and coolant loss remain in the process state.

**Reset** preserves the Phase 2 stop, axis home, spindle pose, cycle counter, and 2,400 RPM setpoint behavior. It also clears the scenario, restores ambient spindle temperature, 2% wear and 95% coolant with the default settings, and reseeds the noise generator. Live recording remains in the same session across Reset. The logger preserves sample indexes and reports the changing machine state.

The warning panel summarizes the highest per-reading threshold. An injected label and the threshold state can differ because fault symptoms develop gradually. The indicators do not change the motion controller state or act as safety interlocks.

## Sensor model

**CncSensorModel** runs at a fixed 0.1-second simulation step. The live simulation supplies actual spindle speed and engagement from the controller. The batch generator supplies the same spindle ramp and engagement curve with scheduled starts, speed changes, and stops. The curve is active from approximately 2.15 to 6.8 seconds of each nine-second machining cycle. It tapers at entry and exit and varies across the pass. The scene's **CncTelemetry** Inspector component exposes material load, ambient temperature, initial wear and coolant, thermal constants, fault ramp time, wear and coolant rates, noise scale, and seed.

The simplified equations below use **s** for actual RPM divided by 6,000, bounded to [0, 1]. **L** is engagement × material load while spinning, **w** is tool wear divided by 100, and **d** is the bounded coolant deficit (50 − coolant %) / 50. Fault multipliers **H**, **B**, **W**, **O**, and **K** are the current applied severity of overheating, bearing degradation, excessive wear, motor overload, and coolant loss respectively. Only one scenario is active. Its applied severity moves toward the target by 0.1 / ramp time per step. Default full-scale ramp time is 14 seconds.

| Reading | Model and simulated bounds | Warning / critical |
| --- | --- | --- |
| Temperature (°C) | First-order approach to ambient + 14s + 22L + 52H + 11B + 17O + 34d(0.35 + L) + 6wL with the spindle running. With the machine stopped it approaches ambient. Default heat/cool time constants are 24/32 seconds. Output clamp 0–150 °C. | ≥60 / ≥78 °C |
| Vibration RMS (mm/s) | 0.35 + 1.25s + 1.35L + 7.2B + 3.8wL + 0.9O; stopped baseline 0.06. Output clamp 0–20 mm/s. This is a synthetic RMS proxy, with no raw vibration waveform. | ≥3.5 / ≥6 mm/s |
| Actual spindle speed (RPM) | Controller ramp of 2,400 RPM/s toward the active command, with 0 RPM at Stop, Emergency, or Reset. Range 0–6,000 RPM; command range 500–6,000. | Live reference channel. Ramp transients are expected. |
| Motor current (A) | 2 + 6s + 8L + 24O + 3B + 4wL while spinning; zero when stopped. Output clamp 0–45 A. | ≥15 / ≥23 A |
| Tool wear (%) | Increases by L × [wear rate × (0.55 + s) × (1 + d) + 4W] percentage points per second. Default wear rate 0.12. Bounded to 0–100%. | ≥45 / ≥75% |
| Cutting force (N) | L × (145 + 230s + 480w + 55d); zero without engagement. Output clamp 0–1,200 N. | ≥490 / ≥650 N |
| Coolant level (%) | Falls by coolant rate × L + 4.5K percentage points per second. Default coolant rate 0.10. A leak can continue while stopped. Bounded to 0–100%. | ≤30 / ≤15% |

Temperature, vibration, current and force have bounded, seeded uniform innovations blended with 69% of the previous noise. Base amplitudes are 0.55 °C, 0.23 mm/s spinning or 0.025 idle, 0.38 A while spinning, and 16L N. The amplitude multiplies the Inspector noise scale. RPM, wear and coolant are reported directly from their simulated states. The coefficients and thresholds are illustrative. They do not describe a calibrated machine. Wear and coolant loss intentionally progress on a demonstration time scale.

## CSV export and safe grouping for ML

Play Mode automatically writes a new pair of files under **Application.persistentDataPath/CncTelemetry/live-&lt;id&gt;**. Adjust the sampling interval in the **CncTelemetry** Inspector component. It defaults to 0.5 simulation seconds and is rounded to the nearest 0.1 seconds, with a 0.1-second minimum. The timestamp is the session's UTC start plus simulated elapsed time. Pausing or changing Unity time scale therefore changes wall-clock throughput.

| File | Contents |
| --- | --- |
| measurements.csv | UTC timestamp, session ID, zero-based sample index, elapsed time, machine state, commanded RPM, actual RPM, all six other simulated readings, and cycle count. |
| ground_truth.csv | Session ID, sample index, injected scenario, and applied fault severity percentage. |
| sessions.csv | Batch-only provenance with per-session seed, planned scenario, material/ambient/initial conditions, RPM schedule values, injection time, target severity, interval, and duration. Injection time −1 denotes a normal-only session. |

Join the measurement and ground-truth tables on **(session_id, sample_index)**. Partition entire sessions into train, validation, and test groups before extracting windows. Keep adjacent windows from one session in the same split. Exclude labels, severity, and the provenance table from model inputs. Session ID and timestamps serve as join/order metadata. Treat elapsed time as metadata too because the generator uses scheduled injection windows. Use group-aware stratification by planned fault where possible. This dataset supports a synthetic diagnosis experiment. Remaining useful life and physical failure timestamps are unavailable.

### Generate another dataset

Run the editor with the following arguments from the project directory. Supply a new output folder for each export. The generator creates one grouped sequence per session, has no graphics dependency, and does not need Play Mode.

```text
Unity.exe -batchmode -nographics -quit -projectPath "<project root>" -executeMethod CncTwin.EditorTools.CncDatasetGenerator.Run -cncOutput "<new output directory>" -cncSessionsPerScenario 5 -cncSeed 31073 -cncSampleSeconds 0.5 -cncDurationSeconds 180 -logFile "<log path>"
```

The generator varies ambient temperature, material load, initial wear and coolant, speeds, duty timing, thermal constants, ramp time, severity, and sensor noise. Each faulty session starts normal, then transitions to its assigned scenario. The fixed epoch makes batch exports reproducible with the same settings in the same Unity runtime. Live scene sampling can differ at individual samples because it uses actual Play Mode frame timing.

## Preservation

The Phase 3 pre-change ZIP contains 239 files checked by SHA-256. The original conveyor scene, its scripts, sample scene metadata, project version, and package/build settings retain their original contents. The duplicate GUID in the original conveyor and sample scene metadata and the legacy conveyor Reset/slider defect are tracked in the earlier phase notes.

## Delivered dataset

**SampleData/CNCPhase03** was generated with master seed 31073. It contains 30 independent 180-second sessions, five for each planned scenario. There are 361 samples per session at 0.5-second spacing, including time zero, for 10,830 measurements and 10,830 matching labels. Normal rows include the lead-in before a fault is injected.

| Sample-level ground truth | Rows |
| --- | ---: |
| Normal | 4,312 |
| Spindle overheating | 1,237 |
| Bearing degradation | 1,187 |
| Excessive tool wear | 1,390 |
| Motor overload | 1,364 |
| Low coolant | 1,340 |

## Implementation files

- Updated **Assets/Scenes/CNCDigitalTwin.unity** with the telemetry component, dashboard and fault controls. The existing scene GUID was retained.
- Updated **Assets/CNC/CncMachine.cs** to expose cutting engagement and notify telemetry of Reset. Updated **CncDashboard.cs** to give the telemetry panel ownership of the actual-RPM display.
- Added **Assets/CNC/Telemetry/CncSensorModel.cs**, **CncTelemetry.cs**, **CncTelemetryPanel.cs**, and **CncCsvSession.cs** with Unity metadata.
- Added **Assets/CNC/Editor/CncDatasetGenerator.cs** and **CncTelemetryVerification.cs**. Updated **CncSceneBuilder.cs** and **CncPlayModeVerification.cs** in the same folder.
- Added the pre-change checkpoint, three CSVs, this document, and three Unity-rendered screenshots.

## Executed verification

Unity 6000.3.24f1 compiled the final scripts in batch mode, regenerated the CNC scene, executed the original conveyor and CNC Play Mode checks, and exited with code 0. See **Logs/phase-03-final.log**.

- The Phase 2 controls, emergency latch, Reset, spindle rotation, three axes, travel bounds and cycle count passed the regression checks. The original conveyor reproduced the existing Reset issue after a slider change.
- Independent same-seed models produced identical readings. Controlled comparisons verified heating, cooling, gradual severity changes, progressive wear, the five fault signatures, and warning thresholds.
- Play Mode opened the fault dropdown and exercised all scenario selections, severity changes, Inject, Clear and Reset. Normal operation warmed the spindle and changed all relevant measurements during cutting. Bearing degradation gave 8.70 mm/s and a **Critical** vibration indication in the captured run. After Stop, the spindle cooled and cutting force and motor current went to zero.
- The live session verifier checked 201 paired rows for header/schema, join keys, contiguous indexes, timestamps, intervals, ranges, and normal and bearing labels. The generated dataset passed the same pair validation for all 10,830 samples.
- The verifier found no missing CNC scripts or runtime null-reference errors. Normal and bearing-fault captures were inspected at 1920 × 1080, with an additional bearing-fault capture at 1024 × 768. Player builds and real-machine calibration remain outside this verification.

The final batch verification also regenerated and validated another 30-session export. A separate headless replay encountered a locked project, so byte-for-byte replay comparison after Unity shutdown remains unverified. The checkpoint audit confirmed the conveyor scene, scripts, metadata, packages and project settings retained their original hashes. Unity also updated local editor and generated IDE files.
