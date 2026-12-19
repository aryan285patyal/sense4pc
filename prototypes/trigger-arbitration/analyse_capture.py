"""PROTOTYPE - throwaway, ticket #1. Nothing here ships.

Question: how often does GTA V Enhanced send DualSense output reports that
write the trigger fields? (Each such write overwrites our Effect under ADR 0001.)

Reads Linux usbmon captures (.pcapng from dumpcap/Wireshark on usbmonN,
link types 220 and 189). USBPcap captures from Windows still work, for the
later Windows Device layer. Finds DualSense USB output reports (report 0x02,
48 bytes) sent either as interrupt OUT transfers (hidraw write) or SET_REPORT
control transfers (HIDIOCSOUTPUT / HidD_SetOutputReport), and reports, per capture:
  - output reports/s
  - trigger writes/s   (valid_flag0 has 0x04 R2 or 0x08 L2 set: overwrites ours)
  - trigger changes/s  (the written trigger bytes differ from the previous write)
  - gaps between trigger writes, a per-second timeline, and the distinct effects seen

Record one capture per activity (idle, shooting, driving) and run:
    python3 prototypes/trigger-arbitration/analyse_capture.py off-idle.pcapng off-shooting.pcapng ...
Options: --device BUS.ADDR to pick a device when several look like a DualSense.
"""

import statistics
import struct
import sys
from collections import Counter, defaultdict

LINKTYPE_USBPCAP = 249
LINKTYPE_USB_LINUX = 189          # 48-byte usbmon header
LINKTYPE_USB_LINUX_MMAPPED = 220  # 64-byte usbmon header (what dumpcap writes)
REPORT_LEN = 48
R2 = slice(11, 22)
L2 = slice(22, 33)


# --- capture file reading ---------------------------------------------------

def read_packets(path):
    """Yields (timestamp_seconds, linktype, bytes) from .pcap or .pcapng."""
    data = open(path, "rb").read()
    magic = data[:4]
    if magic == b"\x0a\x0d\x0d\x0a":
        yield from _pcapng(data)
    elif magic in (b"\xd4\xc3\xb2\xa1", b"\xa1\xb2\xc3\xd4", b"\x4d\x3c\xb2\xa1", b"\xa1\xb2\x3c\x4d"):
        yield from _pcap(data)
    else:
        raise SystemExit(f"{path}: not a pcap/pcapng file")


def _pcap(data):
    e = "<" if data[:4] in (b"\xd4\xc3\xb2\xa1", b"\x4d\x3c\xb2\xa1") else ">"
    nano = data[:4] in (b"\x4d\x3c\xb2\xa1", b"\xa1\xb2\x3c\x4d")
    linktype = struct.unpack_from(e + "I", data, 20)[0]
    off = 24
    while off + 16 <= len(data):
        sec, frac, incl, _ = struct.unpack_from(e + "IIII", data, off)
        off += 16
        yield sec + frac / (1e9 if nano else 1e6), linktype, data[off:off + incl]
        off += incl


def _pcapng(data):
    off, e, ifaces = 0, "<", []
    while off + 12 <= len(data):
        btype_raw = data[off:off + 4]
        if btype_raw == b"\x0a\x0d\x0d\x0a":  # section header: re-detect byte order
            e = "<" if data[off + 8:off + 12] == b"\x4d\x3c\x2b\x1a" else ">"
            ifaces = []
        btype, blen = struct.unpack_from(e + "II", data, off)
        body = data[off + 8:off + blen - 4]
        if btype == 1:  # interface description
            linktype = struct.unpack_from(e + "H", body, 0)[0]
            ifaces.append([linktype, 1e-6])
            o = 8
            while o + 4 <= len(body):
                code, ln = struct.unpack_from(e + "HH", body, o)
                if code == 0:
                    break
                if code == 9:  # if_tsresol
                    v = body[o + 4]
                    ifaces[-1][1] = 2.0 ** -(v & 0x7F) if v & 0x80 else 10.0 ** -v
                o += 4 + ((ln + 3) & ~3)
        elif btype == 6:  # enhanced packet
            iid, hi, lo, cap, _ = struct.unpack_from(e + "IIIII", body, 0)
            linktype, res = ifaces[iid]
            yield ((hi << 32) | lo) * res, linktype, body[20:20 + cap]
        off += blen


# --- USBPcap -> DualSense output reports ------------------------------------

def output_reports(path):
    """Yields (t, (bus, device), via, report_bytes) for every 48-byte report 0x02 sent host->device."""
    pending_setup = {}
    for t, linktype, pkt in read_packets(path):
        if linktype in (LINKTYPE_USB_LINUX, LINKTYPE_USB_LINUX_MMAPPED):
            yield from _usbmon(t, linktype, pkt)
            continue
        if linktype != LINKTYPE_USBPCAP or len(pkt) < 27:
            continue
        hlen, irp = struct.unpack_from("<HQ", pkt, 0)
        info = pkt[16]
        bus, dev = struct.unpack_from("<HH", pkt, 17)
        endpoint, transfer = pkt[21], pkt[22]
        payload = pkt[hlen:]
        to_device = not (info & 1)
        if transfer == 1 and not (endpoint & 0x80) and to_device:  # interrupt OUT
            if len(payload) == REPORT_LEN and payload[0] == 0x02:
                yield t, (bus, dev), "interrupt", payload
        elif transfer == 2 and len(pkt) >= 28:  # control
            stage = pkt[27]
            if stage == 0 and len(payload) >= 8:  # SETUP
                bm, breq, wval = payload[0], payload[1], struct.unpack_from("<H", payload, 2)[0]
                is_set_output_report = bm == 0x21 and breq == 0x09 and (wval >> 8) == 0x02
                if is_set_output_report:
                    pending_setup[irp] = True
                # Some captures carry the data right after the setup bytes.
                if is_set_output_report and len(payload) >= 8 + REPORT_LEN and payload[8] == 0x02:
                    pending_setup.pop(irp, None)
                    yield t, (bus, dev), "SET_REPORT", payload[8:8 + REPORT_LEN]
            elif stage == 1 and to_device and pending_setup.pop(irp, None):  # DATA
                if len(payload) == REPORT_LEN and payload[0] == 0x02:
                    yield t, (bus, dev), "SET_REPORT", payload


def _usbmon(t, linktype, pkt):
    """Linux usbmon: host->device data rides on the Submit ('S') event.

    Header (host byte order, little-endian on x86): id u64, type u8, xfer_type u8,
    epnum u8, devnum u8, busnum u16, flag_setup i8, flag_data i8, ts_sec i64,
    ts_usec i32, status i32, length u32, len_cap u32, setup[8]
    (+ interval, start_frame, xfer_flags, ndesc for the mmapped 64-byte form).
    """
    hlen = 64 if linktype == LINKTYPE_USB_LINUX_MMAPPED else 48
    if len(pkt) < hlen:
        return
    ev, xfer, ep, dev, bus = pkt[8], pkt[9], pkt[10], pkt[11], struct.unpack_from("<H", pkt, 12)[0]
    flag_setup = pkt[14]
    if ev != ord("S") or ep & 0x80:  # only submits towards the device
        return
    payload = pkt[hlen:]
    if xfer == 1:  # interrupt OUT
        if len(payload) == REPORT_LEN and payload[0] == 0x02:
            yield t, (bus, dev), "interrupt", payload
    elif xfer == 2 and flag_setup == 0:  # control, setup packet present
        setup = pkt[40:48]
        bm, breq, wval = setup[0], setup[1], struct.unpack_from("<H", setup, 2)[0]
        if bm == 0x21 and breq == 0x09 and (wval >> 8) == 0x02:
            if len(payload) >= REPORT_LEN and payload[0] == 0x02:
                yield t, (bus, dev), "SET_REPORT", payload[:REPORT_LEN]


# --- analysis ---------------------------------------------------------------

def describe_effect(b):
    return "off" if not any(b) else f"mode 0x{b[0]:02x} [{b[1:].hex(' ')}]"


def analyse(path, device=None):
    by_dev = defaultdict(list)
    for t, dev, via, r in output_reports(path):
        by_dev[dev].append((t, via, r))
    print(f"\n=== {path}")
    if not by_dev:
        print("  no DualSense USB output reports found (wrong usbmon bus? Bluetooth? GTA not using hidraw?)")
        return
    for dev, reps in sorted(by_dev.items()):
        print(f"  device {dev[0]}.{dev[1]}: {len(reps)} candidate output reports")
    dev = device or max(by_dev, key=lambda d: len(by_dev[d]))
    reps = by_dev.get(dev, [])
    if not reps:
        print(f"  device {dev} has no reports")
        return

    # Duration is the whole capture, not just first-to-last report, so idle is honest.
    times = [t for t, _, _ in read_packets(path)]
    t0, duration = min(times), max(times) - min(times) or 1e-9

    trig_writes, changes, effects, via_count = [], [], Counter(), Counter()
    prev = None
    for t, via, r in reps:
        via_count[via] += 1
        flags = r[1]
        if not flags & 0x0C:
            continue
        r2 = r[R2] if flags & 0x04 else None
        l2 = r[L2] if flags & 0x08 else None
        state = (r2, l2)
        trig_writes.append(t)
        if state != prev:
            changes.append(t)
            prev = state
        if r2 is not None:
            effects["R2 " + describe_effect(r2)] += 1
        if l2 is not None:
            effects["L2 " + describe_effect(l2)] += 1

    print(f"  analysing device {dev[0]}.{dev[1]}  capture length {duration:.1f}s  via {dict(via_count)}")
    print(f"  output reports    : {len(reps):6d}  {len(reps) / duration:8.2f}/s")
    print(f"  trigger writes    : {len(trig_writes):6d}  {len(trig_writes) / duration:8.2f}/s   <- each one overwrites our Effect")
    print(f"  trigger changes   : {len(changes):6d}  {len(changes) / duration:8.2f}/s")
    if len(trig_writes) > 1:
        gaps = [b - a for a, b in zip(trig_writes, trig_writes[1:])]
        print(f"  gap between trigger writes: min {min(gaps) * 1000:.1f} ms  median {statistics.median(gaps) * 1000:.1f} ms  "
              f"max {max(gaps):.2f} s")
    buckets = Counter(int(t - t0) for t in trig_writes)
    line = " ".join(f"{buckets.get(s, 0)}" for s in range(int(duration) + 1))
    print(f"  trigger writes per second (timeline): {line}")
    print("  distinct trigger effects written:")
    for name, n in effects.most_common(15):
        print(f"    {n:6d} x {name}")


def main(argv):
    device, files = None, []
    it = iter(argv)
    for a in it:
        if a == "--device":
            bus, addr = next(it).split(".")
            device = (int(bus), int(addr))
        else:
            files.append(a)
    if not files:
        print(__doc__)
        return
    for f in files:
        analyse(f, device)


if __name__ == "__main__":
    main(sys.argv[1:])
