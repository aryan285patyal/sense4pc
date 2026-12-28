# sense-4-pc

A Linux-first desktop app (Windows later) that adds DualSense adaptive triggers and HD haptics to PC games that don't support them natively, one game at a time.

These rules are for every coding agent. Codex reads this file directly; Claude Code reads it through the import in `CLAUDE.md`. Change rules here, never in `CLAUDE.md`.

## Agent skills

Tickets are worked with the `mattpocock-skills` plugin. The user starts one with `implement`, which only they can call; it uses `tdd` and `code-review` along the way. A skill is called as `/mattpocock-skills:<name>` in Claude Code and `$mattpocock-skills:<name>` in Codex. If it isn't installed, follow the ticket and the docs below without it. Installing: `docs/agents/setup.md`.

### Issue tracker

Issues live in GitHub Issues for `aryan285patyal/sense4pc`, managed via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Default five-role vocabulary (`needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`). See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `CONTEXT.md` plus `docs/adr/` at the repo root. See `docs/agents/domain.md`.

### UI contract

What the backend gives the UI, with fields and error cases: `docs/ui-contract.md`. Read it before UI work; update it in the same commit as any backend change that alters it.

## Working in parallel

Several agents work on this repo at the same time, one ticket each.

- **Start in your own worktree**, whichever agent you are, from fresh `origin/main`: `git fetch && git worktree add .claude/worktrees/issue-<N>-<slug> -b issue-<N>-<slug> origin/main`. Leave the main checkout and other agents' worktrees and branches as you found them.
- **Before coding, look for overlap**: `gh pr list` and `git worktree list`. If another branch is changing the same interface or file, tell the user before going on.
- **The contract is what others build against**: `docs/ui-contract.md`, plus the public types in `Sense4Pc.Contracts` and the interfaces in `Sense4Pc.Device`. Build to it as written. When your ticket needs it changed, prefer adding to it, make the change its own small PR that merges first, and tell the user, because other branches depend on it.
- **Keep shared files to wiring.** `App.cs`, `MainWindow.cs`, `EffectEngine.cs`, `GameEventCodec.cs` and `AGENTS.md` are where branches collide. Put new behaviour in new files and add only the lines that connect it.
- **Stay in your ticket.** Note unrelated fixes or renames for the user as separate work.
- **Before asking for a merge**, merge the latest `origin/main` into your branch, then run `dotnet build` and `dotnet test` on the result.
- **The controller and UDP port 49650 are shared too**: one App at a time. Check with `ss -lunp | grep 49650`, and stop only an App you started.

GitHub Actions runs the **Linux** check on every pull request, including drafts, and every push to `main`.
Run the build and tests locally first. Wait for a green Linux check before asking for a merge.

## Layout and build

.NET 10 (`global.json` opts into the Microsoft.Testing.Platform runner). `dotnet test` runs everything; no controller needed. If `dotnet` isn't found, try `~/.dotnet/dotnet`.

In a sandbox (Codex's default), git writes, `gh`, package restore and local UDP are blocked. Ask the user to approve those commands to run outside it. `dotnet test` is one of them: the tests that use UDP fail inside with "Permission denied", which is not a bug in the code.

- `src/Sense4Pc.Contracts` — Game Event records and the JSON wire codec. Depends on nothing. Its .NET Standard 2.0 build, for Game Adapters inside a game, only encodes.
- `src/Sense4Pc.Adapter.Gta` — native C++ Game Adapter for Script Hook V. Build with `make -C src/Sense4Pc.Adapter.Gta` on Linux. The Contracts tests use host `g++` to check the packets against `GameEventCodec`. See [GTA V on Linux](docs/install/gta-v-linux.md).
- `src/Sense4Pc.Device` — `IController`, `IHapticOutput`, trigger and haptic Effects, DualSense report bytes. OS-independent.
- `src/Sense4Pc.Device.Linux` — hidraw `IController`, PipeWire/ALSA `IHapticOutput`; the only shipped Linux code that touches the controller.
- `src/Sense4Pc.Engine` — `EffectEngine` (Game Event → Effect), the UDP `GameEventReceiver`, Recordings (capture and replay), and Profiles (`Profiles/`: Built-in JSON, schema, loading, the user folder). No hardware code.
- `src/Sense4Pc.App` — Avalonia tray App; picks the Device layer per OS in `Composition.cs`.
- `tools/Sense4Pc.SendEvent` — sends a test Game Event. `tools/Sense4Pc.MeasureLatency` — times haptics on a real controller. See `docs/install/linux.md`.
