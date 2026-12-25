# sense-4-pc writes to the controller but never owns it

sense-4-pc only sends output to the DualSense (trigger effects over HID, haptic waveforms over the USB audio channels). The game and Steam Input keep reading the real controller as they normally would. We rejected the alternative of hiding the controller (HidHide) and giving the game a virtual one: that route needs a kernel driver, adds input latency and makes a Steam release much harder. The cost is that a game that sends its own trigger or rumble output can fight with our Effects, and that conflict has to be handled game by game. One opt-in exception: the user can give sense-4-pc sole use of the controller's *audio* device for lower haptic latency (#3). It is off by default and never affects input or what the game can read.

Amended 2026-12-24: sense-4-pc may also read how far the triggers are pulled. The Automatic Trigger Effect needs it, because the controller holds one trigger mode at a time and we have to switch modes as the finger moves (#11), and the editor shows it (#26). This is reading alongside the game and Steam Input; the controller is still never taken over, hidden or replaced.

## Status

accepted

## Considered Options

- **Overlay (chosen):** user mode only, works alongside Steam Input.
- **Exclusive owner with a virtual controller:** full control over every byte and can intercept the game's rumble, but has a driver dependency and makes distribution harder. Revisit only if a target game makes the overlay unworkable.
