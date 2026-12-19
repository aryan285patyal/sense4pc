"""PROTOTYPE - throwaway, ticket #1. Nothing here ships.

Question: while Steam Input holds the DualSense, do our trigger-only HID output
reports still reach the controller and change the resistance?

Opens the DualSense (USB) the same way the real app would (CreateFile +
WriteFile on the HID device path, shared read/write) and sends report 0x02 with
only the two trigger valid-flags set, so rumble, lightbar and LEDs are untouched.

Run:  python prototypes/trigger-arbitration/trigger_probe.py
Keys: 1 = rigid (full), 2 = rigid from halfway, 0 = off,
      h = toggle hold (re-send current effect every 100 ms), q = quit
"""

import ctypes
import ctypes.wintypes as wt
import msvcrt
import time

SONY_VID = 0x054C
DUALSENSE_PIDS = {0x0CE6: "DualSense", 0x0DF2: "DualSense Edge"}
USB_OUTPUT_REPORT_LEN = 48

# --- Windows HID plumbing (minimal) -----------------------------------------

setupapi = ctypes.WinDLL("setupapi", use_last_error=True)
hid = ctypes.WinDLL("hid", use_last_error=True)
kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)


class GUID(ctypes.Structure):
    _fields_ = [("Data1", wt.DWORD), ("Data2", wt.WORD), ("Data3", wt.WORD), ("Data4", ctypes.c_ubyte * 8)]


class SP_DEVICE_INTERFACE_DATA(ctypes.Structure):
    _fields_ = [("cbSize", wt.DWORD), ("InterfaceClassGuid", GUID), ("Flags", wt.DWORD), ("Reserved", ctypes.c_void_p)]


class HIDD_ATTRIBUTES(ctypes.Structure):
    _fields_ = [("Size", wt.ULONG), ("VendorID", wt.USHORT), ("ProductID", wt.USHORT), ("VersionNumber", wt.USHORT)]


class HIDP_CAPS(ctypes.Structure):
    _fields_ = [
        ("Usage", wt.USHORT), ("UsagePage", wt.USHORT),
        ("InputReportByteLength", wt.USHORT), ("OutputReportByteLength", wt.USHORT),
        ("FeatureReportByteLength", wt.USHORT), ("Reserved", wt.USHORT * 17),
        ("rest", wt.USHORT * 10),
    ]


DIGCF_PRESENT, DIGCF_DEVICEINTERFACE = 0x2, 0x10
GENERIC_READ, GENERIC_WRITE = 0x80000000, 0x40000000
FILE_SHARE_READ, FILE_SHARE_WRITE = 0x1, 0x2
OPEN_EXISTING = 3
INVALID_HANDLE = ctypes.c_void_p(-1).value

setupapi.SetupDiGetClassDevsW.restype = ctypes.c_void_p
setupapi.SetupDiGetClassDevsW.argtypes = [ctypes.POINTER(GUID), wt.LPCWSTR, wt.HWND, wt.DWORD]
setupapi.SetupDiEnumDeviceInterfaces.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.POINTER(GUID), wt.DWORD, ctypes.POINTER(SP_DEVICE_INTERFACE_DATA)]
setupapi.SetupDiGetDeviceInterfaceDetailW.argtypes = [ctypes.c_void_p, ctypes.POINTER(SP_DEVICE_INTERFACE_DATA), ctypes.c_void_p, wt.DWORD, ctypes.POINTER(wt.DWORD), ctypes.c_void_p]
setupapi.SetupDiDestroyDeviceInfoList.argtypes = [ctypes.c_void_p]
kernel32.CreateFileW.restype = ctypes.c_void_p
kernel32.CreateFileW.argtypes = [wt.LPCWSTR, wt.DWORD, wt.DWORD, ctypes.c_void_p, wt.DWORD, wt.DWORD, wt.HANDLE]
kernel32.WriteFile.argtypes = [ctypes.c_void_p, ctypes.c_void_p, wt.DWORD, ctypes.POINTER(wt.DWORD), ctypes.c_void_p]
kernel32.CloseHandle.argtypes = [ctypes.c_void_p]
hid.HidD_GetAttributes.argtypes = [ctypes.c_void_p, ctypes.POINTER(HIDD_ATTRIBUTES)]
hid.HidD_GetPreparsedData.argtypes = [ctypes.c_void_p, ctypes.POINTER(ctypes.c_void_p)]
hid.HidD_FreePreparsedData.argtypes = [ctypes.c_void_p]
hid.HidP_GetCaps.argtypes = [ctypes.c_void_p, ctypes.POINTER(HIDP_CAPS)]


def hid_device_paths():
    guid = GUID()
    hid.HidD_GetHidGuid(ctypes.byref(guid))
    devs = setupapi.SetupDiGetClassDevsW(ctypes.byref(guid), None, None, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE)
    paths, i = [], 0
    try:
        while True:
            iface = SP_DEVICE_INTERFACE_DATA(cbSize=ctypes.sizeof(SP_DEVICE_INTERFACE_DATA))
            if not setupapi.SetupDiEnumDeviceInterfaces(devs, None, ctypes.byref(guid), i, ctypes.byref(iface)):
                break
            i += 1
            needed = wt.DWORD()
            setupapi.SetupDiGetDeviceInterfaceDetailW(devs, ctypes.byref(iface), None, 0, ctypes.byref(needed), None)
            buf = ctypes.create_string_buffer(needed.value)
            # cbSize of SP_DEVICE_INTERFACE_DETAIL_DATA_W: 8 on 64-bit, 6 on 32-bit
            ctypes.c_uint32.from_buffer(buf).value = 8 if ctypes.sizeof(ctypes.c_void_p) == 8 else 6
            if setupapi.SetupDiGetDeviceInterfaceDetailW(devs, ctypes.byref(iface), buf, needed, None, None):
                paths.append(ctypes.wstring_at(ctypes.addressof(buf) + 4))
    finally:
        setupapi.SetupDiDestroyDeviceInfoList(devs)
    return paths


def open_path(path, access):
    h = kernel32.CreateFileW(path, access, FILE_SHARE_READ | FILE_SHARE_WRITE, None, OPEN_EXISTING, 0, None)
    return (None, ctypes.get_last_error()) if h in (None, INVALID_HANDLE) else (h, 0)


def describe(h):
    attrs = HIDD_ATTRIBUTES(Size=ctypes.sizeof(HIDD_ATTRIBUTES))
    hid.HidD_GetAttributes(h, ctypes.byref(attrs))
    caps, pp = HIDP_CAPS(), ctypes.c_void_p()
    if hid.HidD_GetPreparsedData(h, ctypes.byref(pp)):
        hid.HidP_GetCaps(pp, ctypes.byref(caps))
        hid.HidD_FreePreparsedData(pp)
    return attrs, caps


WIN_ERRORS = {5: "ACCESS_DENIED", 32: "SHARING_VIOLATION", 2: "FILE_NOT_FOUND", 1167: "DEVICE_NOT_CONNECTED"}


def find_dualsense():
    """Returns (handle, path, mode, out_len). Prints every attempt."""
    candidates = [p for p in hid_device_paths() if "vid_054c" in p.lower()]
    if not candidates:
        print("No Sony HID device found. Is the DualSense plugged in over USB?")
        return None
    for path in candidates:
        print(f"candidate: {path}")
        for access, label in ((GENERIC_READ | GENERIC_WRITE, "read+write"), (GENERIC_WRITE, "write-only")):
            h, err = open_path(path, access)
            if not h:
                print(f"  open {label}: FAILED error={err} {WIN_ERRORS.get(err, '')}")
                continue
            attrs, caps = describe(h)
            name = DUALSENSE_PIDS.get(attrs.ProductID)
            print(f"  open {label}: OK  pid=0x{attrs.ProductID:04x} ({name or 'not a DualSense'}) "
                  f"output report length={caps.OutputReportByteLength}")
            if attrs.VendorID == SONY_VID and name and caps.OutputReportByteLength == USB_OUTPUT_REPORT_LEN:
                return h, path, label
            if name and caps.OutputReportByteLength != USB_OUTPUT_REPORT_LEN:
                print("  -> looks like Bluetooth (or another layout). This probe is USB only.")
            kernel32.CloseHandle(h)
    return None


# --- The report under test --------------------------------------------------

EFFECTS = {
    "0": ("off", bytes([0x00] * 11)),
    "1": ("rigid full", bytes([0x01, 0x00, 0xFF] + [0] * 8)),        # mode 0x01: start=0, force=255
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


def send(h, report):
    written = wt.DWORD()
    ok = kernel32.WriteFile(h, report, len(report), ctypes.byref(written), None)
    err = 0 if ok else ctypes.get_last_error()
    return bool(ok), written.value, err


def main():
    found = find_dualsense()
    if not found:
        return
    h, path, access = found
    print(f"\nUsing {path} ({access})")
    print(__doc__.split("Keys:")[1].strip(), "\n")
    current, hold, sends, fails, last_send, last_print = "0", False, 0, 0, 0.0, 0.0
    status = "nothing sent yet"
    try:
        while True:
            key = msvcrt.getwch() if msvcrt.kbhit() else None
            if key == "q":
                break
            if key == "h":
                hold = not hold
            if key in EFFECTS:
                current = key
            now = time.monotonic()
            if key in EFFECTS or (hold and now - last_send >= 0.1):
                ok, n, err = send(h, trigger_only_report(EFFECTS[current][1]))
                sends, fails, last_send = sends + 1, fails + (not ok), now
                status = f"OK ({n} bytes)" if ok else f"FAIL err={err} {WIN_ERRORS.get(err, '')}"
            # Surface state on every key press, and once a second while holding.
            if key or (hold and now - last_print >= 1.0):
                last_print = now
                report = trigger_only_report(EFFECTS[current][1])
                print(f"effect={EFFECTS[current][0]:<18} hold={'on ' if hold else 'off'} sends={sends} "
                      f"fails={fails} last={status}  hdr={report[:3].hex(' ')} R2/L2={report[11:14].hex(' ')}")
            time.sleep(0.005)
    finally:
        send(h, trigger_only_report(EFFECTS["0"][1]))
        kernel32.CloseHandle(h)
        print(f"Released triggers. total sends={sends} fails={fails}")


if __name__ == "__main__":
    main()
