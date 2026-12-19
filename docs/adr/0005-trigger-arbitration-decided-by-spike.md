---
status: proposed
---

# Beating a game's native trigger effects: decide by measurement

GTA V Enhanced sends its own adaptive-trigger effects, and under ADR 0001 those overwrite ours. Before choosing a strategy, a test measures two things: how often GTA writes trigger fields (usbmon + Wireshark capture on Linux, with GTA running under Proton), and whether our HID writes still reach the controller while Steam Input holds it. Decision rule: if GTA writes rarely, re-assert our trigger state on a timer, which keeps native glyphs and lightbar. Otherwise, if Steam Input lets our writes through, run GTA under Steam Input so the game can't see the DualSense. Hooking GTA's HID writes in-process is the last resort. Exclusive controller ownership (HidHide plus a virtual pad) is rejected; it is the Steam Input option rebuilt with our own drivers.

## Considered Options

- **Re-assert on a timer:** trivial to build; only works if the game writes trigger fields rarely.
- **Steam Input on:** no game-side work; we lose PlayStation glyphs and native lightbar effects.
- **Hook the game's HID writes:** keeps everything native; fragile across patches, and it is an active component, not a Game Adapter.
- **Exclusive ownership:** needs drivers that block a simple Steam release.
