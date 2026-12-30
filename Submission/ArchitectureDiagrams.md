# Editable architecture diagrams

Edit the Mermaid source blocks in this file. A Mermaid-compatible Markdown viewer renders the diagrams.

## Overall system architecture

```mermaid
flowchart LR
U[Operator] --> D[Desktop dashboard]
U --> A[Android AR HUD]
D --> M[CNC runtime]
A --> M
M --> T[Telemetry]
T --> I[Offline scoring]
T --> C[CSV evidence]
C --> P[Python training and evaluation]
P --> E[Fitted parameter export]
E --> I
I --> D
I --> A
```

## CNC digital twin architecture

```mermaid
flowchart LR
B[Buttons and RPM command] --> M[CncMachine]
M --> S[Machine state and engagement]
M --> X[Spindle and X Y Z transforms]
S --> V[CncTelemetry and sensor model]
V --> H[Live graphs and rule alerts]
V --> P[CncLiveInference]
P --> F[Component highlighting and guidance]
```

## Sensor simulation data flow

```mermaid
flowchart LR
S[State, actual RPM and engagement] --> U[0.1 s process step]
F[Fault selection and ramped severity] --> U
R[Seeded noise and process parameters] --> U
U --> T[Seven readings and RPM command]
T --> L[Live display and rule thresholds]
T --> W[0.5 s inference snapshot]
T --> C[Measurement CSV]
F --> G[Separate ground-truth CSV]
```

## Machine learning training pipeline

```mermaid
flowchart LR
A[Measurements and ground truth] --> J[Join by session and sample]
J --> S[Split 18 train, 6 validation, 6 test sessions]
S --> W[Create causal windows per session]
W --> M[Fit scalers and candidate models on training]
M --> V[Select using validation macro F1]
V --> T[Evaluate held-out test sessions]
T --> E[Export artifacts and parity fixtures]
```

## Real-time AI inference pipeline

```mermaid
flowchart LR
S[Eight numeric channels] --> R[Bounded 11-sample history]
R --> H{Valid full window?}
H -->|No| U[Warming up or unavailable]
H -->|Yes| F[Build and scale 45 features]
F --> D[Six-class softmax]
F --> W[30-second sigmoid]
W --> C[Suppress when current or latched critical]
D --> L[Dashboard and prediction CSV]
C --> L
```

## AR application architecture

```mermaid
flowchart LR
A[ARCore provider] --> X[XR Origin and tracked camera]
X --> P[Horizontal plane and raycast managers]
P --> R[Reticle and placement pose]
R --> N[Anchor and single CNC prefab]
N --> I[Telemetry, diagnosis and labels]
H[Safe-area mobile HUD] --> N
I --> H
F[Fixed-camera fallback] --> N
```

## Fault diagnosis workflow

```mermaid
flowchart LR
O[Inject scenario] --> S[Sensor response]
O --> G[Ground truth display]
S --> R[Rule thresholds]
S --> M[Trained classifier]
M --> C{Consistent diagnosis?}
C -->|Yes| H[Highlight predicted component]
C -->|Pending| D[Show available model output]
H --> E[Predefined educational guidance]
```

## Android application workflow

```mermaid
flowchart LR
L[Launch APK] --> C{AR support, services and permission?}
C -->|Available| S[Scan horizontal surface]
C -->|Unavailable| P[Simulation preview]
S --> T[Tap reticle to anchor]
P --> T
T --> U[Operate CNC and inspect]
U --> M[Move, scale or rotate]
U --> R[Reset placement]
R --> C
```

## Use case diagram

```mermaid
flowchart LR
O[Operator or student] --- S([Start, stop or reset mill])
O --- F([Inject and clear a fault])
O --- A([Observe telemetry and AI outputs])
O --- P([Place or reposition in AR])
O --- G([Inspect component and read guidance])
L[Researcher] --- E([Generate session data])
L --- V([Train and validate models])
```

## System flowchart

```mermaid
flowchart LR
A([Open desktop or mobile]) --> B[Initialize runtime]
B --> C{Machine ready?}
C -->|Await placement| B
C -->|Ready| D[Start machining]
D --> E[Sample telemetry and update visuals]
E --> F{Emergency, stop or reset?}
F -->|Continue| E
F -->|Emergency| G[Latch and stop motion]
F -->|Stop| I[Stop and retain position]
F -->|Reset| H[Clear latch and restore defaults]
G --> H
H --> C
I --> C
```
