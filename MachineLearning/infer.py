import json
import sys
from pathlib import Path

import joblib
import numpy as np

from features import CHANNELS, STEP, WINDOW, extract

MODEL_DIR = Path(__file__).resolve().parent / "Results" / "Models"
GUIDANCE = {
    "Normal": (None, "Continue routine monitoring."),
    "SpindleOverheating": ("Spindle", "Inspect spindle cooling and ventilation."),
    "BearingDegradation": ("Spindle bearings", "Inspect bearing condition and lubrication."),
    "ExcessiveToolWear": ("Cutting tool", "Inspect the cutting edge and replace the tool if needed."),
    "MotorOverload": ("Spindle motor", "Review cutting load, feeds and motor condition."),
    "LowCoolant": ("Coolant system", "Inspect coolant level, circulation and possible leaks."),
}


def unavailable(version=None):
    return dict(status="unavailable", model_version=version, predicted_fault=None,
                    classification_confidence=None, anomaly_score=None, early_warning_probability=None,
                    affected_component=None, maintenance_recommendation=None,
                    recommendation_source="predefined lookup")


def predict(payload):
    schema = json.loads((MODEL_DIR / "schema.json").read_text())
    response = unavailable(schema["version"])
    try:
        samples = payload["samples"]
        critical_seen = payload.get("critical_event_seen", False)
        if not isinstance(critical_seen, bool):
            raise ValueError("critical_event_seen must be boolean")
        if not isinstance(samples, list) or len(samples) < WINDOW:
            raise ValueError("At least 11 chronological samples are required")
        window = samples[-WINDOW:]
        times = np.array([sample["elapsed_s"] for sample in window], dtype=float)
        if not np.isfinite(times).all() or times[0] < 0 or not np.allclose(np.diff(times), STEP, atol=1e-4, rtol=0):
            raise ValueError("Timestamps must be consecutive at 0.5-second spacing")
        readings = np.array([[sample[name] for name in CHANNELS] for sample in window], dtype=float)
        maxima = [150, 20, 6000, 6000, 45, 100, 1200, 100]
        if not np.isfinite(readings).all() or (readings < 0).any() or (readings > maxima).any():
            raise ValueError("Sensor readings are outside supported simulation ranges")
        if (readings[:, 3] < 500).any():
            raise ValueError("Commanded RPM must be at least 500")
        x = extract(readings)
    except (KeyError, ValueError, TypeError, OverflowError) as exc:
        response["reason"] = str(exc)
        return response
    classifier = joblib.load(MODEL_DIR / "classifier.joblib")
    anomaly = joblib.load(MODEL_DIR / "anomaly.joblib")
    early = joblib.load(MODEL_DIR / "early_warning.joblib")
    probabilities = classifier.predict_proba(x)[0]
    column = int(probabilities.argmax())
    label = schema["class_labels"][int(classifier.classes_[column])]
    component, guidance = GUIDANCE[label]
    response.update(status="available", predicted_fault=label, classification_confidence=float(probabilities[column]),
                    anomaly_score=float(-anomaly.score_samples(x)[0]), affected_component=component,
                    maintenance_recommendation=guidance)
    temp, vibration, _, _, current, wear, force, coolant = readings[-1]
    if not critical_seen and temp < 78 and vibration < 6 and current < 23 and wear < 75 and force < 650 and coolant > 15:
        response["early_warning_probability"] = float(early.predict_proba(x)[0, 1])
    else:
        response["early_warning_reason"] = "Critical condition active or already confirmed this session"
    return response


if __name__ == "__main__":
    try:
        result = predict(json.load(sys.stdin))
    except (OSError, ValueError, TypeError) as error:
        result = dict(unavailable(), reason=str(error))
    print(json.dumps(result, allow_nan=False))
