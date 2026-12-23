# sense-4-pc

A Linux-first desktop app (Windows later) that adds DualSense adaptive triggers and HD haptics to PC games that don't support them natively, one game at a time.

## Agent skills

### Issue tracker

Issues live in GitHub Issues for `aryan285patyal/sense4pc`, managed via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Default five-role vocabulary (`needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`). See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `CONTEXT.md` plus `docs/adr/` at the repo root. See `docs/agents/domain.md`.

### UI contract

What the backend gives the UI, with fields and error cases: `docs/ui-contract.md`. Read it before UI work; update it in the same commit as any backend change that alters it.

## Layout and build

.NET 10 (`global.json` opts into the Microsoft.Testing.Platform runner). `dotnet test` runs everything; no controller needed.

- `src/Sense4Pc.Contracts` — Game Event records and the JSON wire codec. Depends on nothing.
- `src/Sense4Pc.Device` — `IController`, `IHapticOutput`, trigger and haptic Effects, DualSense report bytes. OS-independent.
- `src/Sense4Pc.Device.Linux` — hidraw `IController`, PipeWire/ALSA `IHapticOutput`; the only shipped Linux code that touches the controller.
- `src/Sense4Pc.Engine` — `EffectEngine` (Game Event → Effect), the UDP `GameEventReceiver`, and Recordings (capture and replay). No hardware code.
- `src/Sense4Pc.App` — Avalonia tray App; picks the Device layer per OS in `Composition.cs`.
- `tools/Sense4Pc.SendEvent` — sends a test Game Event. `tools/Sense4Pc.MeasureLatency` — times haptics on a real controller. See `docs/install/linux.md`.
