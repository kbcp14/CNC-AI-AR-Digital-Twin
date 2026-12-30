# Phase 6 — Offline trained inference and CNC fault visualization

Open **Assets/Scenes/CNCDigitalTwin.unity** in Unity **6000.3.24f1**, click Play, and press Start. Allow eleven readings at 0.5-second simulation intervals. The AI section reports warming up until it has a complete window. Right-drag or scroll over the machine to inspect it and use **Reset view** to return to the home view.

## Inference architecture

The Phase 5 ONNX inspection found a dynamic rows-by-45 input. The diagnosis outputs are a dynamic label vector and rows-by-6 probabilities. The warning outputs are a label vector and rows-by-2 probabilities. Both use ai.onnx.ml Scaler and LinearClassifier, with Normalizer additionally used by diagnosis. These operators are outside the Unity Inference Engine 2.4 operator table. Phase 6 uses the equivalent fitted scalers, coefficients and intercepts in managed C#. The Python export script reads the trusted Phase 5 joblib files and creates the model JSON and held-out numerical fixtures. [Unity supported operators](https://docs.unity3d.com/Packages/com.unity.ai.inference@2.4/manual/supported-operators.html)

The two logistic models use the original fitted parameters. C# evaluates their logits, uses stabilized softmax for the six diagnosis probabilities, and sigmoid for the warning probability. The poorly performing Isolation Forest remains experimental in Phase 5. Phase 6 leaves its score off the dashboard and prediction CSV.

No inference package, server, Python process or network connection is needed at runtime. The managed implementation is suitable for an Android IL2CPP build in principle. Android build, device performance and AR remain future verification.

## Feature extraction and cadence

The telemetry component publishes a snapshot after every fifth 0.1-second simulation tick. The snapshot provides eight inputs in Phase 5 schema order and includes no scenario properties. The bounded ring keeps eleven consecutive samples. The nine signals include commanded minus actual RPM. For each signal the five blocks are current, arithmetic mean, population standard deviation, five-second rate, and one-second recent rate. The calculation uses double-precision intermediates and float32 features. The scaler reproduces the float32 subtraction and division steps. The model validates dimensions, finite coefficients, positive scales, class names and feature order before use.

Inference is configurable as an integer multiple of the 0.5-second sampling cadence and defaults to every sample after warm-up. Inputs outside the Phase 5 simulation ranges or nonfinite values clear the feature ring. Missing or invalid model files show an unavailable state. Reset clears the history, timestamp, predicted highlights and warning latch. New scene sessions initialize a fresh ring. The warning is suppressed when a reading is critical or a sustained critical condition has already been confirmed in the current inference session. This is the probability of the defined simulated threshold event within 30 seconds.

## Dashboard, components and logging

The AI pane shows diagnosis, model probability, 30-second threshold-event estimate, component label, predefined educational guidance, model version, UTC time, availability and measured inference latency. The two other rails retain the separately labeled injected ground truth and rule-based readings. The prediction timestamp is wall-clock UTC. The graph and control timings still use simulation time.

| Model prediction | Highlight target |
| --- | --- |
| Normal | No highlight |
| Spindle overheating | Spindle housing |
| Bearing degradation | Procedural spindle bearing housing below the main housing |
| Excessive tool wear | End mill |
| Motor overload | Visible front cover attached to the spindle motor |
| Low coolant | Procedural coolant reservoir at lower right |

A material property block changes the selected part's surface color and restores its previous overrides when the selection changes. Two consecutive matching predictions are required by default. At the default cadence this adds one 0.5-second sample between the first prediction and the highlight. Unavailable outputs clear the highlight immediately. Guidance is a fixed lookup keyed by the trained class.

The separate **ai_predictions.csv** sits beside the measurement and label tables in the live session directory. It records UTC time, session ID, compatible sample index where one exists, class, probability, warning probability, timing, version and availability. The measurement and ground-truth schemas are retained. Held-out test replays do not write rows to the live prediction log.

## Verification command

```text
Unity.exe -batchmode -force-d3d11 -projectPath "<project root>" -executeMethod CncTwin.EditorTools.CncPlayModeVerification.Phase06 -logFile "<log path>"
```

The parity check runs before rebuilding the scene for verification. It compares all 45 features and every output probability per fixture, with absolute tolerances of 0.0002 feature units and 0.00001 probability. The feature tolerance allows float32 rounding of RPM-scale inputs while still detecting order or scaling errors. Seven fixtures cover all class labels and an early-warning window. The Play Mode regression extends the conveyor and Phase 2–4 tests with live inference, CSV logging, fixture-driven highlights, maintenance lookup, warning, Reset and invalid input handling. Screenshots from replay use held-out measurements and are identified as fixture captures in this document.

## File inventory

- **Assets/CNC/AI/CncTrainedModels.cs** implements the schema, causal ring, preprocessing and logistic scoring. **Resources/CncTrainedModels.json** contains fitted model parameters.
- **Assets/CNC/AI/CncLiveInference.cs** handles cadence, availability, Reset, timing and prediction logs. **CncAiPanel.cs** presents the results and educational guidance. **CncFaultHighlight.cs** applies the stabilized material override.
- **Assets/CNC/Telemetry/CncTelemetry.cs** publishes a sensor-only inference sample and compatible session/sample identifiers for logging.
- **Assets/CNC/Editor/CncSceneBuilder.cs** and **Assets/Scenes/CNCDigitalTwin.unity** wire the AI panel and procedural component targets to the existing machine.
- **Assets/CNC/Editor/CncAiVerification.cs**, **CncHeldOutParity.json**, **CncPlayModeVerification.cs** and **CncTelemetryVerification.cs** provide automated parity, regression and capture coverage.
- **MachineLearning/export_phase06.py** regenerates the Unity model parameters and fixture data from the original Phase 5 artifacts. Run it with the Phase 5 virtual environment.
- The fitted numeric parameter arrays and primary inference/window buffers use about 5.1 kB of raw numeric storage. This calculation excludes managed object overhead, assets, rendering, dashboard strings and logs. Device memory was not measured.

The Phase 5 anomaly graph uses ONNX-ML Scaler, LabelEncoder and TreeEnsembleRegressor among its operators. Its input is N×45 and both outputs are N×1. It remains available as a Phase 5 research artifact.

## Executed results

Unity 6000.3.24f1 compiled the final scene scripts and returned exit code 0 in **Logs/phase-06-complete.log**. The run exercised the original conveyor regression, Phase 2 motion and controls, Phase 3 sensor and CSV behavior, Phase 4 charts and events, and Phase 6 parity, live prediction, capture, logging, reset and highlight behavior. The first graphics run exposed a test that expected zero entries one frame after Reset. The final test checks zero history synchronously at Reset and allows fresh samples before its deferred check. No missing CNC scripts or runtime null-reference errors were observed on the final run.

| Python-to-Unity comparison | Observed result |
| --- | --- |
| All 45 features on seven windows | Maximum absolute difference 0 |
| Six diagnostic probabilities | Maximum absolute difference 1.0200161 × 10⁻⁷ |
| Warning probability | Maximum absolute difference 5.9155442 × 10⁻⁸ |
| Diagnoses | Seven of seven Python labels agreed, including all six diagnosis classes |

The full final session wrote 279 prediction rows, including 248 scored rows, and all populated (session ID, sample index) keys joined to the measurement CSV. **Logs/phase-06-ai-predictions.csv** retains the run output. The measured scoring path, including feature extraction, averaged **0.0215 ms** with **0.0061–1.1846 ms** observed in the Unity Windows Editor. These timings exclude dashboard rendering and CSV output.

The same audit confirmed that the conveyor project, Phase 5 data and model files, package settings, and original CNC controller remained byte-for-byte unchanged. The known conveyor Reset issue and scene GUID collision remain. Android inference, Android memory and real-machine accuracy remain unverified.

## Screenshots

Live normal machining captures are **Screenshots/CNCPhase06-Live-1920.png**, **CNCPhase06-Live-1366.png** and **CNCPhase06-Live-1024.png**, corresponding to 1920×1080, 1366×768 and 1024×768. The capture camera is translated backward along its optical axis to keep the screen-space UI plane clear of world geometry without changing the orthographic framing. The old horizontal batch-capture seam is absent in the reviewed images.

The other seven captures in **Screenshots/CNCPhase06-*.png** show the six classes and the early-warning fixture. Their AI panes are labeled **Held-out sensor replay**. The simulated sensor rail, chart and injected-ground-truth panel retain the separate live scene state during these fixture captures.

**Checkpoints/phase-06-before-ai.zip** contains the verified pre-change baseline. **Checkpoints/phase-06-complete.zip** contains the final Unity source, models, docs, screenshots, and final test log. The local Python virtual environment is excluded.
