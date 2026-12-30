# AI-Driven AR Digital Twin for Predictive Maintenance and Fault Diagnosis of CNC Milling Machines

**Project report draft**

| Field | Details |
| --- | --- |
| Student name | [Student name] |
| University seat number (USN) | [USN] |
| Project guide | [Guide name] |
| Department | [Department] |
| College | [College] |
| Academic year | [Academic year] |

## Abstract

This project implements an educational CNC milling digital twin in Unity. A procedural three-axis machine produces seven virtual sensor readings under normal operation and five injected fault conditions. A Logistic Regression classifier diagnoses six operating classes from causal telemetry features. A second logistic model estimates whether a sustained critical simulated reading will be confirmed within 30 seconds. A desktop dashboard and Android AR interface present live telemetry, diagnosis, component highlighting and educational guidance. The held-out synthetic diagnosis accuracy was 96.01%. Early warning detected four of five held-out events. These measurements characterize the simulation. A physical CNC connection and industrial validation are outside the implemented scope.

## Introduction and problem statement

A milling machine can exhibit overlapping symptoms across spindle, bearing, tool, motor and coolant faults. Interpreting individual sensor thresholds alone provides limited context about the suspected component. Collecting repeatable labeled faults on production equipment also poses cost and access barriers. The project addresses the educational need for a reproducible environment in which to observe the signals, compare diagnostic models, and inspect the corresponding components.

## Objectives

1. Model an operable CNC machine with repeatable motion and controlled fault scenarios.
2. Simulate realistic directional relationships between operating conditions and multiple sensor channels.
3. Create a reproducible session-based dataset and evaluate diagnosis and early-warning models independently.
4. Deploy trained inference offline and expose its availability, diagnostic output and limitations.
5. Let a user inspect the running machine through a desktop dashboard or a tabletop Android AR experience.

## Literature review

Jardine, Lin and Banjević distinguish machinery diagnostics and prognostics within condition-based maintenance. This project follows that distinction by giving diagnosis a present-class target and early warning a future threshold-event target. The latter is deliberately narrower than estimating useful life. [Jardine et al.](https://doi.org/10.1016/j.ymssp.2005.09.012)

NIST describes digital twins for advanced manufacturing as models supporting understanding and decisions across manufacturing systems. The implemented twin models a virtual asset and uses synthetic telemetry. A future manufacturing deployment would need synchronized physical observations and validation. [NIST](https://www.nist.gov/programs-projects/digital-twins-advanced-manufacturing)

ARCore combines motion tracking and environmental understanding to relate virtual content to a tracked real environment. The project uses horizontal planes and anchors to support tabletop inspection. AR keeps the surroundings visible, which suits a demonstration where users walk around a machine overlay. [Google ARCore fundamentals](https://developers.google.com/ar/develop/fundamentals)

## Existing and proposed systems

The inherited Industrial Conveyor Digital Twin models conveyor activity, motor conditions, sensors and CSV monitoring. The CNC extension preserves those assets and adds an independent vertical mill. Its proposed workflow spans simulation, controlled labels, model evaluation, managed inference, and an optional tracked AR view. Injected truth, rule-based sensor status and trained predictions are exposed as separate signals.

## Hardware and software requirements

A development computer runs Unity 6000.3.24f1, URP and Python 3.12 with the pinned machine-learning requirements. The Android toolchain uses SDK 36 for the recorded build, NDK 27.2.12479018 and embedded OpenJDK 17. Android AR needs a camera-equipped ARCore-supported ARM64 phone and Google Play Services for AR. The APK uses minimum API 25, IL2CPP and OpenGL ES 3. The desktop and fixed-camera preview can be demonstrated from Unity without a handset. See [supported devices](https://developers.google.com/ar/devices).

## Architecture and methodology

The simulation controller supplies machine state, spindle speed and engagement to a fixed-step sensor model. The live dashboard charts the resulting telemetry and records threshold transitions. A headless generator runs the same sensor model with deterministic seeds. The Python training pipeline joins measurements and truth on session and sample keys, fits models, and exports fitted preprocessing and parameters. Unity recreates the feature vector and scores it from a bounded telemetry history. The AR scene instantiates the same type of machine runtime from a dedicated prefab. See [editable diagrams](ArchitectureDiagrams.md).

## CNC machine and digital twin implementation

The procedural vertical mill includes an enclosure, tinted guard, spindle motor, bearing housing, end mill, X table, Y saddle, Z head, workpiece and clamps, coolant reservoir and a status beacon. The nine-second simulated tool path positions the table, lowers the head, traverses the cutting lanes, retracts and returns home. X travel is bounded to ±70 mm, Y to ±40 mm and Z to −75 to 0 mm. The display depicts cutting motion with unchanged workpiece geometry. Start ramps toward the command range of 500–6,000 RPM. Stop freezes motion. Emergency latches until Reset. Reset homes the axes, restores the 2,400 RPM setpoint, clears injected scenarios and restores initial telemetry and inference state.

## Virtual sensor equations

The internal step is 0.1 s. Let s be actual spindle RPM divided by 6,000, L be engagement × material load while spinning, w be wear fraction and d be the coolant deficit clamped from (50 − coolant %)/50. H, B, W, O and K are applied severities for overheating, bearing degradation, wear, overload and coolant loss. Only one scenario is injected at a time.

| Channel | Implemented relationship |
| --- | --- |
| Spindle temperature, °C | First-order response to ambient + 14s + 22L + 52H + 11B + 17O + 34d(0.35 + L) + 6wL while spinning. Default heating/cooling constants 24/32 s. |
| Vibration RMS proxy, mm/s | 0.35 + 1.25s + 1.35L + 7.2B + 3.8wL + 0.9O when spinning. Idle baseline 0.06. |
| Actual spindle speed, RPM | Ramps at 2,400 RPM/s to the active command and goes to zero on Stop, Emergency or Reset. |
| Motor current, A | 2 + 6s + 8L + 24O + 3B + 4wL while spinning, with zero at rest. |
| Tool wear, % | Increases at L × [0.12(0.55 + s)(1 + d) + 4W] percentage points/s with defaults. |
| Cutting force, N | L × (145 + 230s + 480w + 55d). |
| Coolant level, % | Falls at 0.10L + 4.5K percentage points/s with defaults. |

Seeded disturbances are blended into temperature, vibration, current and force. Outputs are bounded. Wear and coolant change at demonstration rates. Phase 3 documents all thresholds, limits and noise amplitudes.

## Fault simulation and dataset generation

Bearing degradation chiefly raises vibration. Overheating raises the thermal target. Tool wear increases progressive wear and affects cutting force. Overload increases current and heat. Low coolant depletes the reservoir and increases subsequent heating and load effects. Applied severity ramps toward the requested value. Clearing injection removes the active input while residual heat and accumulated wear may persist until normal cooling or Reset.

The Phase 3 dataset has 10,830 paired rows in 30 sessions with zero missing cells, duplicates or duplicate keys. Raw class counts are 4,312 normal, 1,237 overheating, 1,187 bearing, 1,390 tool wear, 1,364 overload and 1,340 low coolant. Session, measurement and ground-truth tables are preserved separately. A prior independent replay reproduced all three byte for byte.

## Feature engineering and validation

The split uses 18 training, six validation and six independent test sessions. Windows are created after the split and never span sessions. Scaling is fitted only on training inputs. Three-fold stratified grouped cross-validation stays inside the training partition. The 11 readings at 0.5 s intervals cover five seconds. Eight measured or commanded channels plus RPM command minus actual RPM give nine signals. Current value, mean, population standard deviation, five-second rate and one-second rate yield 45 ordered features. Labels, identifiers, severity, time and cycle count are excluded.

## Machine-learning algorithms and results

Logistic Regression scores scaled features and normalizes class logits into model probabilities. Random Forest averages tree votes. XGBoost fits boosted trees sequentially. A separately fitted Isolation Forest was evaluated as an anomaly research baseline and scored 41.86% binary macro F1 on holdout.

| Classifier | Validation accuracy | Validation macro F1 | Train grouped CV macro F1 | Fit time, s |
| --- | ---: | ---: | ---: | ---: |
| Logistic Regression | 95.63% | 95.38% | 89.57% | 0.344 |
| Random Forest | 93.21% | 92.29% | 87.82% | 2.652 |
| XGBoost | 80.25% | 76.56% | 81.54% | 2.727 |

Validation macro F1 selected Logistic Regression. On 2,106 held-out windows it reached **96.01% accuracy, 96.54% macro precision, 94.74% macro recall, 95.49% macro F1 and 96.00% weighted F1**. The table below gives counts with true rows and predicted columns.

| Actual | Normal | Heat | Bearing | Wear | Overload | Coolant |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Normal | 236 | 0 | 0 | 19 | 18 | 0 |
| Heat | 0 | 291 | 0 | 0 | 10 | 0 |
| Bearing | 0 | 0 | 256 | 0 | 7 | 0 |
| Wear | 0 | 0 | 0 | 208 | 3 | 6 |
| Overload | 0 | 0 | 0 | 0 | 785 | 0 |
| Coolant | 0 | 0 | 0 | 11 | 10 | 246 |

Early warning targets the first confirmed critical condition, defined on the fourth consecutive critical reading. Labels use future observations within 30 seconds. Features use current and prior telemetry. Currently critical and pre-confirmation critical-run observations are excluded. Negative windows require sufficient follow-up. At the validation-selected threshold of 0.75, held-out precision was **86.73%**, window recall **34.63%**, and negative-window false-alarm rate **1.80%**. Four of five events were detected, with **18.5 s** median lead among detected events. A sustained early warning can capture an event despite low coverage of its eligible windows. The limited number of independent sessions constrains inference about generalization.

## Unity AI integration

Managed C# uses fitted scaling, weights and intercepts exported from the trusted Python models. It computes softmax for diagnosis and sigmoid for warning. It waits for 11 valid readings and publishes at aligned half-second cadence. Seven parity fixtures spanning all six classes and warning gave maximum absolute differences of **0** for features, **1.0200161 × 10⁻⁷** for diagnosis probabilities and **5.9155442 × 10⁻⁸** for warning. All fixture diagnoses agreed. Phase 6 measured **0.0215 ms mean**, range **0.0061–1.1846 ms**, for feature extraction and scoring in Windows Editor. Rendering and CSV output are outside that timing.

A stabilized class selects a component highlight through a material property block. Normal clears the highlight. Guidance looks up educational actions associated with the model class. The live CSVs preserve separate measurements, ground truth and AI output.

## Augmented reality and Android application

The Android AR scene checks support and permission, starts the ARCore provider, raycasts across horizontal detected planes and anchors one machine at the selected pose. Repositioning can retain the same machine while replacing its anchor. Pinch and twist modify tabletop presentation without changing the simulation. The safe-area HUD presents controls, sensor views, diagnosis and guidance. Camera-facing labels identify relevant components. A fixed-camera editor and unsupported-device preview supports the demonstration without spatial tracking.

The APK package is edu.cnctwin.digitaltwin.ar. The build includes the trained parameter asset and ARCore libraries. Installation, camera tracking, anchor stability and device performance require a physical handset. See [final test evidence](../Documentation/14_CNCPhase08FinalVerification.md).

## Results, testing and validation

Session separation tests model behavior on unseen synthetic sessions, while export parity checks implementation consistency. Unity regression exercises motion, sensors, faults, prediction, charts, CSV and reset behavior. Editor preview exercises prefab placement and HUD handlers. Android package inspection verifies build artifacts. The distinction between these verification layers matters because an APK or editor render cannot establish phone tracking quality. [Research plots](../MachineLearning/Results/Plots) · [Confusion matrix](../MachineLearning/Results/Plots/confusion-matrix.png) · [Warning timeline](../MachineLearning/Results/Plots/early-warning.png)

## Advantages

Repeatable fault injection makes the experiment accessible without a milling machine. Causal feature extraction and offline scoring support reproducible demos and deployment without a server. The same simulator drives desktop and AR presentations and generates traceable CSV evidence.

## Limitations and future scope

Synthetic trajectories reflect a simplified process, and overlapping windows are correlated. Class probabilities have no field-calibrated interpretation. The early-warning result concerns the simulated threshold target rather than physical failure time. No live CNC connection, vibration waveform acquisition, material removal or industrial safety interlock is included. Future work should collect synchronized real sensor data, independently label events, evaluate transfer to new machines and operating regimes, calibrate probabilities, and measure AR performance on supported devices.

## Conclusion

The project demonstrates an end-to-end educational pipeline linking CNC simulation, traceable telemetry, trained fault classification, time-bounded early warning and spatial visualization. It establishes synthetic-data performance and cross-runtime numerical parity. Physical-device AR validation and industrial reliability require separate evidence.

## References

1. Hanif, A. M. *Industrial Conveyor Digital Twin*. Original Unity conveyor project. [GitHub repository](https://github.com/Dr-AMH/IndustrialConveyorDigitalTwin)
2. Jardine, A. K. S., Lin, D., & Banjević, D. (2006). A review on machinery diagnostics and prognostics implementing condition-based maintenance. *Mechanical Systems and Signal Processing*, 20(7), 1483–1510. [DOI](https://doi.org/10.1016/j.ymssp.2005.09.012)
3. NIST. *Digital Twins for Advanced Manufacturing*. [Program](https://www.nist.gov/programs-projects/digital-twins-advanced-manufacturing)
4. Google. *ARCore fundamental concepts*. [Documentation](https://developers.google.com/ar/develop/fundamentals)
5. Project documentation, Phases 1–8, and original measured results in [evaluation.json](../MachineLearning/Results/evaluation.json).
6. [Third-party attribution and licensing](ThirdPartyAttribution.md).

## Research figures

![Model comparison](../MachineLearning/Results/Plots/model-comparison.png)

![Held-out confusion matrix](../MachineLearning/Results/Plots/confusion-matrix.png)

![Early-warning timeline](../MachineLearning/Results/Plots/early-warning.png)

[Class distribution](../MachineLearning/Results/Plots/class-distribution.png) · [Sensor distributions](../MachineLearning/Results/Plots/sensor-distributions.png) · [Correlation heatmap](../MachineLearning/Results/Plots/correlations.png) · [Fault trends](../MachineLearning/Results/Plots/fault-trends.png) · [Feature importance](../MachineLearning/Results/Plots/feature-importance.png)
