import argparse
import hashlib
import json
from pathlib import Path
from time import perf_counter

import joblib
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
import pandas as pd
from sklearn.ensemble import IsolationForest, RandomForestClassifier
from sklearn.inspection import permutation_importance
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import (classification_report, confusion_matrix, accuracy_score, f1_score,
                             precision_score, recall_score, brier_score_loss, log_loss)
from sklearn.model_selection import StratifiedGroupKFold, cross_val_score
from sklearn.pipeline import make_pipeline
from sklearn.preprocessing import FunctionTransformer, StandardScaler

from features import CHANNELS, FEATURES, STEP, WINDOW, extract

ROOT = Path(__file__).resolve().parent
DATA = ROOT.parent / "SampleData" / "CNCPhase03"
SEED = 2026
CLASSES = sorted(["Normal", "SpindleOverheating", "BearingDegradation",
                  "ExcessiveToolWear", "MotorOverload", "LowCoolant"])


def prepare():
    names = ["measurements", "ground_truth", "sessions"]
    raw = {name: pd.read_csv(DATA / (name + ".csv")) for name in names}
    audit = {name: {"rows": len(df), "missing": df.isna().sum().to_dict(),
                    "duplicate_rows": int(df.duplicated().sum()),
                    "sha256": hashlib.sha256((DATA / (name + ".csv")).read_bytes()).hexdigest()}
             for name, df in raw.items()}
    keys = ["session_id", "sample_index"]
    for name, df in raw.items():
        key = ["session_id"] if name == "sessions" else keys
        audit[name]["duplicate_keys"] = int(df.duplicated(key).sum())
        if df.isna().any().any() or audit[name]["duplicate_keys"]:
            raise ValueError(f"Invalid {name} input")
    joined = raw["measurements"].merge(raw["ground_truth"], on=keys, how="outer",
                                        indicator=True, validate="one_to_one")
    assert len(joined) == 10830 and joined["_merge"].eq("both").all()
    manifest = raw["sessions"]
    assert set(joined.session_id) == set(manifest.session_id) and len(manifest) == 30
    assert set(joined.fault_ground_truth) == set(CLASSES)
    audit["classes"] = joined.fault_ground_truth.value_counts().to_dict()
    audit["sensor_correlation"] = joined[CHANNELS].corr().to_dict()
    split = {name: [] for name in ("train", "validation", "test")}
    rng = np.random.default_rng(SEED)
    for _, group in manifest.groupby("planned_fault", sort=True):
        ids = rng.permutation(sorted(group.session_id))
        assert len(ids) == 5
        for name, selection in zip(split, (ids[:3], ids[3:4], ids[4:])):
            split[name].extend(selection.tolist())
    assert len(set(sum(split.values(), []))) == 30
    return joined, manifest, split, audit


def windows(joined, ids):
    parts = []
    for session, group in joined[joined.session_id.isin(ids)].groupby("session_id"):
        g = group.sort_values("sample_index").reset_index(drop=True)
        assert np.array_equal(g.sample_index, np.arange(len(g)))
        assert np.allclose(np.diff(g.elapsed_s), STEP)
        assert np.all(np.diff(pd.to_datetime(g.timestamp_utc, utc=True).dt.as_unit("ns").astype("int64")) == 500_000_000)
        critical = ((g.temperature_c >= 78) | (g.vibration_mm_s >= 6) | (g.motor_current_a >= 23)
                    | (g.tool_wear_pct >= 75) | (g.cutting_force_n >= 650) | (g.coolant_pct <= 15))
        # An event is confirmed at the fourth consecutive critical sample.
        hits = np.flatnonzero(critical.rolling(4).sum().eq(4))
        event = float(g.elapsed_s.iloc[hits[0]]) if len(hits) else np.nan
        onset = event - 1.5 if np.isfinite(event) else np.inf
        meta = g.iloc[WINDOW - 1:].copy()
        meta["event_s"] = event
        eligible = (~critical.iloc[WINDOW - 1:]) & (meta.elapsed_s < onset) & ((meta.elapsed_s + 30 <= g.elapsed_s.iloc[-1]) | meta.elapsed_s.add(30).ge(event))
        meta["early"] = np.where(eligible, meta.elapsed_s.add(30).ge(event).astype(int), -1)
        parts.append((extract(g[CHANNELS].to_numpy()), meta))
    return np.concatenate([x for x, _ in parts]), pd.concat([m for _, m in parts], ignore_index=True)


def metrics(y, pred):
    return {"accuracy": accuracy_score(y, pred), "macro_f1": f1_score(y, pred, average="macro"),
            "weighted_f1": f1_score(y, pred, average="weighted"),
            "macro_precision": precision_score(y, pred, average="macro", zero_division=0),
            "macro_recall": recall_score(y, pred, average="macro", zero_division=0)}


def figure(path):
    plt.tight_layout()
    plt.savefig(path, dpi=240, bbox_inches="tight")
    plt.close()


def export_onnx(model, x, dest):
    import onnxruntime as ort
    from skl2onnx import convert_sklearn
    from skl2onnx.common.data_types import FloatTensorType
    estimator = model.steps[-1][1]
    if type(estimator).__module__.startswith("xgboost"):
        from onnxmltools.convert.xgboost.operator_converters.XGBoost import convert_xgboost
        from skl2onnx import update_registered_converter
        from skl2onnx.common.shape_calculator import calculate_linear_classifier_output_shapes
        update_registered_converter(type(estimator), "XGBoostClassifier",
            calculate_linear_classifier_output_shapes, convert_xgboost,
            options={"nocl": [True, False], "zipmap": [True, False]})
    is_anomaly = isinstance(estimator, IsolationForest)
    options = {} if is_anomaly else {id(estimator): {"zipmap": False}}
    graph = convert_sklearn(model, initial_types=[("features", FloatTensorType([None, x.shape[1]]))],
                            options=options, target_opset={"": 15, "ai.onnx.ml": 3})
    payload = graph.SerializeToString()
    session = ort.InferenceSession(payload, providers=["CPUExecutionProvider"])
    labels, probabilities = session.run(None, {"features": x})
    expected = model.decision_function(x) if is_anomaly else model.predict_proba(x)
    actual = probabilities.ravel() if is_anomaly else probabilities
    error = float(np.max(np.abs(actual - expected)))
    equal = bool(np.array_equal(labels.ravel(), model.predict(x)))
    if error > 1e-4 or not equal:
        raise ValueError(f"ONNX parity failed: error {error}, labels agree {equal}")
    dest.write_bytes(payload)
    return {"samples": len(x), "max_abs_error": error, "labels_match": equal}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, default=ROOT / "Results")
    parser.add_argument("--export-only", action="store_true")
    args = parser.parse_args()
    out = args.output
    if args.export_only:
        path = out / "evaluation.json"
        report = json.loads(path.read_text())
        joined, _, _, _ = prepare()
        xt, test = windows(joined, report["split"]["test"])
        for name, samples in (("classifier", xt), ("early_warning", xt[test.early.ge(0)]), ("anomaly", xt)):
            model = joblib.load(out / "Models" / (name + ".joblib"))
            report["onnx"][name] = export_onnx(model, samples, out / "Models" / (name + ".onnx"))
        path.write_text(json.dumps(report, indent=2, allow_nan=False))
        return
    plots, models = out / "Plots", out / "Models"
    for path in (plots, models): path.mkdir(parents=True, exist_ok=True)
    plt.style.use("seaborn-v0_8-whitegrid")
    joined, manifest, split, audit = prepare()
    data = {name: windows(joined, ids) for name, ids in split.items()}
    x, train = data["train"]
    xv, val = data["validation"]
    xt, test = data["test"]
    y, yv, yt = [np.searchsorted(CLASSES, df.fault_ground_truth) for df in (train, val, test)]
    candidates = {
        "Logistic Regression": make_pipeline(StandardScaler(), LogisticRegression(max_iter=1500, random_state=SEED)),
        "Random Forest": make_pipeline(FunctionTransformer(), RandomForestClassifier(n_estimators=150, min_samples_leaf=6,
                                                              random_state=SEED, n_jobs=2))}
    report = {"seed": SEED, "split": split, "audit": audit, "comparison": {},
              "windows": {name: len(values[1]) for name, values in data.items()}}
    try:
        from xgboost import XGBClassifier
        candidates["XGBoost"] = make_pipeline(FunctionTransformer(), XGBClassifier(n_estimators=100, max_depth=4,
            learning_rate=0.08, subsample=0.9, random_state=SEED, n_jobs=2, eval_metric="mlogloss"))
    except (ImportError, OSError) as exc:
        report["xgboost_unavailable"] = str(exc)

    planned = manifest.set_index("session_id").planned_fault
    # Stratify at the session level, then expand groups to row indices.
    ids = np.array(split["train"])
    fold_ids = StratifiedGroupKFold(3, shuffle=True, random_state=SEED).split(ids, planned.loc[ids], ids)
    folds = [(np.flatnonzero(train.session_id.isin(ids[a])), np.flatnonzero(train.session_id.isin(ids[b])))
             for a, b in fold_ids]
    for name, model in candidates.items():
        start = perf_counter()
        model.fit(x, y)
        training_seconds = perf_counter() - start
        start = perf_counter()
        prediction = model.predict(xv)
        inference_seconds = perf_counter() - start
        report["comparison"][name] = {"validation": metrics(yv, prediction),
            "cv_macro_f1": cross_val_score(model, x, y, cv=folds, scoring="f1_macro").tolist(),
            "training_seconds": training_seconds, "validation_inference_seconds": inference_seconds}
    selected = max(candidates, key=lambda name: report["comparison"][name]["validation"]["macro_f1"])
    classifier = candidates[selected]
    start = perf_counter()
    yp = classifier.predict(xt)
    report["test_inference_seconds"] = perf_counter() - start
    start = perf_counter()
    for _ in range(100):
        classifier.predict_proba(xt[:1])
    report["single_sample_mean_ms"] = (perf_counter() - start) * 10
    proba = classifier.predict_proba(xt)
    report.update(selected=selected, test=metrics(yt, yp), test_log_loss=log_loss(yt, proba),
                  test_multiclass_brier=float(np.mean(np.sum((np.eye(len(CLASSES))[yt] - proba)**2, axis=1))),
                  per_class=classification_report(yt, yp, target_names=CLASSES, output_dict=True, zero_division=0))
    matrix = confusion_matrix(yt, yp)
    report["confusion_matrix"] = matrix.tolist()
    importance = permutation_importance(classifier, xv, yv, scoring="f1_macro", n_repeats=3, random_state=SEED)
    pd.Series(importance.importances_mean, index=FEATURES).sort_values(ascending=False).to_csv(out / "feature_importance.csv")

    normal = train.fault_ground_truth.eq("Normal").to_numpy()
    anomaly = make_pipeline(StandardScaler(), IsolationForest(n_estimators=150, random_state=SEED, n_jobs=2))
    start = perf_counter()
    anomaly.fit(x[normal])
    anomaly_fit_seconds = perf_counter() - start
    start = perf_counter()
    score = -anomaly.score_samples(xt)
    anomaly_score_seconds = perf_counter() - start
    anomaly_threshold = float(np.quantile(-anomaly.score_samples(xv[yv == CLASSES.index("Normal")]), 0.95))
    report["anomaly"] = metrics(yt != CLASSES.index("Normal"), score >= anomaly_threshold)

    early = make_pipeline(StandardScaler(), LogisticRegression(max_iter=1500, random_state=SEED))
    masks = [df.early.ge(0).to_numpy() for df in (train, val, test)]
    start = perf_counter()
    early.fit(x[masks[0]], train.early[masks[0]])
    early_fit_seconds = perf_counter() - start
    pv = early.predict_proba(xv[masks[1]])[:, 1]
    thresholds = np.arange(.05, 1, .05)
    threshold = float(max(thresholds, key=lambda t: f1_score(val.early[masks[1]], pv >= t)))
    et = test.loc[masks[2]].copy()
    start = perf_counter()
    et["probability"] = early.predict_proba(xt[masks[2]])[:, 1]
    early_score_seconds = perf_counter() - start
    et["alert"] = et.probability.ge(threshold)
    lead, missed = [], 0
    for _, g in et.groupby("session_id"):
        event = g.event_s.iloc[0]
        if pd.isna(event): continue
        valid = g[g.alert & g.early.eq(1)]
        if valid.empty: missed += 1
        else: lead.append(float(event - valid.elapsed_s.min()))
    negatives = et.early.eq(0)
    calibration = []
    for a, b in zip(np.arange(0, 1, .2), np.arange(.2, 1.01, .2)):
        group = et[(et.probability >= a) & (et.probability <= b if b == 1 else et.probability < b)]
        if len(group):
            calibration.append({"count": len(group), "observed": float(group.early.mean()), "mean_probability": float(group.probability.mean())})
    report["early"] = {"threshold": threshold, "test_rows": len(et), "positive_rows": int(et.early.sum()),
        "precision": precision_score(et.early, et.alert, zero_division=0),
        "recall": recall_score(et.early, et.alert, zero_division=0),
        "false_alarm_sample_rate": float(et.loc[negatives, "alert"].mean()),
        "detected_events": len(lead), "missed_events": missed, "lead_seconds": lead,
        "brier": brier_score_loss(et.early, et.probability), "constant_training_prevalence_brier": brier_score_loss(et.early, np.full(len(et), train.early[masks[0]].mean())), "calibration": calibration,
        "sessions_with_event": {name: int(df.event_s.groupby(df.session_id).first().notna().sum())
                                for name, (_, df) in data.items()}}
    report["auxiliary_timings"] = dict(anomaly_training_s=anomaly_fit_seconds, anomaly_test_s=anomaly_score_seconds,
        early_training_s=early_fit_seconds, early_test_s=early_score_seconds)
    report["onnx"] = {}
    for name, model, samples in (("classifier", classifier, xt), ("early_warning", early, xt[masks[2]]), ("anomaly", anomaly, xt)):
        try:
            report["onnx"][name] = export_onnx(model, samples, models / (name + ".onnx"))
        except Exception as exc:
            report["onnx"][name] = {"error": f"{type(exc).__name__}: {exc}"}
    for name, model in (("classifier", classifier), ("early_warning", early), ("anomaly", anomaly)):
        joblib.dump(model, models / (name + ".joblib"))
        joblib.dump(model[:-1], models / (name + "_preprocessing.joblib"))
    schema = {"version": "phase5.1", "sample_interval_s": STEP, "window_samples": WINDOW,
              "channel_order": CHANNELS, "feature_order": FEATURES, "class_labels": CLASSES,
              "early_threshold": threshold, "anomaly_threshold": anomaly_threshold, "diagnosis_algorithm": selected, "early_algorithm": "Logistic Regression", "anomaly_algorithm": "Isolation Forest", "seed": SEED}
    (models / "schema.json").write_text(json.dumps(schema, indent=2))
    (out / "evaluation.json").write_text(json.dumps(report, indent=2, allow_nan=False))
    xt_examples = test.assign(expected_prediction=[CLASSES[i] for i in yp])
    fixtures = {}
    for label in ("Normal", "BearingDegradation"):
        fixture_rows = xt_examples[xt_examples.fault_ground_truth.eq(label) & xt_examples.machine_state.eq("Running")]
        if label == "Normal":
            fixture_rows = fixture_rows[fixture_rows.session_id.map(planned).eq("Normal")]
        row = fixture_rows.iloc[-20]
        history = joined[(joined.session_id == row.session_id) & (joined.sample_index <= row.sample_index)]
        fixtures[label] = {"expected": row.expected_prediction,
                           "samples": history.tail(WINDOW)[["elapsed_s"] + CHANNELS].to_dict("records")}
    (out / "held_out_examples.json").write_text(json.dumps(fixtures, indent=2))
    charts(joined, manifest, et, report, matrix, importance, plots)


def charts(joined, manifest, early, report, matrix, importance, plots):
    fig, axes = plt.subplots(2, 4, figsize=(14, 7))
    for ax, name in zip(axes.flat, CHANNELS):
        ax.hist(joined[name], bins=35, color="#16827c")
        ax.set(title=name.replace("_", " "), ylabel="Samples")
    figure(plots / "sensor-distributions.png")
    fig, ax = plt.subplots(figsize=(9, 7))
    heat = ax.imshow(joined[CHANNELS].corr(), cmap="RdBu_r", vmin=-1, vmax=1)
    ax.set_xticks(range(8), CHANNELS, rotation=45, ha="right")
    ax.set_yticks(range(8), CHANNELS)
    fig.colorbar(heat, label="Pearson correlation")
    figure(plots / "correlations.png")
    plt.figure(figsize=(8, 4))
    joined.fault_ground_truth.value_counts().sort_values().plot.barh(color="#117b77")
    plt.xlabel("Sample count")
    figure(plots / "class-distribution.png")
    fig, axes = plt.subplots(2, 1, figsize=(10, 6), sharex=True)
    for scenario in ("Normal", "BearingDegradation"):
        session = manifest[manifest.planned_fault.eq(scenario)].session_id.iloc[0]
        g = joined[joined.session_id.eq(session)]
        axes[0].plot(g.elapsed_s, g.vibration_mm_s, label=scenario)
        axes[1].plot(g.elapsed_s, g.motor_current_a, label=scenario)
    axes[0].set(ylabel="Vibration (mm/s)")
    axes[1].set(xlabel="Time (s)", ylabel="Motor current (A)")
    axes[0].legend()
    figure(plots / "fault-trends.png")
    pd.DataFrame({name: {k: result["validation"][k] for k in ("accuracy","macro_f1")}
                  for name, result in report["comparison"].items()}).T.plot.bar(rot=0, ylim=(0, 1.05),
                                                                             color=["#276f99", "#16827c"])
    plt.ylabel("Validation score")
    figure(plots / "model-comparison.png")
    fig, ax = plt.subplots(figsize=(8, 7))
    fig.colorbar(ax.imshow(matrix, cmap="Blues"), label="Rows")
    ax.set_xticks(range(6), CLASSES, rotation=40, ha="right")
    ax.set_yticks(range(6), CLASSES)
    ax.set(xlabel="Predicted", ylabel="Ground truth", title="Held-out diagnosis confusion matrix")
    for i, j in np.ndindex(matrix.shape):
        ax.text(j, i, str(matrix[i,j]), ha="center", va="center", color="white" if matrix[i,j] > matrix.max()/2 else "black")
    figure(plots / "confusion-matrix.png")
    plt.figure(figsize=(8, 6))
    pd.Series(importance.importances_mean, index=FEATURES).nlargest(12).sort_values().plot.barh(color="#16827c")
    plt.xlabel("Validation macro F1 decrease after permutation")
    figure(plots / "feature-importance.png")
    eligible = early[early.event_s.notna()]
    session = eligible.session_id.iloc[0]
    g = eligible[eligible.session_id.eq(session)]
    plt.figure(figsize=(9, 4))
    plt.plot(g.elapsed_s, g.probability, label="Model probability")
    plt.axvline(g.event_s.iloc[0], color="#b63538", label="First confirmed critical condition")
    plt.axhline(report["early"]["threshold"], ls="--", color="#755037", label="Validation threshold")
    plt.axvspan(g.event_s.iloc[0]-30, g.event_s.iloc[0], alpha=.12, color="#16827c", label="30 s warning window")
    plt.xlabel("Time (s)")
    plt.ylabel("Probability")
    plt.ylim(0, 1.05)
    plt.legend(loc="best")
    figure(plots / "early-warning.png")


if __name__ == "__main__":
    main()
