"""Paste a generated ATMACA script into the INAV CLI of INAV SITL (TCP 5760) and read back what was stored.

Checks a script template before it is trusted (CLAUDE.md, NFR-R7): every line must be accepted, the stored
logic conditions must equal the script and every setting must read back with the scripted value.

    1. Get inav_SITL.exe + cygwin1.dll of the matching version from the INAV Configurator package
       (resources/sitl/windows/, GPL-3.0 - do not commit them) and start it:  inav_SITL.exe --path=eeprom.bin
    2. python sitl_paste.py <script.txt> [--no-save]

Without a simulator SITL has no sensors, so only the CLI is verified here; sitl_hitl_check.py flies the logic.
"""
import socket
import sys
import time

HOST, PORT = "127.0.0.1", 5760


def read_until_prompt(sock, timeout=3.0):
    sock.settimeout(0.2)
    data = b""
    end = time.time() + timeout
    while time.time() < end:
        try:
            chunk = sock.recv(65536)
            if not chunk:
                break
            data += chunk
            if data.rstrip().endswith(b"#"):
                # prompt "# " after the response
                time.sleep(0.05)
                try:
                    data += sock.recv(65536)
                except socket.timeout:
                    pass
                break
        except socket.timeout:
            continue
    return data.decode("ascii", "replace")


def command(sock, line, timeout=3.0):
    sock.sendall(line.encode("ascii") + b"\r\n")
    return read_until_prompt(sock, timeout)


def main():
    path = sys.argv[1]
    save = "--no-save" not in sys.argv
    lines = open(path, encoding="ascii").read().split("\n")

    sock = socket.create_connection((HOST, PORT), timeout=5)
    sock.sendall(b"#")
    banner = read_until_prompt(sock, 5)
    print("CLI banner:", banner.strip().splitlines()[-2:] if banner.strip() else "(none)")
    print("version:", command(sock, "version").strip().splitlines()[1:3])

    errors = []
    for line in lines:
        if not line or line == "save":
            continue
        response = command(sock, line)
        lowered = response.lower()
        if "error" in lowered or "invalid" in lowered or "unknown" in lowered:
            errors.append((line, response.strip()))
    print(f"pasted {sum(1 for l in lines if l and l != 'save')} lines, {len(errors)} errors")
    for line, response in errors:
        print("  LINE:", line)
        print("  RESP:", response.replace("\r", "")[:300])

    settings = [l.split(" = ")[0][4:] for l in lines if l.startswith("set ")]
    slots = [int(l.split(" ")[1]) for l in lines if l.startswith("logic ")]
    print("--- logic (as stored) ---")
    stored = command(sock, "logic", 5).replace("\r", "").splitlines()
    wanted = {l for l in lines if l.startswith("logic ")}
    stored_used = [s for s in stored if s.startswith("logic ") and int(s.split(" ")[1]) in slots]
    print("\n".join(stored_used))
    print("logic lines identical to the script:", set(stored_used) == wanted, f"({len(stored_used)}/{len(wanted)})")
    print("--- settings (as stored) ---")
    mismatches = 0
    for line in lines:
        if not line.startswith("set "):
            continue
        name, value = line[4:].split(" = ")
        got = command(sock, "get " + name).replace("\r", "")
        stored_value = next((g.split(" = ")[1].strip() for g in got.splitlines() if g.startswith(name + " = ")), None)
        flag = "" if stored_value == value else "   <-- MISMATCH"
        mismatches += 0 if stored_value == value else 1
        print(f"{name} = {stored_value}{flag}")
    print("setting mismatches:", mismatches)

    if save:
        sock.sendall(b"save\r\n")
        time.sleep(1.0)
        print("save sent (SITL reboots)")
    sock.close()


if __name__ == "__main__":
    main()
