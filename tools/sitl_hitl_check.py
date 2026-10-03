"""Fly an ATMACA script in INAV SITL with a scripted fake simulator over the HITL interface (MSP_SIMULATOR v3).

The "simulator" has no physics: it reports a drone at the position and altitude the scenario sets, so the real INAV
code (logic conditions, failsafe state machine, navigation mode selection, arming checks) can be observed over MSP.
The scenarios use the values of Guest - Park v2 (R 50 m, H 30 m, m 15 m), e.g. its golden file
test/Atmaca.GroundStation.Domain.Tests/ParameterSets/Scripts/Golden/inav-9.1/guest-park-v2-slot0.txt.

    python sitl_hitl_check.py <script.txt> --sitl <dir with inav_SITL.exe and cygwin1.dll>
    (or set INAV_SITL_DIR; the binaries come from the INAV Configurator package, GPL-3.0 - never commit them)

  0  arming with SB on EASY (INAV refuses while NAV POSHOLD is selected; the script holds SB in NORMAL while disarmed)
  A  altitude breach -> RC link lost -> link back with the ROLL stick moved (does the failsafe end?) -> YAW moved
  B  horizontal + altitude breach together: RTH first, descent in place after the release, then free

Windows only (Cygwin build of SITL); kills running inav_SITL.exe processes. See docs/inav-notes.md.
"""
import math
import os
import shutil
import tempfile
import socket
import struct
import subprocess
import sys
import time

import sitl_timer

HOST, PORT = "127.0.0.1", 5760

MSP_RC, MSP_COMP_GPS, MSP_ALTITUDE, MSP_NAV_STATUS, MSP_BOXIDS = 105, 107, 109, 121, 119
MSP2_INAV_STATUS, MSP_SIMULATOR, MSP2_INAV_LOGIC_CONDITIONS_STATUS = 0x2000, 0x201F, 0x2026

HITL_ENABLE, HITL_HAS_NEW_GPS_DATA, HITL_EXT_BATTERY_VOLTAGE = 1 << 0, 1 << 4, 1 << 5
HITL_SIM_RC_INPUT, HITL_FAILSAFE_TRIGGERED = 1 << 11, 1 << 13

HOME_LAT, HOME_LON = 41.17, 29.60
NAV_MODES = {0: "NONE", 1: "HOLD", 2: "RTH", 3: "NAV", 15: "EMERG"}
BOX_NAMES = {0: "ARM", 1: "ANGLE", 3: "ALTHOLD", 10: "RTH", 11: "POSHOLD", 27: "FAILSAFE"}

ARMING_FLAG_NAMES = {
    6: "GEOZONE", 7: "FAILSAFE_SYSTEM", 8: "NOT_LEVEL", 9: "SENSORS_CALIBRATING", 10: "SYSTEM_OVERLOADED",
    11: "NAVIGATION_UNSAFE", 12: "COMPASS_NOT_CALIBRATED", 13: "ACC_NOT_CALIBRATED", 14: "ARM_SWITCH",
    15: "HARDWARE_FAILURE", 16: "BOXFAILSAFE", 18: "RC_LINK", 19: "THROTTLE", 20: "CLI", 23: "ROLLPITCH_NOT_CENTERED",
    26: "INVALID_SETTING", 27: "PWM_OUTPUT_ERROR", 28: "NO_PREARM", 30: "LANDING_DETECTED"}


def crc8(data):
    crc = 0
    for b in data:
        crc ^= b
        for _ in range(8):
            crc = ((crc << 1) ^ 0xD5) & 0xFF if crc & 0x80 else (crc << 1) & 0xFF
    return crc


def frame(cmd, payload=b""):
    body = struct.pack("<BHH", 0, cmd, len(payload)) + payload
    return b"$X<" + body + bytes([crc8(body)])


class Sitl:
    def __init__(self, workdir):
        self.workdir = workdir
        self.proc = None

    def start(self):
        self.proc = subprocess.Popen([os.path.join(self.workdir, "inav_SITL.exe"), "--path=eeprom.bin"],
                                     cwd=self.workdir, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        for _ in range(100):
            try:
                socket.create_connection((HOST, PORT), timeout=0.3).close()
                return
            except OSError:
                time.sleep(0.1)
        raise RuntimeError("SITL did not open port 5760")

    def stop(self):
        if self.proc and self.proc.poll() is None:
            self.proc.kill()
            self.proc.wait()
        subprocess.run(["taskkill", "/F", "/IM", "inav_SITL.exe"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


def cli_session(lines):
    sock = socket.create_connection((HOST, PORT), timeout=5)
    sock.sendall(b"#")
    time.sleep(0.5)
    sock.recv(65536)
    errors = []
    for line in lines:
        sock.sendall(line.encode("ascii") + b"\r\n")
        time.sleep(0.03)
        out = b""
        end = time.time() + 2
        sock.settimeout(0.1)
        while time.time() < end:
            try:
                chunk = sock.recv(65536)
                out += chunk
                if out.rstrip().endswith(b"#"):
                    break
            except socket.timeout:
                pass
        text = out.decode("ascii", "replace").lower()
        if "error" in text or "invalid" in text or "unknown" in text:
            errors.append((line, text.strip()[:200]))
    sock.sendall(b"save\r\n")
    time.sleep(1.0)
    sock.close()
    return errors


class Msp:
    def __init__(self):
        self.sock = socket.create_connection((HOST, PORT), timeout=5)
        self.sock.setblocking(False)
        self.buf = b""
        self.latest = {}

    def send(self, cmd, payload=b""):
        self.sock.sendall(frame(cmd, payload))

    def pump(self):
        try:
            while True:
                chunk = self.sock.recv(65536)
                if not chunk:
                    break
                self.buf += chunk
        except (BlockingIOError, socket.timeout):
            pass
        while True:
            i = self.buf.find(b"$X")
            if i < 0 or len(self.buf) < i + 8:
                return
            self.buf = self.buf[i:]
            _, cmd, size = struct.unpack("<BHH", self.buf[3:8])
            if len(self.buf) < 8 + size + 1:
                return
            payload = self.buf[8:8 + size]
            if self.buf[2:3] == b">":
                self.latest[cmd] = payload
            self.buf = self.buf[8 + size + 1:]


def baro_pa(alt_m):
    return 101325.0 * (1 - 2.25577e-5 * alt_m) ** 5.25588


def sim_payload(state):
    flags = HITL_ENABLE | HITL_HAS_NEW_GPS_DATA | HITL_SIM_RC_INPUT | HITL_EXT_BATTERY_VOLTAGE
    if state["failsafe"]:
        flags |= HITL_FAILSAFE_TRIGGERED
    lat = HOME_LAT + state["north_m"] / 111320.0
    p = struct.pack("<BH", 3, flags)
    p += struct.pack("<BBiiihhhhh", 2, 14, int(round(lat * 1e7)), int(round(HOME_LON * 1e7)),
                     int(round((100 + state["alt_m"]) * 100)), 0, 0, 0, 0, 0)
    p += struct.pack("<hhh", 0, 0, 0)            # attitude (decidegrees): level, heading north
    p += struct.pack("<hhh", 0, 0, 1000)         # acc [mG]
    p += struct.pack("<hhh", 0, 0, 0)            # gyro
    p += struct.pack("<I", int(round(baro_pa(100 + state["alt_m"]))))
    p += struct.pack("<hhh", 16000, 0, 0)        # mag
    p += struct.pack("<B", 252)                  # vbat 25.2 V (6S full)
    p += struct.pack("<HH", 0xFFFF, 0)           # rangefinder (none), current
    p += struct.pack("<8H", *state["rc"]) + struct.pack("<H", 1000)
    return p


class Flight:
    def __init__(self, msp, log):
        self.msp = msp
        self.log = log
        self.state = {"north_m": 0.0, "alt_m": 0.0, "failsafe": False,
                      # CH1 roll, CH2 pitch, CH3 throttle, CH4 yaw, CH5 arm (SA), CH6 SB, CH7 SC, CH8 SD
                      "rc": [1500, 1500, 1000, 1500, 1000, 1000, 1000, 1000]}
        self.boxes = []
        self.throttle_out = []

    def run(self, seconds, hitl=True):
        end = time.time() + seconds
        tick = 0
        while time.time() < end:
            if hitl:
                self.msp.send(MSP_SIMULATOR, sim_payload(self.state))
            if tick % 5 == 0:
                for cmd in (MSP2_INAV_STATUS, MSP_RC, MSP_COMP_GPS, MSP_ALTITUDE, MSP_NAV_STATUS,
                            MSP2_INAV_LOGIC_CONDITIONS_STATUS, 106, 104):
                    self.msp.send(cmd)
            if not self.boxes and tick % 50 == 0:
                self.msp.send(MSP_BOXIDS)
            time.sleep(0.02)
            self.msp.pump()
            motors = self.msp.latest.pop(104, None)
            if motors and len(motors) >= 8:
                self.throttle_out.append(sum(struct.unpack("<4H", motors[:8])) / 4)
            if MSP_BOXIDS in self.msp.latest and not self.boxes:
                self.boxes = list(self.msp.latest[MSP_BOXIDS])
            tick += 1

    def status(self):
        s = self.msp.latest.get(MSP2_INAV_STATUS)
        if not s:
            return None
        arming = struct.unpack("<I", s[9:13])[0]
        bits = int.from_bytes(s[13:-1], "little")
        active = [BOX_NAMES[pid] for i, pid in enumerate(self.boxes) if bits >> i & 1 and pid in BOX_NAMES]
        return arming, active

    def rc(self):
        p = self.msp.latest.get(MSP_RC, b"")
        return list(struct.unpack("<%dH" % (len(p) // 2), p))[:9]

    def lc(self, slot):
        p = self.msp.latest.get(MSP2_INAV_LOGIC_CONDITIONS_STATUS)
        return struct.unpack("<64i", p)[slot] if p and len(p) == 256 else None

    def snapshot(self, title):
        st = self.status()
        arming, active = st if st else (0, [])
        blocked = [n for b, n in ARMING_FLAG_NAMES.items() if arming >> b & 1]
        dist = struct.unpack("<H", self.msp.latest[MSP_COMP_GPS][:2])[0] if MSP_COMP_GPS in self.msp.latest else None
        alt = struct.unpack("<i", self.msp.latest[MSP_ALTITUDE][:4])[0] / 100 if MSP_ALTITUDE in self.msp.latest else None
        nav = NAV_MODES.get(self.msp.latest[MSP_NAV_STATUS][0], "?") if MSP_NAV_STATUS in self.msp.latest else None
        rc = self.rc()
        self.log(f"{title}\n    armed={bool(arming >> 2 & 1)} modes={active} nav={nav} home={dist} m alt={alt} m"
                 f"\n    RC as INAV reads it (overrides applied): roll={rc[0] if rc else None} pitch={rc[1] if rc else None}"
                 f" yaw={rc[2] if rc else None} thr={rc[3] if rc else None} SB={rc[5] if rc else None} SD={rc[7] if rc else None}"
                 + (f"\n    arming blocked by: {blocked}" if blocked and not arming >> 2 & 1 else ""))
        return {"armed": bool(arming >> 2 & 1), "modes": active, "nav": nav, "rc": rc}


def main():
    args = sys.argv[1:]
    if not args or args[0].startswith("-"):
        sys.exit(__doc__)
    script_path = args[0]
    binaries = args[args.index("--sitl") + 1] if "--sitl" in args else os.environ.get("INAV_SITL_DIR")
    if not binaries or not os.path.isfile(os.path.join(binaries, "inav_SITL.exe")):
        sys.exit("inav_SITL.exe not found: pass --sitl <dir> or set INAV_SITL_DIR")
    label = os.path.splitext(os.path.basename(script_path))[0]
    work = tempfile.mkdtemp(prefix="atmaca-sitl-")
    for f in ("inav_SITL.exe", "cygwin1.dll"):
        shutil.copy(os.path.join(binaries, f), work)
    out = open(os.path.join(work, "hitl.log"), "w", encoding="utf-8")

    def log(text):
        print(text)
        out.write(text + "\n")
        out.flush()

    script = [l for l in open(script_path, encoding="ascii").read().split("\n") if l and not l.startswith("#") and l != "save"]
    base = [
        "feature GPS",
        "set receiver_type = SIM (SITL)",
        "set gps_provider = FAKE", "set acc_hardware = FAKE", "set baro_hardware = FAKE", "set mag_hardware = FAKE",
        "set platform_type = MULTIROTOR",
        "mmix reset", "mmix 0 1.0 -1.0 1.0 -1.0", "mmix 1 1.0 -1.0 -1.0 1.0", "mmix 2 1.0 1.0 1.0 1.0", "mmix 3 1.0 1.0 -1.0 -1.0",
        # SA arm (CH5), SB low = EASY (angle + altitude + position hold, CH6), SD high = NAV RTH (CH8)
        "aux 0 0 0 1700 2100", "aux 1 1 1 900 1300", "aux 2 3 1 900 1300", "aux 3 11 1 900 1300", "aux 4 10 3 1700 2100",
    ]
    sitl = Sitl(work)
    sitl.stop()
    try:
        sitl.start()
        errors = cli_session(base + script)
        log(f"=== {label}: {os.path.basename(script_path)} pasted, CLI errors: {errors or 'none'}")
        time.sleep(1.5)
        if sitl.proc.poll() is not None:
            sitl.start()
        else:
            # SITL restarts itself on save; make sure it is listening again
            for _ in range(50):
                try:
                    socket.create_connection((HOST, PORT), timeout=0.3).close()
                    break
                except OSError:
                    time.sleep(0.1)

        for pid in sitl_timer.sitl_pids():
            log(f"    SITL pid {pid}: winmm loaded, timeBeginPeriod(1) -> {sitl_timer.set_1ms(pid)}")
        f = Flight(Msp(), log)
        # Let gyro, acc and baro calibrate first: in HITL mode INAV skips the sensor updates (gyro.c gyroUpdate).
        for i in range(12):
            f.run(1, hitl=False)
            st = f.msp.latest.get(MSP2_INAV_STATUS)
            if st:
                cyc, _, sens, load = struct.unpack("<HHHH", st[:8])
                arming = struct.unpack("<I", st[9:13])[0]
                log(f"    t={i}s before HITL: cycle={cyc}us load={load}% blocked={[n for b, n in ARMING_FLAG_NAMES.items() if arming >> b & 1]}")
        for _ in range(30):
            f.run(1)
            st = f.status()
            gps = f.msp.latest.get(106)
            if st and not (st[0] & ~((1 << 14) | (1 << 3) | (1 << 4) | (1 << 5))):
                break
        if gps:
            log(f"    GPS fix={gps[0]} sats={gps[1]}")
        f.snapshot("[0] on the ground, before arming")
        f.state["rc"][4] = 2000
        f.run(2)
        s = f.snapshot("[1] SA up with SB in EASY (angle + NAV ALTHOLD + NAV POSHOLD)")
        if not s["armed"]:
            f.state["rc"][4] = 1000
            f.state["rc"][5] = 1500
            f.run(2)
            f.state["rc"][4] = 2000
            f.run(2)
            s = f.snapshot("[1b] SB in NORMAL (angle only), SA up again")
            f.state["rc"][5] = 1000
            f.run(1)
            s = f.snapshot("[1c] armed, SB back to EASY")
        if not s["armed"]:
            log("NOT ARMED - stopping")
            return
        f.state["rc"][2] = 1500
        f.state["alt_m"] = 10
        f.run(4)
        f.state["north_m"] = 40
        f.run(4)
        f.snapshot("[2] Easy, 40 m north, 10 m high, sticks centred")

        log("--- scenario A: altitude breach, then RC link lost (A9)")
        f.state["alt_m"] = 33
        f.run(5)
        f.snapshot("[A1] 33 m > H 30 m: fence descent (roll/pitch centred, SB EASY, throttle low)")
        f.state["failsafe"] = True
        f.run(4)
        f.snapshot("[A2] RC link lost for 4 s: failsafe")
        f.state["failsafe"] = False
        f.state["rc"][0] = 1700
        f.run(3)
        a3 = f.snapshot("[A3] link back, pilot holds ROLL at 1700 us for 3 s")
        log(f"    -> failsafe ended by the roll stick: {'FAILSAFE' not in a3['modes']}")
        f.state["rc"][0] = 1500
        f.state["rc"][3] = 1700
        f.run(3)
        a4 = f.snapshot("[A4] pilot holds YAW at 1700 us for 3 s")
        log(f"    -> failsafe ended: {'FAILSAFE' not in a4['modes']}")
        f.state["rc"][3] = 1500
        f.run(2)
        f.snapshot("[A5] sticks centred again (fence descent latch still set: 33 m > H - m)")
        f.state["alt_m"] = 14
        f.run(3)
        f.snapshot("[A6] 14 m < H - m 15 m: released")

        log("--- scenario B: horizontal and altitude breach together (A1)")
        f.state["north_m"] = 55
        f.state["alt_m"] = 33
        f.run(3)
        f.snapshot("[B1] 55 m > R 50 m and 33 m > H 30 m for 3 s")
        f.state["north_m"] = 40
        f.run(2)
        f.snapshot("[B2] 40 m: between R - m 35 m and R")
        f.state["north_m"] = 33
        f.run(2)
        f.snapshot("[B3] 33 m < R - m: horizontal latch released, still 33 m high")
        f.state["alt_m"] = 14
        f.run(5)
        f.snapshot("[B4] 14 m < H - m: released, the guest flies in Easy mode")

    finally:
        sitl.stop()
        out.close()
        print(f"log: {os.path.join(work, 'hitl.log')}")


if __name__ == "__main__":
    main()
