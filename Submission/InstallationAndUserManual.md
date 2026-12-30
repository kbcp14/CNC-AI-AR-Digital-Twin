# Installation and user manual

## Android

1. Confirm the device is listed by [Google ARCore](https://developers.google.com/ar/devices) and has an ARM64 Android OS, API 25 or later.
2. On Windows, enable Developer options and USB debugging on the phone. Connect it and accept the authorization prompt. Use the SDK platform-tools directory or the full adb.exe path from the Phase 7 notes.
3. Run from the archive root.

```powershell
adb devices -l
adb install -r ".\Builds\Android\CNC_AI_AR_DigitalTwin.apk"
adb shell monkey -p edu.cnctwin.digitaltwin.ar 1
adb logcat -d -s Unity AndroidRuntime
adb shell dumpsys meminfo edu.cnctwin.digitaltwin.ar
```

4. Grant camera access and install or update Google Play Services for AR if prompted. Start in a well-lit space and scan a textured horizontal surface.
5. Wait for the reticle, tap to place, then walk around and check anchor stability. Pinch, twist, move, reset placement and place again. Check that there is only one machine and that panel touches do not place a machine.
6. Start machining, change RPM, view each sensor, inject a fault, and allow the model to warm up and respond. Inspect the predicted component and guidance. Verify Emergency latching and Reset.
7. After AR services are present, try offline inference with connectivity disabled. Check that fault and warning output still loads. Repeat after relaunch, and check the fallback with permission denied. Record phone model, OS, AR Services version, log evidence, measured performance and observed issues.

## Desktop

Open the project in Unity 6000.3.24f1, open Assets/Scenes/CNCDigitalTwin.unity and enter Play Mode. Use Start, Stop, Emergency and Reset. Choose a fault and severity in the simulation rail. Distinguish the ground-truth rail, rule alerts, diagnosis and future warning. Live CSVs appear under the project application's persistent data path. To exercise fixed-camera preview, open CNCDigitalTwinAR.unity in the Editor and press Play.

## Rebuild and reproducibility

The mobile app switches to the interactive simulation preview if camera
permission is denied or AR initialization is unavailable. Use **Try camera AR**
to retry after enabling camera access or installing Google Play Services for AR.
If the camera background or frames stall, use **Retry camera**. The app also
reattaches the camera background when returning from a pause.

The camera-fixed APK was rebuilt with Unity 6000.3.24f1. Physical-device
verification is still required. To rebuild it, use
**Tools > CNC Twin > Build Android AR APK** with Android selected as the build
target.

Install Android Build Support, Android SDK & NDK Tools, and OpenJDK through Unity Hub. Run the commands in the [final verification](../Documentation/14_CNCPhase08FinalVerification.md) and [Phase 7 instructions](../Documentation/13_CNCPhase07AugmentedReality.md). Python dependencies and replay steps are in the [Phase 5 notes](../Documentation/11_CNCPhase05MachineLearning.md).
