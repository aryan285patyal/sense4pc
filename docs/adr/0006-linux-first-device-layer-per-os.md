# Linux first, with a Device layer per operating system

The developer plays on Linux, with games running under Proton, so sense-4-pc is built and tested on Linux first. Only the Device layer and the UI depend on the operating system. The Device layer sits behind an interface: the Linux implementation uses hidraw for trigger output reports and the controller's USB audio device (ALSA/PipeWire) for haptics; a Windows implementation (HID + WASAPI) comes later. The UI uses Avalonia instead of WPF so the same App runs on both. Contracts, Engine, Profiles and Recordings are OS-independent. Game Adapters running inside a Proton game reach the native Linux App over localhost UDP unchanged (ADR 0004).

## Considered Options

- **Windows only, as first planned:** the developer couldn't test on his own machine.
- **Both from day one:** twice the Device work before anything can be felt, and only one platform testable locally.

## Consequences

- Non-root access to the controller on Linux needs a udev rule, which becomes part of installation.
- Steam Input behaviour under Proton has to be measured on Linux, not assumed from Windows reports (ADR 0005).
