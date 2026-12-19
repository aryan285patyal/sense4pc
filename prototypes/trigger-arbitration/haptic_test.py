"""PROTOTYPE - throwaway, ticket #1. Nothing here ships.

Question: on Linux, does the DualSense (USB) show up as a 4-channel audio
device, and is audio on channels 3-4 felt in the haptic actuators? Tested both
through PipeWire and through the raw ALSA device (ADR 0006).

Run:  python3 prototypes/trigger-arbitration/haptic_test.py info
      python3 prototypes/trigger-arbitration/haptic_test.py pipewire
      python3 prototypes/trigger-arbitration/haptic_test.py alsa

The test pattern (haptic-test.wav, 48 kHz, 4 ch, S16LE), about 5 s:
  1 s channel 3 only (left actuator) . 0.5 s silence . 1 s channel 4 only (right)
  . 0.5 s silence . 1 s both, swept 40->300 Hz . 1 s both, 10 Hz pulses
Channels 1-2 stay silent, so anything you hear from the controller speaker or
headphones means the channel mapping is wrong.
"""

import json
import math
import os
import re
import struct
import subprocess
import sys
import wave

RATE, CHANNELS = 48000, 4
WAV = os.path.join(os.path.dirname(os.path.abspath(__file__)), "haptic-test.wav")


# --- test signal ------------------------------------------------------------

def make_wav(path=WAV):
    frames = []

    def seg(seconds, fn):
        n = int(RATE * seconds)
        for i in range(n):
            frames.append(fn(i / RATE, i / n))

    amp = 0.8 * 32767
    sine = lambda f, t: amp * math.sin(2 * math.pi * f * t)
    seg(1.0, lambda t, p: (0, 0, sine(150, t), 0))
    seg(0.5, lambda t, p: (0, 0, 0, 0))
    seg(1.0, lambda t, p: (0, 0, 0, sine(150, t)))
    seg(0.5, lambda t, p: (0, 0, 0, 0))
    # Linear chirp 40 -> 300 Hz: phase = 2*pi*(f0*t + (f1-f0)*t^2/2)
    seg(1.0, lambda t, p: (0, 0, *(2 * [amp * math.sin(2 * math.pi * (40 * t + 130 * t * t))])))
    seg(1.0, lambda t, p: (0, 0, *(2 * [sine(170, t) if (t * 10) % 1 < 0.3 else 0])))

    with wave.open(path, "wb") as w:
        w.setnchannels(CHANNELS)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(b"".join(struct.pack("<4h", *(int(x) for x in f)) for f in frames))
    return path


# --- ALSA -------------------------------------------------------------------

def alsa_card():
    """Returns (index, id, name) of the DualSense's ALSA card, or None."""
    try:
        cards = open("/proc/asound/cards").read()
    except OSError:
        return None
    for m in re.finditer(r"^\s*(\d+)\s+\[(\S+)\s*\]:\s*(.*)$", cards, re.M):
        idx, cid, desc = m.groups()
        usbid = f"/proc/asound/card{idx}/usbid"
        try:
            if open(usbid).read().strip().lower() in ("054c:0ce6", "054c:0df2"):
                return int(idx), cid, desc.strip()
        except OSError:
            pass
        if "wireless controller" in desc.lower() or "dualsense" in desc.lower():
            return int(idx), cid, desc.strip()
    return None


def alsa_stream_info(idx):
    try:
        return open(f"/proc/asound/card{idx}/stream0").read()
    except OSError:
        return "(no /proc/asound/cardN/stream0)"


# --- PipeWire ---------------------------------------------------------------

def pw_objects():
    try:
        return json.loads(subprocess.run(["pw-dump"], capture_output=True, text=True, check=True).stdout)
    except (OSError, subprocess.CalledProcessError, json.JSONDecodeError) as e:
        print(f"pw-dump failed: {e}")
        return []


def is_dualsense(props):
    blob = " ".join(str(props.get(k, "")) for k in
                    ("device.vendor.id", "device.product.id", "alsa.card_name", "device.description",
                     "node.description", "device.product.name", "api.alsa.card.name")).lower()
    return "0x0ce6" in blob or "0x0df2" in blob or "wireless controller" in blob or "dualsense" in blob


def pw_dualsense():
    """Returns (devices, sinks) for the DualSense: lists of (id, props, extra)."""
    devices, sinks = [], []
    for o in pw_objects():
        info = o.get("info") or {}
        props = info.get("props") or {}
        if not is_dualsense(props):
            continue
        if o.get("type", "").endswith(":Device"):
            devices.append((o["id"], props, info.get("params", {})))
        elif props.get("media.class") == "Audio/Sink":
            pos = None
            for key in ("EnumFormat", "Format"):
                for fmt in (info.get("params", {}).get(key) or []):
                    pos = fmt.get("position") or pos
            if not pos:  # props carry it as a string: "[ AUX0, AUX1, AUX2, AUX3 ]"
                pos = [x for x in re.split(r"[\s,\[\]]+", str(props.get("audio.position", ""))) if x] or None
            sinks.append((o["id"], props, pos))
    return devices, sinks


def print_pw():
    devices, sinks = pw_dualsense()
    if not devices:
        print("PipeWire: no DualSense device")
    for did, props, params in devices:
        print(f"PipeWire device {did}: {props.get('device.description')}")
        active = [p.get("name") for p in params.get("Profile") or []]
        print(f"  active profile: {active}")
        for p in params.get("EnumProfile") or []:
            print(f"    profile index {p.get('index')}: {p.get('name')}  ({p.get('description')})")
    for sid, props, pos in sinks:
        print(f"PipeWire sink {sid}: {props.get('node.name')}  channels={props.get('audio.channels')} position={pos}")
    return devices, sinks


# --- commands ---------------------------------------------------------------

def cmd_info():
    card = alsa_card()
    if not card:
        print("ALSA: no DualSense card. Is it on USB? (`lsusb | grep 054c`, `cat /proc/asound/cards`)")
    else:
        idx, cid, desc = card
        print(f"ALSA card {idx} [{cid}]: {desc}")
        info = alsa_stream_info(idx)
        print("  " + info.replace("\n", "\n  "))
        chans = sorted(set(int(c) for c in re.findall(r"Channels:\s*(\d+)", info.split("Capture:")[0])))
        print(f"  -> playback channel counts offered: {chans}  (4 = haptics reachable)")
    print()
    print_pw()


def pw_profile(devices, name):
    for p in devices[0][2].get("EnumProfile") or []:
        if p.get("name") == name:
            return p.get("index")
    return None


def cmd_pipewire():
    """Plays through PipeWire. The UCM 'HiFi' profiles expose only a mono speaker
    sink, so the 4 raw channels need 'pro-audio': switch to it for the test,
    then restore whatever profile was active."""
    import time
    path = make_wav()
    devices, sinks = print_pw()
    if not devices:
        return 1
    did = devices[0][0]
    active = (devices[0][2].get("Profile") or [{}])[0]
    restore = active.get("index")
    four = [s for s in sinks if str(s[1].get("audio.channels")) == "4"]
    switched = False
    try:
        if not four:
            pro = pw_profile(devices, "pro-audio")
            if pro is None:
                print("\nNo 4-channel sink and no pro-audio profile: channels 3-4 unreachable via PipeWire.")
                return 1
            print(f"\nNo 4-channel sink under '{active.get('name')}'. Switching device {did} to pro-audio "
                  f"(profile {pro}) for the test; will restore profile {restore}.")
            subprocess.call(["wpctl", "set-profile", str(did), str(pro)])
            switched = True
            time.sleep(1.5)
            _, sinks = pw_dualsense()
            four = [s for s in sinks if str(s[1].get("audio.channels")) == "4"]
            for sid, props, pos in sinks:
                print(f"PipeWire sink {sid}: {props.get('node.name')}  channels={props.get('audio.channels')} position={pos}")
            if not four:
                print("Still no 4-channel sink: channels 3-4 unreachable via PipeWire.")
                return 1
        sid, props, pos = four[0]
        # Map our 4 file channels straight onto the sink's positions, no remixing.
        # stream.dont-remix links channel N to port N, so file channel 3 can only land on sink channel 3.
        if not (isinstance(pos, list) and len(pos) == 4):
            print(f"Sink channel positions unknown ({pos!r}); refusing to guess a mapping.")
            return 1
        cmap = ",".join(pos)
        cmd = ["pw-play", "--target", str(props.get("node.name", sid)), "--channels", "4",
               "--channel-map", cmap, "-P", "{ stream.dont-remix = true }", path]
        print("\n$ " + " ".join(cmd))
        print("Feel: left grip, pause, right grip, pause, sweep both, pulses both.")
        return subprocess.call(cmd)
    finally:
        if switched and restore is not None:
            subprocess.call(["wpctl", "set-profile", str(did), str(restore)])
            print(f"Restored device {did} to profile {restore} ({active.get('name')}).")


def cmd_alsa():
    path = make_wav()
    card = alsa_card()
    if not card:
        print("ALSA: no DualSense card.")
        return 1
    idx, cid, _ = card
    dev = f"hw:CARD={cid},DEV=0"
    cmd = ["aplay", "-D", dev, path]
    print("$ " + " ".join(cmd))
    print("Feel: left grip, pause, right grip, pause, sweep both, pulses both.")
    rc = subprocess.call(cmd)
    if rc != 0:
        devices, _ = pw_dualsense()
        did = devices[0][0] if devices else "<device id>"
        print("\nIf aplay said 'Device or resource busy', PipeWire holds the card. Release it, retry, restore:\n"
              f"  wpctl set-profile {did} 0      # profile 0 = off\n"
              f"  python3 {sys.argv[0]} alsa\n"
              f"  wpctl set-profile {did} <previous index>   # see `info`")
    return rc


def main(argv):
    cmd = argv[0] if argv else "info"
    if cmd == "info":
        return cmd_info()
    if cmd == "pipewire":
        return cmd_pipewire()
    if cmd == "alsa":
        return cmd_alsa()
    if cmd == "wav":
        print(make_wav())
        return 0
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]) or 0)
