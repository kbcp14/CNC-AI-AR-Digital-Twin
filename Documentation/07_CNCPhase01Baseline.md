# Phase 1 — Conveyor baseline and CNC scene

Unity project version: **6000.3.24f1**. The CNC scene is a conveyor baseline for later development. All existing motor and sensor data is **simulated**, including the values in the sample CSVs.

## Scenes and assets

| Area | Existing implementation |
| --- | --- |
| ConveyorDigitalTwin | Factory floor, conveyor geometry, motor, spawn point, entry/exit trigger colliders, stack light, dashboard canvas, EventSystem, camera, lighting and URP volume. The DigitalTwinManager hosts the shared data, condition simulation and logger. |
| SampleScene | URP starter scene containing a camera, directional light and global volume. |
| ProductBox | The sole project prefab. It has a Product tag, renderer, collider, gravity-enabled Rigidbody and ConveyorMover. The spawner references this prefab and a scene-local spawn point. |
| Shared assets | Conveyor materials, PC/mobile URP pipeline and renderer assets, volume profiles, Input System actions, TextMesh Pro resources, and the Unity tutorial readme/editor utility. Assets/Scripts.zip is a bundled script archive. Unity compiles the loose C# files. |
| Attribution | The existing README and CITATION.cff credit Dr. Ayaz Muhammad Hanif. The TextMesh Pro asset tree includes font and sprite attribution. Preserve these files and track licenses for future additions. |

## Runtime flow

- DigitalTwinDashboard polls the shared state every frame to display state, speed, temperature, current, completed products and virtual sensor status. Its buttons invoke methods on the scene dashboard, which forwards commands to ConveyorTwinData.Instance.
- ConveyorTwinData is a singleton with Stopped, Running, Warning, Fault and EmergencyStopped states. Running and Warning permit motion and spawning. Start is gated in Fault and EmergencyStopped. Emergency sets the state and speed to zero.
- ProductSpawner attempts a spawn every three operational seconds with a cap of ten active products. ConveyorMover advances each Rigidbody along world +X in FixedUpdate. MotorRotation spins the motor around its local X axis while operational.
- IndustrialSensor sets the entry or exit detection flag on trigger contact with a Product. The exit trigger increments production and schedules removal of the product. Trigger exit clears the corresponding flag.
- MachineConditionSimulator heats while operational, cools toward 25 °C while idle, calculates current from speed while operational, and applies warning and critical temperature thresholds of 65 °C and 80 °C in the scene. These are deterministic simulation rules.
- StackLightController maps machine state to red, yellow or green. SimpleCameraController provides keyboard movement, right-mouse rotation and scroll zoom using the legacy Input API.
- DigitalTwinLogger samples once per second into a timestamped ConveyorTwin CSV under Application.persistentDataPath. Columns cover time, state, speed, temperature, current, completed products and both trigger flags.

## Packages and project settings

- Packages/manifest.json declares URP 17.3.0, Input System 1.20.0, uGUI 2.0.0, Test Framework 1.6.0, AI Navigation, Post Processing, Timeline, Visual Scripting and IDE/collaboration integrations. Packages/packages-lock.json records the resolved dependencies.
- Graphics and quality settings reference URP assets. Player settings use linear color space and enable both input backends. The Android minimum API is 25. The installation has an AndroidPlayer directory. An Android build was outside the verification scope.
- EditorBuildSettings.asset enables only the original conveyor scene. Open the CNC scene directly in the Editor for further development.
- The project contains no AR Foundation or ARCore dependency, trained prediction model, Python runtime integration, CNC machinery or CNC-specific telemetry. The AI Navigation package serves a different purpose from predictive maintenance.

## Known issues from static inspection

- Reset is bound to DigitalTwinDashboard.ResetMachine. The data handler sets Stopped, restores 1.5 m/s and 25 °C, and clears the two sensor flags. Production and reject counts, spawned products, the spawn timer and motor pose are outside this reset. The current simulator writes zero on a subsequent update while stopped. A product still overlapping a trigger can leave the cleared flag out of sync with physical occupancy until another trigger callback.
- SpeedSlider serializes ChangeSpeed as a fixed float callback with argument 0, so slider value changes can pass zero to the machine even though the visual range is 0.5–3 m/s. The dashboard also assigns Slider.value during Reset, so a changed slider value can invoke this callback after the state resets. This is a plausible contributor to the reported Reset problem and needs Play Mode reproduction.
- The two scenes share scripts, materials and the product prefab. Open one scene at a time for operation because both contain the same conveyor singleton. Put CNC-specific behavior in separate components and create independent copies of shared assets before editing them for CNC use.
- The existing attribution identifies the author. Confirm the upstream project's reuse terms before distributing a derivative and record terms for any new assets.

- The original ConveyorDigitalTwin and SampleScene metadata both declare GUID 99c9720ab356a0642a771bea13969a05, which the build settings also reference. The editor reported a different imported GUID for the conveyor during batch verification. Both original metadata files were preserved. Resolve the collision in the sample scene and verify that the build entry still resolves to the conveyor before packaging a player.

## Checkpoint and verification

The pre-change ZIP in Checkpoints/phase-01-before-cnc.zip contains the source project, settings, packages, user settings, documentation, assets and existing metadata. Generated Library, Temp, Logs and obj folders are excluded. Extract into a separate empty folder for recovery. All 218 archive entries were compared by SHA-256 to their source files.

Unity Editor 6000.3.24f1 compiled the scripts in headless batch mode and exited with code 0 on retry. The temporary editor routine used AssetDatabase.CopyAsset, imported the new scene with GUID 953f57c26bd839147bfe281015fb6edc, and opened both scenes individually. Each had 55 GameObjects, zero missing scripts and the expected persistent Start, Stop, Emergency and Reset button bindings. The two scene files are byte-identical. The successful run is recorded in Logs/phase-01-unity-retry.log. Earlier attempts encountered a licensing IPC failure and an early exit during startup. Play Mode, Unity Test Runner, player builds and Android device tests were not run.

After removing the temporary editor helper and restoring incidental changes to the generated project file and editor user settings, all 218 pre-change files matched the checkpoint again.

## Next phase

Next, reproduce Start, Stop, Emergency, Reset and speed changes in Play Mode. Define which CNC values Reset clears and whether cycle history persists, then implement and test a CNC-specific state controller alongside the spindle, tool and workpiece. Build telemetry and the dashboard on that controller, with simulated readings labeled throughout.
