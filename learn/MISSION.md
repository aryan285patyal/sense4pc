# Mission: The DualSense output report

> Draft, inferred from the sense4pc repo (ADR 0002, ADR 0005, `prototypes/trigger-arbitration/trigger_probe.py`). Not yet confirmed by the learner.

## Why
sense4pc owns its DualSense device layer (ADR 0002): it builds HID output reports itself to drive adaptive triggers, instead of asking DSX to. To build that layer, and to finish the trigger-arbitration spike (ADR 0005), you need to write and read output reports byte by byte, and know which bytes leave the game's own Effects untouched.

## Success looks like
- Explain every byte that `trigger_probe.py` sends, with a source for each claim.
- Write a trigger-only USB report (report `0x02`) by hand that changes only the fields you mean to change.
- Pick a trigger mode byte (Off, Feedback, Weapon, Vibration) and fill its parameter bytes.
- Spot a USB report and a game's trigger write in a USBPcap capture (input to ADR 0005).
- Later: frame the same data as a Bluetooth report (`0x31`, seq/tag, CRC32).

## Constraints
- Learn alongside building sense4pc: every lesson should feed real code or a spike.
- Windows, USB first; Bluetooth comes later (ADR 0004).

## Out of scope
- HD haptics over the USB audio channels (WASAPI). It is a separate path, not the HID report.
- Input reports (buttons, sticks, gyro), except where they help verify an Effect.
