# DualSense Output Report Resources

## Knowledge

- [Linux kernel `drivers/hid/hid-playstation.c`](https://github.com/torvalds/linux/blob/master/drivers/hid/hid-playstation.c)
  The DualSense driver written by Sony Interactive Entertainment (copyright header). It is the highest-trust source. `struct dualsense_output_report_common` (47 bytes, `static_assert`), the USB/BT wrappers, every `DS_OUTPUT_VALID_FLAG*` bit, the BT seq/tag and CRC32 (`PS_OUTPUT_CRC32_SEED 0xA2`). It does **not** name the trigger bytes (they sit in `reserved2[27]`). Use for: report layout, flags, Bluetooth framing, rumble v1/v2.
- [SDL `src/joystick/hidapi/SDL_hidapi_ps5.c`](https://github.com/libsdl-org/SDL/blob/main/src/joystick/hidapi/SDL_hidapi_ps5.c)
  Production driver used by Steam and many games. `DS5EffectsState_t` names `rgucRightTriggerEffect[11]` at common offset 10 and `rgucLeftTriggerEffect[11]` at 21. It sends 48 bytes on USB and 78 on BT. Use for: trigger block offsets, the real-world USB length, how a shipping driver zeroes and flags a report.
- [dualsensectl `main.c`](https://github.com/nowrep/dualsensectl/blob/main/main.c)
  Linux CLI that sets trigger effects. Names `valid_flag0` bit 2 and bit 3 `RIGHT/LEFT_TRIGGER_MOTOR_ENABLE`, splits each trigger block into `mode` + `param[10]`, and defines the modes Off `0x05`, Feedback `0x21`, Weapon `0x25`, Vibration `0x26`, and others. Use for: trigger valid flags and mode bytes.
- [Nielk1, *TriggerEffectGenerator* (gist, MIT)](https://gist.github.com/Nielk1/6d54cc2c00d2201ccb8c2720ad7538db)
  The most detailed public reference for the 11-byte trigger block: every mode with its bit pattern and parameter packing. It marks the `Simple_*` modes (`0x01`, `0x02`, `0x06`) as unofficial and says firmware may drop them. Use for: building parameter bytes for any trigger mode.
- [Microsoft Learn, `HIDP_CAPS`](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/hidpi/ns-hidpi-_hidp_caps)
  `OutputReportByteLength` "Includes the report ID, which is prepended to the report data." Use for: why Windows reports 48 for the DualSense (1 ID byte + 47 common bytes).
- [Microsoft Learn, *Sending HID reports*](https://learn.microsoft.com/en-us/windows-hardware/drivers/hid/sending-hid-reports)
  "User-mode applications use WriteFile to continuously send output reports to a HID collection." Use for: the Windows send path the probe uses.

## Wisdom (Communities)

- [SDL GitHub issues/discussions](https://github.com/libsdl-org/SDL/issues)
  The PS5 HIDAPI driver maintainers answer DualSense protocol questions there. Use for: firmware quirks, BT oddities. Search before you post.
- [dualsensectl issues](https://github.com/nowrep/dualsensectl/issues)
  A small, focused community around trigger effects on real hardware. Use for: "does mode X work on firmware Y" questions.

## Gaps

- No official Sony public documentation for the output report or trigger modes. Everything here is from drivers and reverse engineering.
- No Microsoft text found yet saying a user-mode `WriteFile` buffer must be exactly `OutputReportByteLength` (try *Initializing HID Reports*).
- Trigger mode `0x00`: no source lists it. Unverified whether it acts as Off.
- Bit 4 of `valid_flag0`: not named in any source read so far.
