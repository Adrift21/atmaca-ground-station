"""Compare the reference metrics with the ground truth of the synthetic flights.

    python synthlog.py ../samples && python check_truth.py ../samples

The C# metric engine must pass the same comparisons (port this file to an xUnit test).
"""
import json
import os
import sys

import metrics_ref as M

T_TIME, T_DIST, T_MAH = 0.15, 0.15, 3.0
fails = 0


def check(name, got, want, tol):
    global fails
    ok = got is not None and abs(got - want) <= tol
    fails += 0 if ok else 1
    print(f"  {'OK ' if ok else 'BAD'} {name:28s} got {got if got is None else round(got, 3):>10}  want {want}")


d = sys.argv[1] if len(sys.argv) > 1 else "../samples"
J = lambda n: json.load(open(os.path.join(d, n + ".truth.json")))
L = lambda n: M.load(os.path.join(d, n + ".csv"))

for n in ("hover_before_tuning", "hover_after_tuning"):
    print(n)
    t, h = J(n), M.hover_drift(L(n))
    check("segments found", len(h), 1, 0)
    check("drift RMS [m]", h[0]["rms_m"], t["hover_drift_rms_m"], 0.05)
    check("drift max [m]", h[0]["max_m"], t["hover_drift_max_m"], 0.05)
    check("altitude RMS [m]", h[0]["alt_rms_m"], t["alt_hold_rms_m"], 0.05)

print("guest_fence")
t, f = J("guest_fence"), M.fence(L("guest_fence"), R=50.0, confirm=1.0, H=30.0)
check("response [s]", f["response_s"], t["fence_response_s"], T_TIME)
check("overshoot horizontal [m]", f["overshoot_h_m"], t["fence_overshoot_h_m"], T_DIST)
check("overshoot vertical [m]", f["overshoot_v_m"], t["fence_overshoot_v_m"], T_DIST)
check("release [s]", f["release_s"], t["release_s"], T_TIME)

print("battery_rth")
t, s = J("battery_rth"), L("battery_rth")
b = M.battery_rth(s, C=3000, r=0.2, L=150, k=0.9, warning=5.0)
check("RTH start [s]", b["rth_start_s"], t["rth_start_s"], T_TIME)
check("threshold error [mAh]", b["threshold_error_mah"], t["battery_threshold_error_mah"], T_MAH)
check("remaining [mAh]", b["remaining_mah"], t["remaining_mah"], T_MAH)
check("landing error [m]", b["landing_error_m"], t["landing_error_m"], T_DIST)
check("return cost k [mAh/m]", M.return_cost(s), t["k_estimate_mAh_per_m"], 0.02)

print("failsafe_rth")
t, f = J("failsafe_rth"), M.failsafe(L("failsafe_rth"))
check("response [s]", f["response_s"], t["failsafe_response_s"], T_TIME)
check("link restored [s]", f["link_restored_s"], t["link_restored_s"], T_TIME)
check("control regained [s]", f["control_regained_s"], t["control_regained_s"], 0.25)

print("\nFAILURES:", fails)
sys.exit(1 if fails else 0)
