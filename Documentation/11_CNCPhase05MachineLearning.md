# Phase 5 — CNC fault diagnosis and early warning

The Phase 4 completion archive is the baseline. Phase 5 adds a standalone Python pipeline under **MachineLearning**. Unity continues to run the existing simulation, dashboard, controls and CSV export. Model integration is a separate phase.

## Dataset and validation design

The input comprises the three Phase 3 CSVs in **SampleData/CNCPhase03**. The trainer checks missing values, duplicate rows and keys, one-to-one pairing, session coverage, time spacing and contiguous indexes. It joins on **(session_id, sample_index)**. The session manifest is used for stratification and reporting. It does not enter the feature array.

With seed 2026, each planned scenario contributes three training sessions, one validation session and one test session. These are 18, 6 and 6 disjoint sessions. Sessions are assigned before windows are created. Three-fold stratified grouped cross-validation uses only training sessions. The final diagnosis choice uses validation macro F1. The independent test split measures the selected model once. Scaling is fitted inside the training pipelines and inside each training fold. Validation also chooses the anomaly cutoff and early-warning threshold.

## Causal features and model architecture

Each feature row uses the latest 11 readings, exactly 0.5 seconds apart, spanning 5 seconds including the current reading. Within each session the first 10 rows are warm-up. Column order is defined in **MachineLearning/Results/Models/schema.json**. Each feature block follows this ordered signal list.

| Position | Signal and unit |
| --- | --- |
| 1 | Spindle temperature, °C |
| 2 | Vibration RMS proxy, mm/s |
| 3 | Actual spindle speed, RPM |
| 4 | Commanded spindle speed, RPM |
| 5 | Motor current, A |
| 6 | Tool wear, % |
| 7 | Cutting force, N |
| 8 | Coolant level, % |
| 9 | RPM deviation, commanded minus actual RPM |

The five blocks are current, arithmetic mean, population standard deviation (divide by 11), five-second rate (current minus oldest divided by 5), and recent one-second rate (current minus the sample two positions back divided by 1). Rates use signal units per second. Compute in float64 and cast the feature vector to float32 for the model. IDs, timestamps, elapsed time, machine state, scenario, injected severity, labels and cycle count are excluded from model inputs.

Logistic Regression, Random Forest, and XGBoost are compared on six-way diagnosis. Isolation Forest is a separate detector fitted only on normal-labeled training readings. Its anomaly score is the negative of the model's score_samples value. The 95th percentile on normal validation observations defines its comparison cutoff. The score has no probability interpretation. Validation permutation importance reports the change in macro F1 after shuffling a single engineered column. Correlated columns can share importance.

## Early warning

A separate logistic model predicts whether the **first confirmed critical sensor condition** will occur within 30 seconds. An event is confirmed on the fourth consecutive critical reading (1.5 seconds after the first). A sample is critical when temperature ≥78 °C, vibration ≥6 mm/s, motor current ≥23 A, tool wear ≥75%, cutting force ≥650 N, or coolant ≤15%. The target is a simulated sensor event, which can occur after injection. The event definition does not use the injected label.

Exclude observations at or after the first qualifying critical run starts and observations currently reading critical. Negative windows require 30 seconds of future coverage. A known positive can be kept even if the session ends before 30 seconds. Future readings determine evaluation labels only. The threshold maximizes validation sample F1 on the grid 0.05 through 0.95. Test lead time runs from the earliest in-window threshold crossing to confirmation. A missed event has no qualifying crossing. False-alarm rate is the fraction of eligible negative samples crossing the warning threshold. Because adjacent windows overlap, sample-level statistics do not represent independent alerts.

Existing telemetry supports this threshold-crossing target. It does not establish a predictable precursor before externally scheduled injection, a physical failure time, or remaining useful life. No additional dataset or Unity generator change was needed for this defined target.

## Reproduce

Run from the project root with Python 3.12. The existing workspace uses the bundled Codex Python interpreter to create a local virtual environment.

```powershell
python -m venv MachineLearning/.venv
$mlPython = '.\MachineLearning\.venv\Scripts\python.exe'
& $mlPython -m pip install -r MachineLearning/requirements.txt
& $mlPython MachineLearning/train.py
& $mlPython MachineLearning/train.py --output Logs/Phase05Replay
& $mlPython MachineLearning/verify.py Logs/Phase05Replay
```

Use a fresh output directory when comparing runs. Wall-clock measurements vary. Identical inputs, software versions and seeds are required when comparing reproducibility.

## JSON inference contract

Pass one JSON object on stdin to **MachineLearning/infer.py**. Set **samples** to an array of chronological objects from one session. Each object contains **elapsed_s** plus the eight channel keys in the schema. Provide 11 or more samples. The model uses the latest 11 and checks their timestamps, sampling interval and physical simulation ranges. Supply the optional boolean **critical_event_seen** if the caller has latched a confirmed critical condition this session. It controls warning availability and is excluded from the model vector.

The script emits a single JSON object with status, model version, predicted fault, classification confidence, anomaly score, early-warning probability, affected component, and a predefined maintenance recommendation. An unavailable prediction carries a reason. Early warning is nullable when the current sample is critical or when the caller has latched a prior critical condition. Classification confidence is a model probability on synthetic data and may be overconfident. Affected component and guidance come from a fixed lookup using the predicted class. Load only trusted joblib files.

```powershell
$examples = Get-Content MachineLearning/Results/held_out_examples.json -Raw | ConvertFrom-Json
$examples.BearingDegradation | ConvertTo-Json -Depth 6 | & $mlPython MachineLearning/infer.py
```

## Unity integration recommendation

For future offline Android operation, port the 11-sample feature extractor to C# and replay identical test windows before integrating a runtime. Try the verified ONNX export against Unity’s supported operators. For a tree ensemble that uses the ONNX-ML domain, validate an Android ARM64 ONNX Runtime bridge or export tree traversal to C# if Unity's importer rejects the operator. Benchmark on the target device. The Python CLI is useful as the reference implementation during development. No Android or Unity inference has been verified in Phase 5. [Unity Sentis documentation](https://docs.unity3d.com/6000.0/Documentation/Manual/com.unity.ai.inference.html)

## Limitations

The dataset is synthetic and has only six independently held-out test sessions. Observations within a session are correlated. High classification scores can reflect simulator-specific fault signatures. The alert model is a research demonstration and supplies no validated industrial reliability, field calibration or basis for maintenance decisions on real equipment.

## Measured results

The verified input contains 10,830 paired samples and 30 sessions, with zero missing cells, duplicate rows or duplicate keys. The six raw label counts are 4,312 Normal, 1,237 overheating, 1,187 bearing degradation, 1,390 excessive tool wear, 1,364 overload, and 1,340 low coolant. After warm-up, the train/validation/test counts are 6,318/2,106/2,106.

| Diagnosis model | Validation accuracy | Validation macro F1 | Training grouped CV macro F1 (mean) | Fit (s) | Predict 2,106 validation windows (s) |
| --- | ---: | ---: | ---: | ---: | ---: |
| Logistic Regression | 95.63% | 95.38% | 89.57% | 0.344 | 0.0027 |
| Random Forest | 93.21% | 92.29% | 87.82% | 2.652 | 0.0922 |
| XGBoost | 80.25% | 76.56% | 81.54% | 2.727 | 0.0213 |

Logistic Regression was selected using validation macro F1. Held-out results were **96.01% accuracy**, **96.54% macro precision**, **94.74% macro recall**, **95.49% macro F1**, and **96.00% weighted F1**. Mean measured single-window probability inference time was 0.67 ms on the development machine, excluding loading and feature extraction. Diagnostic log loss was 0.1606, and the summed multiclass Brier score was 0.0621. See evaluation.json for the per-class report, confusion matrix, split IDs, all timings and audit.

The Isolation Forest's binary held-out accuracy was 45.68% and macro F1 was 41.86% at the validation cutoff. Treat its score as experimental.

The separate 30-second warning model had **86.73% precision**, **34.63% recall**, and a **1.80% false-alarm sample rate** at a validation-selected threshold of 0.75. It detected 4 of 5 held-out critical events. Lead times were 5.5, 8, 29 and 30 seconds, with a median of 18.5 seconds. Its Brier score of 0.1086 improved on 0.1893 for the constant training-prevalence baseline. For example, the 0.4–0.6 bin averaged 0.499 predicted probability with 0.730 observed positives. The calibration assessment is descriptive given the small sample of independent sessions.

The eight 240-DPI figures are under **MachineLearning/Results/Plots**. Models, preprocessing, schema, and portable exports are under **MachineLearning/Results/Models**. Feature importance is available as CSV alongside the evaluation report. All 270 pre-change project files continue to match the verified Phase 5 checkpoint, including Unity and the original dataset.

## Export and verification

The local virtual environment uses Python 3.12.14 and the frozen requirements passed pip check. CPU ONNX Runtime agreed with the Python class labels on all evaluated held-out inputs.

| Export | Windows checked | Maximum absolute numerical difference |
| --- | ---: | ---: |
| classifier.onnx | 2,106 | 4.18 × 10⁻⁷ |
| early_warning.onnx | 1,117 | 2.39 × 10⁻⁷ |
| anomaly.onnx | 2,106 | 1.58 × 10⁻⁷ |

The diagnosis and warning comparisons use probabilities. The anomaly graph emits the Isolation Forest label and decision function. To match the CLI's positive anomaly score, use **0.5 − decision_function** with this export's auto-contamination offset. The trained validation cutoff is in schema.json and differs from the estimator's native label cutoff. The compact logistic ONNX graphs include scaling. A direct C# port of scaling and logistic scoring is another offline option if the chosen Unity backend cannot import the exported classifier operators. Test the C# feature vector and scores against the held-out fixtures before deploying.

The CLI fixtures exercise a held-out normal session and bearing degradation session, and the verifier checks short windows, missing sensor keys and invalid values. An independent training replay repeated the session split, diagnosis results, warning results and model fixture outputs. See **Logs/phase-05-final.log** for the last regression run.
