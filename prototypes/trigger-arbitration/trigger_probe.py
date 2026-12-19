"""PROTOTYPE - throwaway, ticket #1. Nothing here ships.

Question: while Steam Input holds the DualSense, do our trigger-only HID output
reports still reach the controller and change the resistance?

Linux: finds the DualSense's /dev/hidrawN through sysfs (USB only), opens it
the way the real Device layer would (ADR 0006), and writes report 0x02 with
only the two trigger valid-flags set, so rumble, lightbar and LEDs are untouched.

hidraw has no exclusive open, so Steam cannot lock us out. What can happen is
that Steam (or GTA) keeps writing its own trigger fields and overwrites ours:
that is what the feel test and the captures answer.

Run:  python3 prototypes/trigger-arbitration/trigger_probe.py [/dev/hidrawN]
Keys: 1 = rigid (full), 2 = rigid from halfway, 0 = off,
      h = toggle hold (re-send current effect every 100 ms), q = quit
"""

import errno
import glob
import os
import select
import sys
import termios
import time
import tty

SONY_VID = 0x054C
DUALSENSE_PIDS = {0x0CE6: "DualSense", 0x0DF2: "DualSense Edge"}
BUS_USB, BUS_BLUETOOTH = 0x0003, 0x0005
USB_OUTPUT_REPORT_LEN = 48


# --- finding the device -----------------------------------------------------

def hidraw_devices():
    """Yields (dev_path, bus, vid, pid, name) for every hidraw node."""
    for sys_path in sorted(glob.glob("/sys/class/hidraw/hidraw*")):
        info = {}
        try:
            with open(os.path.join(sys_path, "device", "uevent")) as f:
                for line in f:
                    k, _, v = line.strip().partition("=")
                    info[k] = v
        except OSError:
            continue
        hid_id = info.get("HID_ID", "")  # e.g. 0003:0000054C:00000CE6
        try:
            bus, vid, pid = (int(x, 16) for x in hid_id.split(":"))
        except ValueError:
            continue
        yield "/dev/" + os.path.basename(sys_path), bus, vid, pid, info.get("HID_NAME", "?")


def open_dev(path):
    for flags, label in ((os.O_RDWR, "read+write"), (os.O_WRONLY, "write-only")):
        try:
            return os.open(path, flags | os.O_NONBLOCK), label
        except OSError as e:
            print(f"  open {label}: FAILED {errno.errorcode.get(e.errno, e.errno)} ({e.strerror})")
            if e.errno == errno.EACCES:
                print("  -> no permission. Steam's 60-steam-input.rules should grant it; "
                      "replug the controller, or check `ls -l` on the node.")
    return None, None


def find_dualsense(explicit=None):
    """Returns (fd, path, access). Prints every candidate."""
    found = False
    for path, bus, vid, pid, name in hidraw_devices():
        if explicit and path != explicit:
            continue
        if vid != SONY_VID or pid not in DUALSENSE_PIDS:
            continue
        found = True
        print(f"candidate: {path}  {name}  bus=0x{bus:04x} pid=0x{pid:04x} ({DUALSENSE_PIDS[pid]})")
        if bus == BUS_BLUETOOTH:
            print("  -> Bluetooth. This probe is USB only (Bluetooth uses report 0x31 with a CRC).")
            continue
        if bus != BUS_USB:
            print("  -> not USB, skipping")
            continue
        fd, label = open_dev(path)
        if fd is not None:
            print(f"  open {label}: OK")
            return fd, path, label
    if not found:
        print("No DualSense hidraw node found. Is it plugged in over USB? (`lsusb | grep 054c`)")
    return None


# --- the report under test --------------------------------------------------

EFFECTS = {
    "0": ("off", bytes([0x00] * 11)),
    "1": ("rigid full", bytes([0x01, 0x00, 0xFF] + [0] * 8)),          # mode 0x01: start=0, force=255
    "2": ("rigid from halfway", bytes([0x01, 0x80, 0xFF] + [0] * 8)),  # start=128
}


def trigger_only_report(effect):
    r = bytearray(USB_OUTPUT_REPORT_LEN)
    r[0] = 0x02          # USB output report id
    r[1] = 0x04 | 0x08   # valid_flag0: right trigger + left trigger. Nothing else.
    r[2] = 0x00          # valid_flag1: lightbar/LEDs untouched
    r[11:22] = effect    # right trigger effect (R2)
    r[22:33] = effect    # left trigger effect (L2)
    return bytes(r)


def send(fd, report):
    try:
        n = os.write(fd, report)
        return True, n, ""
    except OSError as e:
        return False, 0, f"{errno.errorcode.get(e.errno, e.errno)} ({e.strerror})"


def drain(fd):
    """Read and discard input reports so the kernel buffer doesn't fill."""
    try:
        while os.read(fd, 128):
            pass
    except (BlockingIOError, OSError):
        pass


def main(argv):
    found = find_dualsense(argv[0] if argv else None)
    if not found:
        return 1
    fd, path, access = found
    print(f"\nUsing {path} ({access})")
    print(__doc__.split("Keys:")[1].strip(), "\n")

    stdin = sys.stdin.fileno()
    if not os.isatty(stdin):
        print("stdin is not a terminal: run this in an interactive terminal.")
        os.close(fd)
        return 1
    old_tty = termios.tcgetattr(stdin)
    current, hold, sends, fails, last_send, last_print = "0", False, 0, 0, 0.0, 0.0
    status = "nothing sent yet"
    try:
        tty.setcbreak(stdin)
        while True:
            ready, _, _ = select.select([stdin], [], [], 0.005)
            key = sys.stdin.read(1) if ready else None
            if key == "q":
                break
            if key == "h":
                hold = not hold
            if key in EFFECTS:
                current = key
            now = time.monotonic()
            if key in EFFECTS or (hold and now - last_send >= 0.1):
                ok, n, err = send(fd, trigger_only_report(EFFECTS[current][1]))
                sends, fails, last_send = sends + 1, fails + (not ok), now
                status = f"OK ({n} bytes)" if ok else f"FAIL {err}"
            if access == "read+write":
                drain(fd)
            # Surface state on every key press, and once a second while holding.
            if key or (hold and now - last_print >= 1.0):
                last_print = now
                report = trigger_only_report(EFFECTS[current][1])
                print(f"effect={EFFECTS[current][0]:<18} hold={'on ' if hold else 'off'} sends={sends} "
                      f"fails={fails} last={status}  hdr={report[:3].hex(' ')} R2/L2={report[11:14].hex(' ')}",
                      flush=True)
    finally:
        termios.tcsetattr(stdin, termios.TCSADRAIN, old_tty)
        send(fd, trigger_only_report(EFFECTS["0"][1]))
        os.close(fd)
        print(f"Released triggers. total sends={sends} fails={fails}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
