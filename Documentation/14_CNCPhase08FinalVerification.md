# Phase 8 final verification and submission

## Release status

Development regression and Android build verification are complete. Physical AR validation is open. ADB exited 0 and listed no authorized device. Camera permission, native camera and plane tracking, anchor stability, touchscreen gestures, offline inference execution on Android, and device performance remain **pending**.

## Feature inventory

- Procedural vertical mill with enclosure, transparent guard, spindle, tool, X/Y/Z axes, motor, bearing housing, clamps, coolant and beacon. Start, Stop, Emergency latch and Reset act on the shared simulation.
- Seven virtual sensor channels, five gradual injected fault scenarios, bounded desktop graph history, threshold transitions and separate event history.
- Separate measurement, ground-truth and prediction CSV streams. Headless synthetic dataset retained with all Phase 5 models, evaluations and plots.
- Six-class logistic diagnosis and 30-second sustained-critical-event logistic warning. The fitted model runs in managed C# with a bounded causal feature window. Diagnosis drives a stabilized component highlight and an educational guidance lookup.
- Android ARCore placement and anchor lifecycle, scale and rotation gestures, AR status, safe-area mobile controls, camera-facing labels, and a clearly labeled editor simulation preview.

## Executed verification

| Check | Result and evidence |
| --- | --- |
| Phase 8 pre-change checkpoint | 394 entries matched the Phase 7 archive and current workspace SHA-256 values. Checkpoints/phase-08-before-final.zip. |
| Unity batch compilation and desktop Play Mode | Exit 0. Phase 2, 3, 4 and 6 pass markers. Motion and travel limits, controls, emergency latch, Reset, chart selection, bounded chart history, event transitions, model outputs and highlights verified. Logs/phase-08-desktop.log. |
| Sensor and fault regression | Seeded noise, gradual onset, load and cooling responses, and five fault signatures. Fault UI and sensor Reset exercised in Play Mode. |
| CSV regression | 201 matched telemetry and label rows. The live AI check observed 102 prediction rows and verified schema and an available prediction. |
| Python regression | Exit 0. Dataset, split, causal features, model loading and JSON tests passed. Held-out normal and bearing cases predicted their expected classes. Matplotlib's user cache could not be written. Scoring and validation completed. Logs/phase-08-python.log. |
| Python-to-Unity inference parity | Seven cases, all diagnoses agreed. Maximum absolute differences were 0 for features, 1.0200161 × 10⁻⁷ for diagnosis and 5.9155442 × 10⁻⁸ for warning. Tolerances 0.0002 for features and 0.00001 for probabilities. |
| AR editor simulation preview | Exit 0. Prefab instantiation, placement lifecycle, scale and rotation, repositioning, replacement, duplicate prevention, sensor updates, live bearing inference, component highlighting, guidance, early warning, HUD handlers, Emergency and Reset verified. Logs/phase-08-preview.log. |
| Script and runtime reference checks | No missing scripts or null-reference failures in tested CNC scenes and paths. Legacy editor warnings remain in logs. |
| Android APK build | Exit 0. Unity detailed build report confirmed the trained model asset was packed. Logs/phase-08-android.log. |
| APK inspection | Signature v2 verified using apksigner. aapt confirmed package, API levels, camera permission, portrait and ARM64. APK contains IL2CPP and Unity/Google ARCore native libraries. Logs/phase-08-apk-verification.log. |
| Physical AR | Pending. Logs/phase-08-adb.log contains an empty device list. |

## Android artifact and configuration

- **APK** `Builds/Android/CNC_AI_AR_DigitalTwin.apk`
- **Size** 39,580,994 bytes, up 16 bytes from the Phase 7 build.
- **SHA-256** `1277128E12598B0301B525A35264253ED9C64FDFBFBFCCE2152D6A25B97BFDD7`
- **App ID and version** edu.cnctwin.digitaltwin.ar, 0.1.0 (1).
- **Build** Unity 6000.3.24f1, URP, portrait, OpenGL ES 3, ARM64 IL2CPP, minimum API 25 and target API 36.
- **XR** AR Foundation and Google ARCore XR Plugin 6.3.5, XR Plug-in Management 4.6.1, XR Core Utilities 2.6.0. The Android builder includes only CNCDigitalTwinAR.

## Performance and optimization review

The prefab contains 83 MeshRenderer and 83 MeshFilter components in its serialized hierarchy. The presentation uses procedural primitive geometry and shared materials, with one directional light in the AR scene. Separate renderers support movement, guard toggling and per-component highlighting. The labels refresh text at 4 Hz and track view orientation per frame. The feature buffer is bounded at 11 entries. The IMGUI HUD has potential formatting/layout costs and the number of renderers and transparent guard can affect frame time. The package manifest includes inherited editor and optional packages such as Rider, collaboration, navigation and Visual Scripting. These have no required role in the inspected CNC scoring path and were retained to preserve the inherited project.

Phase 6 measured Windows Editor feature extraction and scoring at 0.0215 ms mean, with 0.0061–1.1846 ms observed. This Phase 8 regression logged a representative live score at 0.0159 ms and fixture timings of 0.0057–0.0113 ms. The individual readings do not establish a speedup. Android startup, frame time, memory, responsiveness and battery were not measured. With no device profile to justify a rendering or UI rewrite, Phase 8 retained runtime code and configuration.

## Preservation and known issues

- The original conveyor scene, scripts and metadata, desktop CNC scene, datasets and model exports match the pre-change archive. Incidental editor/build reserialization and test regeneration of the desktop scene were restored. The regenerated AR prefab and AR scene were retained as the Play Mode-verified inputs to the rebuilt Android player. The audit lists only those two source assets, refreshed screenshots and the APK as changed baseline files. Logs/phase-08-preservation.log records the paths.
- The conveyor Reset defect was reproduced again. Reset after changing the slider returns to Stopped with speed 0 m/s. The CNC has separate reset logic and passed its checks.
- The conveyor/sample metadata GUID collision persists. The independently opened CNC desktop scene passed. The Android build succeeded with an explicit CNC-only scene list. Leave the original metadata intact pending authorization.
- Evaluation uses synthetic data and six held-out sessions. Model estimates do not establish physical machine reliability. Guidance is educational and the prototype has no connected CNC or validated safety controls.
- The supplied source citation declares MIT for the inherited conveyor. See the attribution notes regarding the upstream license notice before public redistribution.

## Reproduction and installation

Open the desktop scene in Unity 6000.3.24f1 or the separate AR scene for fixed-camera preview. Use Android Build Support, the embedded SDK/NDK and OpenJDK for builds. Point Unity at the project root and use distinct log files. The two Play Mode methods exit the Editor themselves and regenerate their test scene assets. Run them on a copy to retain released source snapshots.

```text
Unity.exe -batchmode -force-d3d11 -projectPath "<root>" -executeMethod CncTwin.EditorTools.CncPlayModeVerification.Phase06 -logFile "<desktop log>"
Unity.exe -batchmode -force-d3d11 -projectPath "<root>" -executeMethod CncTwin.AR.EditorTools.CncArVerification.Run -logFile "<preview log>"
Unity.exe -batchmode -nographics -quit -buildTarget Android -projectPath "<root>" -executeMethod CncTwin.AR.EditorTools.CncArBuilder.BuildApk -logFile "<build log>"
```

See [Phase 5 reproduction commands](11_CNCPhase05MachineLearning.md) for Python training and verification. For Android installation and device checks, follow the [installation and user manual](../Submission/InstallationAndUserManual.md). Run adb devices -l before adb install -r "Builds/Android/CNC_AI_AR_DigitalTwin.apk". On this host the SDK adb.exe path appears in the Phase 7 notes.

## Submission deliverables

The [submission index](../Submission/README.md) links the editable report, local 15-slide Markdown deck, ten Mermaid diagrams, 36 viva questions, six-minute demonstration script, fallback walkthrough, installation manual and attribution. The clean archive includes Unity source, Python source and model exports, synthetic data, results, screenshots and verification logs. Unity Library, Temp, caches, virtual environments, checkpoints and redundant build intermediates are excluded from the submission archive. The project and development checkpoints are kept separately.

- `Builds/Submission/CNC_AI_AR_DigitalTwin_Submission.zip`
- `Checkpoints/phase-08-complete.zip`

The Phase 7 reticle, normal and bearing images are Unity fixed-camera previews. The desktop captures include live CNC frames and explicitly labeled held-out replays. No physical-device screenshots were captured.
