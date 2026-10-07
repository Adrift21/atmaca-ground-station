"""Figure 4 (RAD 2.0): analysis object model – pilots, flights, test sessions and analysis results.

Drawn as SVG in the style of the class diagrams of RAD 1.0 (Figure 5 is unchanged) and rendered to PNG by
render_svg.js. Changes from 1.0: TestObjective with its result and evidence flight (replaces the attribute
"objectives"), TestSession.recorder, the parameter-set version a flight is evaluated with, and the "synthetic" flag
of demo and test data.

    python fig04_object_model.py <out.svg>
"""
import sys
from xml.sax.saxutils import escape

INK = "#2E2E2E"
BORDER = "#2B4C7E"
HEADER = "#DCE7F5"
BODY = "#F7F9FC"
FONT = "Arial, 'Liberation Sans', sans-serif"
LINE_HEIGHT = 19
HEADER_HEIGHT = 32

parts = []
boxes = {}


def text(x, y, value, size=13.5, weight="normal", style="normal", anchor="start", color=INK):
    parts.append(f'<text x="{x}" y="{y}" font-family="{FONT}" font-size="{size}" font-weight="{weight}" '
                 f'font-style="{style}" text-anchor="{anchor}" fill="{color}">{escape(value)}</text>')


def box(key, name, x, y, width, attributes, methods=(), stereotype=None, note=None):
    header = HEADER_HEIGHT + (14 if stereotype else 0)
    attr_height = 10 + LINE_HEIGHT * len(attributes) + (LINE_HEIGHT if note else 0)
    method_height = (10 + LINE_HEIGHT * len(methods)) if methods else 0
    height = header + attr_height + method_height
    parts.append(f'<rect x="{x}" y="{y}" width="{width}" height="{height}" rx="3" fill="{BODY}" stroke="{BORDER}" '
                 f'stroke-width="1.6"/>')
    parts.append(f'<path d="M{x + 1} {y + header} V{y + 3} Q{x + 1} {y + 1} {x + 3} {y + 1} H{x + width - 3} '
                 f'Q{x + width - 1} {y + 1} {x + width - 1} {y + 3} V{y + header} Z" fill="{HEADER}"/>')
    parts.append(f'<line x1="{x}" y1="{y + header}" x2="{x + width}" y2="{y + header}" stroke="{BORDER}" '
                 f'stroke-width="1.6"/>')
    if stereotype:
        text(x + width / 2, y + 15, f"«{stereotype}»", size=11, anchor="middle", color="#4A5368")
        text(x + width / 2, y + 36, name, size=15.5, weight="bold", anchor="middle")
    else:
        text(x + width / 2, y + 22, name, size=15.5, weight="bold", anchor="middle")
    line_y = y + header + 5 + LINE_HEIGHT - 4
    for attribute in attributes:
        text(x + 10, line_y, attribute)
        line_y += LINE_HEIGHT
    if note:
        text(x + 10, line_y, note, size=12, style="italic", color="#4A5368")
        line_y += LINE_HEIGHT
    if methods:
        separator = y + header + attr_height
        parts.append(f'<line x1="{x}" y1="{separator}" x2="{x + width}" y2="{separator}" stroke="{BORDER}" '
                     f'stroke-width="1.6"/>')
        line_y = separator + 5 + LINE_HEIGHT - 4
        for method in methods:
            text(x + 10, line_y, method)
            line_y += LINE_HEIGHT
    boxes[key] = (x, y, width, height)
    return x, y, width, height


def path(points, diamond_at_start=False):
    d = "M" + " L".join(f"{px} {py}" for px, py in points)
    parts.append(f'<path d="{d}" fill="none" stroke="{INK}" stroke-width="1.4"/>')
    if diamond_at_start:
        (x0, y0), (x1, y1) = points[0], points[1]
        dx, dy = (x1 > x0) - (x1 < x0), (y1 > y0) - (y1 < y0)
        length, half = 26, 8
        tip = (x0, y0)
        far = (x0 + dx * length, y0 + dy * length)
        mid = (x0 + dx * length / 2, y0 + dy * length / 2)
        side1 = (mid[0] - dy * half, mid[1] + dx * half)
        side2 = (mid[0] + dy * half, mid[1] - dx * half)
        parts.append(f'<path d="M{tip[0]} {tip[1]} L{side1[0]} {side1[1]} L{far[0]} {far[1]} L{side2[0]} {side2[1]} Z" '
                     f'fill="{INK}"/>')


ARROWS = {"◂": "◀", "▸": "▶", "▾": "▼"}


def label(x, y, value, anchor="middle"):
    """Italic association name; the reading direction (◂ ▸ ▾) is drawn as a small solid triangle."""
    pieces = []
    for word in value.split(" "):
        if word in ARROWS:
            pieces.append(f'<tspan font-family="Segoe UI Symbol, Arial" font-style="normal" font-size="9" '
                          f'dy="-1">{ARROWS[word]}</tspan><tspan dy="1"> </tspan>' if word == value.split(" ")[0]
                          else f'<tspan font-family="Segoe UI Symbol, Arial" font-style="normal" font-size="9" '
                               f'dy="-1"> {ARROWS[word]}</tspan>')
        else:
            pieces.append(escape(word) + (" " if word != value.split(" ")[-1] else ""))
    parts.append(f'<text x="{x}" y="{y}" font-family="{FONT}" font-size="13" font-style="italic" '
                 f'text-anchor="{anchor}" fill="{INK}">{"".join(pieces)}</text>')


def mult(x, y, value, anchor="middle"):
    text(x, y, value, size=13, anchor=anchor)


# --- classes -------------------------------------------------------------------------------------------------------
box("user", "User", 20, 20, 215, ["name", "email", "role : Role", "isActive"])
box("pilot", "Pilot", 20, 190, 235, ["name", "type : PilotType", "shgmRegistered", "registrationDate", "dataConsent"],
    ["erase()"])
box("battery", "Battery", 20, 400, 235, ["label", "cellCount", "nominalCapacity", "cycleCount"])
box("drone", "Drone", 20, 548, 235, ["name", "frame", "takeoffWeight", "firmwareVersion"])
box("role", "Role", 20, 760, 235, ["Administrator", "Analyst"], stereotype="enumeration")
box("pilottype", "PilotType", 20, 880, 235, ["Owner", "Guest"], stereotype="enumeration")

box("log", "FlightLog", 450, 20, 280,
    ["fileName", "uploadedAt", "checksum", "status : LogStatus", "firmwareVersion", "framesLostPercent", "synthetic"],
    ["analyse()", "reanalyse()"])
box("logstatus", "LogStatus", 775, 20, 225,
    ["Uploaded", "Decoding", "Analysing", "Analyzed", "AnalyzedWithWarnings", "Failed"], stereotype="enumeration")
box("set", "SafetyParameterSet", 1100, 20, 250, ["name", "type : PilotType", "version"], note="details in Figure 5")
box("eventtype", "EventType", 1400, 20, 220,
    ["Arm", "ModeChange", "RthStart", "FenceBreach", "FenceRelease", "Failsafe", "Override", "Landing", "Disarm"],
    stereotype="enumeration")

box("flight", "Flight", 600, 330, 270,
    ["indexInLog", "startTime", "duration", "maxDistance", "maxAltitude", "consumedMah", "overallResult", "notes",
     "tags", "synthetic"], ["summarise()"])
box("session", "TestSession", 1100, 300, 250,
    ["date", "field", "windSpeed", "temperature", "observer", "recorder", "status", "notes", "synthetic"],
    ["summarise()"])
box("objective", "TestObjective", 1100, 640, 250, ["criterion [0..1]", "task", "result : ObjectiveResult"])
box("objresult", "ObjectiveResult", 1400, 640, 220, ["Open", "Passed", "Failed"], stereotype="enumeration")

box("home", "HomePoint", 320, 870, 180, ["latitude", "longitude", "altitude"])
box("sample", "TelemetrySample", 530, 870, 230,
    ["time", "latitude", "longitude", "altitude", "groundSpeed", "attitude", "voltage", "current", "consumedMah",
     "flightMode", "linkQuality"])
box("event", "FlightEvent", 800, 870, 230, ["time", "type : EventType", "reason", "latitude", "longitude"])
box("metric", "PerformanceMetric", 1070, 870, 240, ["name", "value", "unit", "threshold", "passed"], ["evaluate()"])

# --- associations --------------------------------------------------------------------------------------------------
fx, fy, fw, fh = boxes["flight"]
flight_right, flight_bottom = fx + fw, fy + fh

# User uploads FlightLog
path([(235, 62), (450, 62)])
label(342, 54, "uploads ▸")
mult(245, 80, "1", "start")
mult(440, 80, "*", "end")

# FlightLog contains Flights
lx, ly, lw, lh = boxes["log"]
path([(640, ly + lh), (640, fy)], diamond_at_start=True)
mult(630, ly + lh + 42, "1", "end")
label(700, (ly + lh + fy) / 2 + 22, "contains ▾")
mult(630, fy - 8, "1..*", "end")

# Pilot, Battery, Drone
for key, y, name, near in [("pilot", 355, "◂ flown by", "0..1"), ("battery", 460, "◂ powered by", "0..1"),
                           ("drone", 590, "◂ performed with", "1")]:
    bx, by, bw, bh = boxes[key]
    path([(bx + bw, y), (fx, y)])
    label((bx + bw + fx) / 2, y - 8, name)
    mult(bx + bw + 10, y + 18, near, "start")
    mult(fx - 10, y + 18, "*", "end")

# Flight evaluated with SafetyParameterSet (version loaded on the drone at the time of the flight)
sx, sy, sw, sh = boxes["set"]
path([(flight_right, 372), (1050, 372), (1050, 70), (sx, 70)])
label(960, 364, "evaluated with ▸")
mult(flight_right + 10, 390, "*", "start")
mult(sx - 8, 62, "0..1", "end")

# TestSession includes Flights
tx, ty, tw, th = boxes["session"]
path([(flight_right, 430), (tx, 430)])
label(985, 422, "◂ includes")
mult(flight_right + 10, 448, "*", "start")
mult(tx - 10, 448, "0..1", "end")

# TestSession has TestObjectives
ox, oy, ow, oh = boxes["objective"]
path([(1225, ty + th), (1225, oy)], diamond_at_start=True)
mult(1215, ty + th + 42, "1", "end")
label(1262, oy - 14, "has ▾", "start")
mult(1215, oy - 8, "*", "end")

# TestObjective evidence Flight
path([(ox, 710), (960, 710), (960, 560), (flight_right, 560)])
label(1030, 702, "◂ evidence")
mult(flight_right + 10, 552, "0..1", "start")
mult(ox - 10, 728, "*", "end")

# Flight owns HomePoint, samples, events and metrics
hx, hy, hw, hh = boxes["home"]
path([(625, flight_bottom), (625, 800), (410, 800), (410, hy)], diamond_at_start=True)
mult(637, flight_bottom + 42, "1", "start")
mult(420, hy - 8, "1", "start")
path([(680, flight_bottom), (680, 870)], diamond_at_start=True)
mult(692, flight_bottom + 42, "1", "start")
mult(692, 862, "*", "start")
path([(770, flight_bottom), (770, 830), (915, 830), (915, 870)], diamond_at_start=True)
mult(782, flight_bottom + 42, "1", "start")
mult(927, 862, "*", "start")
path([(850, flight_bottom), (850, 790), (1190, 790), (1190, 870)], diamond_at_start=True)
mult(862, flight_bottom + 42, "1", "start")
mult(1202, 862, "*", "start")

width, height = 1640, 1140
svg = (f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}">'
       f'<rect width="100%" height="100%" fill="#FFFFFF"/>' + "".join(parts) + "</svg>")
open(sys.argv[1], "w", encoding="utf-8").write(svg)
print(f"{sys.argv[1]}: {len(boxes)} classes")
