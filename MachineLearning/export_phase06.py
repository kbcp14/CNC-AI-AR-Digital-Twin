"""Export immutable Phase 5 parameters and independent held-out parity inputs."""
import json
import sys
from pathlib import Path

import joblib
import numpy as np
import onnx

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "MachineLearning"))
from train import prepare, windows, CLASSES
from features import CHANNELS, WINDOW

results = ROOT / "MachineLearning/Results"
models = results / "Models"
schema = json.loads((models / "schema.json").read_text())
target = ROOT / "Assets/CNC/AI/Resources"


def export(name):
    pipeline = joblib.load(models / f"{name}.joblib")
    scaler, estimator = pipeline.steps[0][1], pipeline.steps[1][1]
    graph = onnx.load(models / f"{name}.onnx")
    print(name, [(n.domain, n.op_type) for n in graph.graph.node],
          [(v.name, [d.dim_value or "N" for d in v.type.tensor_type.shape.dim])
           for v in [*graph.graph.input, *graph.graph.output]])
    return pipeline, dict(mean=scaler.mean_.tolist(), scale=scaler.scale_.tolist(),
                          weights=estimator.coef_.ravel().tolist(),
                          intercept=estimator.intercept_.tolist())


diagnosis, a = export("classifier")
warning, b = export("early_warning")
joined, _, _, _ = prepare()
held = json.loads((results / "evaluation.json").read_text())["split"]["test"]
x, metadata = windows(joined, held)
prob = diagnosis.predict_proba(x)
early = warning.predict_proba(x)[:, 1]
fixtures = []
for label in CLASSES + ["EarlyWarning"]:
    if label == "EarlyWarning":
        valid = metadata.early.eq(1).to_numpy()
        rank = early
    else:
        n = CLASSES.index(label)
        valid = metadata.fault_ground_truth.eq(label).to_numpy() & (prob.argmax(axis=1) == n)
        rank = prob[:, n]
    index = int(np.argmax(np.where(valid, rank, -1)))
    assert valid[index]
    row = metadata.iloc[index]
    samples = joined[(joined.session_id == row.session_id) & (joined.sample_index <= row.sample_index)]
    fixtures.append(dict(name=label, samples=samples.tail(WINDOW)[CHANNELS].to_numpy().ravel().tolist(),
                         features=x[index].tolist(), diagnosis=prob[index].tolist(), warning=float(early[index])))
(target / "CncTrainedModels.json").write_text(json.dumps(dict(version=schema["version"],
    labels=CLASSES, features=schema["feature_order"], threshold=schema["early_threshold"],
    diagnosis=a, warning=b), indent=2))
(ROOT / "Assets/CNC/Editor/CncHeldOutParity.json").write_text(json.dumps(dict(cases=fixtures), indent=2))
