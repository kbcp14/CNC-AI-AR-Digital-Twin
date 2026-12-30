# CNC AI AR Digital Twin

A Unity-based industrial simulation of a CNC machine with live synthetic telemetry, fault injection, machine-learning diagnosis and Android augmented reality. The project also retains the original conveyor digital twin.

![CNC desktop dashboard](Screenshots/CNCPhase06-Live-1366.png)

## Features

- CNC machine simulation with start, stop, emergency and reset controls
- Live temperature, vibration, spindle speed, current, tool wear, cutting force and coolant readings
- Simulated fault injection, alerts, trained diagnosis and educational maintenance guidance
- Android AR placement, touch gestures, camera recovery and an interactive simulation fallback
- Python training, evaluation and export tools, with C# inference in Unity
- CSV telemetry and an inherited conveyor simulation

All sensor readings are synthetic. This educational prototype does not connect to a physical CNC or provide validated safety controls.

## Screenshots

| Desktop simulation | AR editor preview |
| --- | --- |
| ![Desktop](Screenshots/CNCPhase06-BearingDegradation.png) | ![AR preview](Screenshots/CNCPhase07-Preview-Normal.png) |

The AR image is an editor preview. Physical-device camera and tracking verification remains pending.

## Requirements

- Unity **6000.3.24f1**
- Android Build Support, Android SDK and NDK Tools, and OpenJDK for APK builds
- An ARM64 Android device with ARCore support and Google Play Services for AR for live camera AR
- Python 3.12 for optional model training and verification

## Run in Unity

1. Clone the repository and open its root folder in Unity Hub.
2. Allow Unity to resolve the packages.
3. Open `Assets/Scenes/CNCDigitalTwin.unity` and enter Play mode for the desktop CNC dashboard.
4. Open `Assets/Scenes/CNCDigitalTwinAR.unity` for the fixed-camera editor preview.
5. For Android, switch the build target to Android and select **Tools → CNC Twin → Build Android AR APK**.

The APK is written to `Builds/Android/CNC_AI_AR_DigitalTwin.apk`. On the phone, grant camera permission, install or update Google Play Services for AR, and scan a well-lit textured surface. Use **Retry camera** if the feed stalls.

## Python tools

From the project root in PowerShell

```powershell
python -m venv MachineLearning/.venv
.\MachineLearning\.venv\Scripts\python.exe -m pip install -r MachineLearning/requirements.txt
.\MachineLearning\.venv\Scripts\python.exe MachineLearning/verify.py
```

Run `MachineLearning/train.py` with the same interpreter to retrain. See [model documentation](Documentation/11_CNCPhase05MachineLearning.md) for inputs and export details.

## Project layout

| Folder | Contents |
| --- | --- |
| `Assets/CNC` | Simulation, telemetry, inference, AR and editor tools |
| `Assets/Scenes` | CNC, AR and conveyor scenes |
| `Assets/Scripts` | Original conveyor simulation |
| `Packages` and `ProjectSettings` | Unity dependencies and settings |
| `MachineLearning` | Training, inference, exports and evaluation |
| `SampleData` | Synthetic datasets |
| `Documentation` and `Submission` | Technical notes, user manual and attribution |

## Documentation

- [Installation and user manual](Submission/InstallationAndUserManual.md)
- [Architecture diagrams](Submission/ArchitectureDiagrams.md)
- [AR implementation](Documentation/13_CNCPhase07AugmentedReality.md)
- [Final verification and limitations](Documentation/14_CNCPhase08FinalVerification.md)
- [Original conveyor README](Documentation/LegacyConveyorREADME.md)
- [GitHub publishing guide](Documentation/GitHubPublishing.md)

## Attribution and licensing

The inherited Industrial Conveyor Digital Twin is by Dr. Ayaz Muhammad Hanif. See [CITATION.cff](CITATION.cff) and [third-party attribution](Submission/ThirdPartyAttribution.md). The citation declares MIT, but the original copyright and license notice still needs to be obtained before public redistribution. Unity and other dependencies retain their respective terms. Confirm rights for all project and academic materials before publishing.
