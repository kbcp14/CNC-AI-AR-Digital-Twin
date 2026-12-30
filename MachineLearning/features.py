import numpy as np

CHANNELS = ["temperature_c", "vibration_mm_s", "actual_rpm", "commanded_rpm",
            "motor_current_a", "tool_wear_pct", "cutting_force_n", "coolant_pct"]
SIGNALS = CHANNELS + ["rpm_deviation"]
STEP = 0.5
WINDOW = 11
FEATURES = [f"{signal}_{stat}" for stat in
            ("current", "mean", "std", "rate", "recent_rate") for signal in SIGNALS]


def extract(readings):
    values = np.asarray(readings, dtype=np.float64)
    if values.ndim != 2 or values.shape[1] != len(CHANNELS) or not np.isfinite(values).all():
        raise ValueError("Expected finite sensor readings in schema order")
    if len(values) < WINDOW:
        raise ValueError("At least 11 consecutive samples are required")
    values = np.column_stack((values, values[:, 3] - values[:, 2]))
    windows = np.lib.stride_tricks.sliding_window_view(values, WINDOW, axis=0)
    current = windows[:, :, -1]
    return np.concatenate((current, windows.mean(axis=2), windows.std(axis=2),
                           (current - windows[:, :, 0]) / 5,
                           (current - windows[:, :, -3]) / 1), axis=1).astype(np.float32)
