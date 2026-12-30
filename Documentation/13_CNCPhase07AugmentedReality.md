# Phase 7 — Android camera AR

Open **Assets/Scenes/CNCDigitalTwinAR.unity**. The independent desktop scene remains **CNCDigitalTwin.unity**. The AR scene instantiates **Assets/CNC/AR/CncArMachine.prefab**, extracted from the existing verified machine root. The prefab retains motion, controls, seven simulated sensors, trained offline model inference, and component highlights.

## Android configuration

The Unity 6000.3.24f1 installation includes Android Build Support, SDK platforms 34–37, build-tools 36.0.0, NDK 27.2.12479018 and Temurin OpenJDK 17.0.18. The package lock resolves AR Foundation 6.3.5, ARCore 6.3.5, XR Plug-in Management 4.6.1 and XR Core Utilities 2.6.0. [Unity AR Foundation release](https://docs.unity.com/en-us/engine/6000.3/manual/packages-list/packages-all/pack-safe/com-unity-xr-arfoundation) · [Unity ARCore release](https://docs.unity.com/en-us/engine/6000.3/manual/packages-list/packages-all/pack-safe/com-unity-xr-arcore)

The builder registers ARCore for Android and the AR camera background on the mobile URP renderer. The Android configuration uses API 25 minimum, ARM64, IL2CPP, OpenGL ES 3, AR Optional and Depth Optional. The APK application ID is **edu.cnctwin.digitaltwin.ar**. The build temporarily sets the application name **CNC AI AR Digital Twin** and portrait orientation. Genuine AR requires a compatible device and Google Play Services for AR. [Google ARCore supported devices](https://developers.google.com/ar/devices)

The APK build list contains only the new CNC AR scene. Both existing colliding scene metadata files are preserved. If the collision later requires resolution, the proposed change is to assign a new unique GUID to SampleScene.unity.meta after checking references and obtaining approval. Preserve the existing ConveyorDigitalTwin.unity.meta GUID.

## Architecture and interaction

- **CncArPlacement** checks the Android camera permission and AR availability, supports service installation, and enables the tracked XR Origin, camera background, horizontal plane detection, raycast and anchor managers. The surface ring previews a polygon hit. Tap to establish one tracked anchor and place the machine. Move machine replaces the anchor while retaining the machine instance. Reset placement stops and removes the machine. Request generations discard stale asynchronous placement results.
- Pinch changes the tabletop scale within 0.045–0.28. A two-finger twist changes yaw. The HUD safe areas block placement and gestures that begin on controls.
- **CncArHud** provides a collapsible lower touch panel with Controls, Sensors, AI and Guidance. The rule indicators, injected ground truth, and trained model outputs appear separately. The guided presentation walks through actual placement, normal machining, fault injection, inference, and recovery.
- **CncArLabels** displays seven live measurements grouped near the spindle, bearings, tool, motor and coolant assembly. Labels face the camera and include the predicted fault at the relevant component. Guidance provides a label toggle and a transparent guard toggle for inspection.
- The editor opens the explicitly labeled **Simulation preview** with a fixed camera and mathematical ground plane. The preview verifies the same machine prefab and placement lifecycle without claiming native ARCore tracking.

## Reproduction and manual device checks

If required modules are missing, in Unity Hub go to **Installs → 6000.3.24f1 → Add modules** and select **Android Build Support**, **Android SDK & NDK Tools**, and **OpenJDK**. Use the Unity-installed Android tools under Preferences → External Tools. The scene and prefab can be generated using **Tools → CNC Twin → Generate Android AR scene**. With Android active, use **Tools → CNC Twin → Build Android AR APK**, or run the following.

```text
Unity.exe -batchmode -nographics -quit -buildTarget Android -projectPath "<project root>" -executeMethod CncTwin.AR.EditorTools.CncArBuilder.BuildApk -logFile "<log path>"
```

With an APK available, enable USB debugging, connect and authorize the phone, and run these commands.

```text
adb devices -l
adb install -r Builds/Android/CNC_AI_AR_DigitalTwin.apk
adb shell monkey -p edu.cnctwin.digitaltwin.ar 1
```

Grant camera permission and install or update Google Play Services for AR when prompted. Scan a textured horizontal surface. Verify the live camera, reticle, anchor stability as you walk around, scale, twist, repositioning, and removal. Run a machining cycle, inspect the live sensor labels, inject bearing degradation and wait for the trained output. Verify emergency latching, Reset, and fallback preview with permission denied. Record device model, OS and results.

## Project changes

- Added the AR scene and its metadata under **Assets/Scenes**.
- Added the prefab, placement runtime, safe-area HUD, live world labels, Android XR settings, optional ARCore settings, reticle and preview materials, and editor build and test tools under **Assets/CNC/AR**.
- Added the official AR Foundation and ARCore dependencies to **Packages/manifest.json** and retained their resolved dependencies in **packages-lock.json**. Unity generated supporting provider and simulation assets under **Assets/XR**.
- Added the AR background feature to **Assets/Settings/Mobile_Renderer.asset**, Android settings to **ProjectSettings/ProjectSettings.asset**, and XR provider references to **ProjectSettings/EditorBuildSettings.asset**. The project version and default conveyor scene list remain intact.
- Added preview captures under **Screenshots** and retained verification logs under **Logs**. Preview images show the fixed-camera render, including the reticle, placed CNC and world labels. These offscreen renders do not include the separate IMGUI touch overlay.
- Created and SHA-256-verified the 328-entry pre-change checkpoint **Checkpoints/phase-07-before-ar.zip** from the completed Phase 6 baseline.

On this Windows machine, the Unity-installed ADB executable is **D:/Unity/Editors/6000.3.24f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe**. If ADB is absent from PATH, use the full path.

```powershell
$adb = 'D:/Unity/Editors/6000.3.24f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe'
& $adb devices -l
& $adb install -r '.\Builds\Android\CNC_AI_AR_DigitalTwin.apk'
& $adb shell monkey -p edu.cnctwin.digitaltwin.ar 1
```

## Verification

Unity Play Mode exercised the existing desktop CNC and the new scene's fixed-camera simulation preview. The preview checks covered prefab instantiation, scale and rotation limits, repositioning without duplicating the machine, replacement, live sensor updates, trained bearing diagnosis and highlight, maintenance guidance, a held-out early-warning input, emergency latch, Reset and missing-script checks. This exercised the HUD action handlers through code. Physical touch input and tracking require a handset.

Seven Python parity fixtures ran. Maximum absolute differences were 0 for the 45 input features, 1.0200161e-7 for diagnosis probabilities and 5.9155442e-8 for warning probabilities. See **Logs/phase-07-final.log** for the preview and parity checks.

Fixed-camera editor renders are **Screenshots/CNCPhase07-Preview-Reticle.png**, **CNCPhase07-Preview-Normal.png** and **CNCPhase07-Preview-Bearing.png**. These show the rendered scene and world labels. The camera feed, native anchors, and the phone HUD require an on-device check.

ADB started successfully and listed no devices. Installation, camera permission prompts, spatial tracking, and native anchors were therefore not exercised on a physical handset.

## Android APK verification

Unity 6000.3.24f1 completed the Android batch build successfully. Its build report confirmed inclusion of the trained model asset. The APK at `Builds/Android/CNC_AI_AR_DigitalTwin.apk` is 39,580,978 bytes with SHA-256 `B6E008D104FB3111297F04BDA6A93A48B0CAA78AD884CB5B4E22E90C588C627B`. Android build tools verified its v2 signature and identified package `edu.cnctwin.digitaltwin.ar`, minimum API 25, target API 36, portrait orientation, camera permission, OpenGL ES 3 and ARM64 IL2CPP and ARCore libraries.

See `Logs/phase-07-recovery.log` and `Logs/phase-07-apk-verification.log`. ADB listed no device. Follow the installation and device checklist above to verify camera passthrough, spatial tracking, placement and touch interaction on a supported phone.
`nThe final preservation audit restored incidental Unity player-build reserialization of shared URP assets, Unity Services settings and the local editor layout. The Android camera renderer feature and documented Android settings were retained.
