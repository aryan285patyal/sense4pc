---
status: accepted
---

# Beating a game's native trigger effects: decide by measurement

GTA V Enhanced sends its own adaptive-trigger effects, and under ADR 0001 those overwrite ours. Before choosing a strategy, a test measures two things: how often GTA writes trigger fields (usbmon + Wireshark capture on Linux, with GTA running under Proton), and whether our HID writes still reach the controller while Steam Input holds it. Decision rule: if GTA writes rarely, re-assert our trigger state on a timer, which keeps native glyphs and lightbar. Otherwise, if Steam Input lets our writes through, run GTA under Steam Input so the game can't see the DualSense. Hooking GTA's HID writes in-process is the last resort. Exclusive controller ownership (HidHide plus a virtual pad) is rejected; it is the Steam Input option rebuilt with our own drivers.

## Decision

**Run GTA V Enhanced with Steam Input on.** Measured on Linux under Proton, 2026-12-19 and 2026-12-23 (#1):

| | Steam Input off | Steam Input on |
|---|---|---|
| GTA's trigger writes while shooting | 60.8/s, median gap 11 ms | 0 |
| GTA's trigger writes while driving | 51.1/s, median gap 11 ms | 0 |
| Our trigger writes | overwritten | reach the controller; a single write holds through shooting |

"Rarely" was fixed beforehand as at most 2 writes/s, with 10/s or more ruling re-assertion out, so re-asserting on a timer is out. With Steam Input on there is nothing to re-assert against: writing a trigger Effect when it changes is enough.

## Consequences

- GTA shows Xbox button prompts, and its native lightbar effects are lost (#9 rebuilds the wanted-level one).
- The user has to turn Steam Input on for the game, so the App should detect and explain a wrong setup (#9).
- GTA's own rumble still works through Steam Input, but the controller mutes our audio haptics while that rumble plays. Haptics for GTA (#8, #10) have to deal with this; turning vibration off in the game or in Steam Input is the first thing to try.

## Considered Options

- **Re-assert on a timer:** trivial to build; only works if the game writes trigger fields rarely.
- **Steam Input on:** no game-side work; we lose PlayStation glyphs and native lightbar effects.
- **Hook the game's HID writes:** keeps everything native; fragile across patches, and it is an active component, not a Game Adapter.
- **Exclusive ownership:** needs drivers that block a simple Steam release.
