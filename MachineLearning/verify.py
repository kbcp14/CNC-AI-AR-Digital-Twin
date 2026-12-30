import json
import subprocess
import sys
from pathlib import Path

import numpy as np

from features import CHANNELS, FEATURES, WINDOW, extract
from infer import predict
from train import prepare, windows

ROOT = Path(__file__).resolve().parent
results = ROOT / "Results"
reference = json.loads((results / "evaluation.json").read_text())
joined, _, groups, audit = prepare()
assert groups == reference["split"]
assert [len(groups[name]) for name in ("train", "validation", "test")] == [18, 6, 6]
assert not any(set(groups[a]) & set(groups[b]) for a, b in
               (("train", "test"), ("train", "validation"), ("validation", "test")))
assert len(FEATURES) == 45 and all(any(feature.startswith(sensor + "_")
                                     for sensor in CHANNELS + ["rpm_deviation"]) for feature in FEATURES)
x, rows = windows(joined, groups["test"])
assert len(x) == 2106 and set(rows.session_id) == set(groups["test"])
v = np.arange(12 * len(CHANNELS), dtype=float).reshape(12, len(CHANNELS))
assert np.array_equal(extract(v)[0], extract(v[:-1])[0])
assert np.array_equal(extract(v)[-1], extract(v[-WINDOW:])[0])

examples = json.loads((results / "held_out_examples.json").read_text())
for label, item in examples.items():
    process = subprocess.run([sys.executable, str(ROOT / "infer.py")], input=json.dumps(item),
                             text=True, capture_output=True, check=True)
    result = json.loads(process.stdout)
    assert result["status"] == "available" and result["predicted_fault"] == item["expected"]
    assert 0 <= result["classification_confidence"] <= 1
    print(f"Held-out {label}: predicted {result['predicted_fault']}, confidence {result['classification_confidence']:.4f}")
normal = examples["Normal"]["samples"]
assert predict({"samples": normal[:-1]})["status"] == "unavailable"
assert predict({"samples": [*normal[:-1], {"elapsed_s": normal[-1]["elapsed_s"]}]})["status"] == "unavailable"
assert predict({"samples": [*normal[:-1], dict(normal[-1], actual_rpm=float("nan"))]})["status"] == "unavailable"

if len(sys.argv) == 2:
    replay = json.loads((Path(sys.argv[1]) / "evaluation.json").read_text())
    for key in ("selected", "split", "test", "per_class", "confusion_matrix", "early", "anomaly", "onnx"):
        assert replay[key] == reference[key], key
    for name, result in reference["comparison"].items():
        for key in ("validation", "cv_macro_f1"):
            assert replay["comparison"][name][key] == result[key], (name, key)
    replay_examples = json.loads((Path(sys.argv[1]) / "held_out_examples.json").read_text())
    assert examples == replay_examples
    print("Independent training replay reproduced splits, metrics, export parity and fixture predictions.")
print("Dataset, split, causal feature, model loading and JSON checks executed.")
