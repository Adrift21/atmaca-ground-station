"""Reference implementation of the ATMACA flight metrics (RAD UC-19, success criteria SC-2..SC-6).

This is the *specification by code* for the C# metric engine: the ground station must produce the
same values (within the tolerances in check_truth.py) for the synthetic flights in ../samples.

Input: normalized sample CSV (see synthlog.COLUMNS). Times in seconds, distances in metres.
"""
import csv
import math
import statistics

M_PER_DEG_LAT = 111_320.0


def load(path):
    rows = list(csv.DictReader(open(path)))
    out = []
    for r in rows:
        out.append({
            "t": float(r["time_s"]), "armed": int(r["armed"]), "lat": float(r["lat"]), "lon": float(r["lon"]),
            "alt": float(r["alt_m"]), "speed": float(r["ground_speed_ms"]), "mah": float(r["mah_drawn"]),
            "mode": r["flight_mode"], "reason": r["rth_reason"], "failsafe": int(r["failsafe"]),
            "link": int(r["rc_link_ok"]), "centered": int(r["sticks_centered"]),
        })
    home = out[0]
    k_lon = M_PER_DEG_LAT * math.cos(math.radians(home["lat"]))
    for s in out:
        s["x"] = (s["lon"] - home["lon"]) * k_lon
        s["y"] = (s["lat"] - home["lat"]) * M_PER_DEG_LAT
        s["d"] = math.hypot(s["x"], s["y"])
    return out


# ------------------------------------------------------------------ events
def events(samples):
    ev = [("arm", samples[0]["t"], "")]
    prev = samples[0]
    for s in samples[1:]:
        if s["mode"] != prev["mode"]:
            ev.append(("mode", s["t"], s["mode"]))
            if s["mode"] == "RTH":
                ev.append(("rth_start", s["t"], s["reason"] or "PILOT"))
        if prev["link"] == 1 and s["link"] == 0:
            ev.append(("link_lost", s["t"], ""))
        if prev["failsafe"] == 0 and s["failsafe"] == 1:
            ev.append(("failsafe", s["t"], ""))
        if prev["armed"] == 1 and s["armed"] == 0:
            ev.append(("disarm", s["t"], ""))
        prev = s
    return ev


def first(ev, kind, detail=None):
    for k, t, d in ev:
        if k == kind and (detail is None or d == detail):
            return t
    return None


# ------------------------------------------------------------------ SC-2 position hold
def hover_segments(samples, min_len=20.0):
    segs, start = [], None
    for i, s in enumerate(samples):
        ok = s["mode"] == "EASY" and s["centered"] == 1 and s["armed"] == 1
        if ok and start is None:
            start = i
        if (not ok or i == len(samples) - 1) and start is not None:
            end = i if not ok else i + 1
            if samples[end - 1]["t"] - samples[start]["t"] >= min_len:
                segs.append((start, end))
            start = None
    return segs


def hover_drift(samples, settle=2.0):
    """Hold point = position at segment start; evaluate from start + settle to segment end."""
    res = []
    for a, b in hover_segments(samples):
        h = samples[a]
        win = [s for s in samples[a:b] if s["t"] >= h["t"] + settle - 1e-9]
        dist = [math.hypot(s["x"] - h["x"], s["y"] - h["y"]) for s in win]
        dalt = [s["alt"] - h["alt"] for s in win]
        res.append({"start_s": h["t"], "end_s": samples[b - 1]["t"],
                    "rms_m": math.sqrt(sum(v * v for v in dist) / len(dist)), "max_m": max(dist),
                    "alt_rms_m": math.sqrt(sum(v * v for v in dalt) / len(dalt))})
    return res


# ------------------------------------------------------------------ SC-6 geofence
def fence(samples, R, confirm=1.0, H=None):
    first_exceed = None
    for s in samples:
        if s["d"] > R:
            first_exceed = first_exceed if first_exceed is not None else s["t"]
            if s["t"] - first_exceed >= confirm - 1e-9:
                break
        else:
            first_exceed = None
    if first_exceed is None:
        return None
    confirmed = first_exceed + confirm
    ev = events(samples)
    rth = next((t for k, t, d in ev if k == "rth_start" and d == "FENCE" and t >= first_exceed), None)
    release = next((t for k, t, d in ev if k == "mode" and d == "EASY" and rth and t > rth), None)
    episode = [s for s in samples if first_exceed <= s["t"] <= (release or samples[-1]["t"])]
    out = {"first_exceed_s": first_exceed, "confirmed_s": confirmed, "rth_start_s": rth,
           "response_s": None if rth is None else rth - confirmed,
           "overshoot_h_m": max(s["d"] for s in episode) - R, "release_s": release}
    if H is not None:
        out["overshoot_v_m"] = max(0.0, max(s["alt"] for s in episode) - H)
    return out


# ------------------------------------------------------------------ SC-5 battery RTH
def battery_rth(samples, C, r, L, k, warning=5.0):
    ev = events(samples)
    rth = first(ev, "rth_start", "BATTERY")
    if rth is None:
        return None
    trig_t = rth - warning
    trig = min(samples, key=lambda s: abs(s["t"] - trig_t))
    thr = C * (1 - r) - L - k * trig["d"]
    last = [s for s in samples if s["armed"] == 1][-1]
    return {"rth_start_s": rth, "trigger_s": trig["t"], "trigger_mah": trig["mah"], "threshold_mah": thr,
            "threshold_error_mah": trig["mah"] - thr, "remaining_mah": C - samples[-1]["mah"],
            "landing_error_m": last["d"]}


def return_cost(samples):
    """k = charge used in the horizontal return leg / horizontal distance at the end of the climb."""
    ev = events(samples)
    rth = first(ev, "rth_start")
    if rth is None:
        return None
    seg = [s for s in samples if s["t"] >= rth and s["mode"] == "RTH"]
    climb_end = next((s for s in seg if s["speed"] > 1.0), None)
    if climb_end is None:
        return None
    after = [s for s in seg if s["t"] > climb_end["t"]]
    descent = next((after[i] for i in range(1, len(after)) if after[i]["alt"] < after[i - 1]["alt"] - 0.05), None)
    if descent is None:
        return None
    return (descent["mah"] - climb_end["mah"]) / climb_end["d"]


def estimate_k(flights):
    """Median of per-flight return costs (UC-23 alternative 23.1). Needs >= 3 flights."""
    ks = [k for k in (return_cost(f) for f in flights) if k]
    return (statistics.median(ks), len(ks)) if len(ks) >= 3 else (None, len(ks))


# ------------------------------------------------------------------ SC-4 failsafe
def failsafe(samples):
    ev = events(samples)
    lost = first(ev, "link_lost")
    rth = first(ev, "rth_start", "FAILSAFE")
    if lost is None or rth is None:
        return None
    regained = next((s["t"] for s in samples if s["t"] > rth and s["mode"] not in ("RTH", "LAND")), None)
    restored = next((s["t"] for s in samples if s["t"] > rth and s["link"] == 1), None)
    return {"link_lost_s": lost, "rth_start_s": rth, "response_s": rth - lost, "link_restored_s": restored,
            "control_regained_s": regained}
