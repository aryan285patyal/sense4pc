# PROTOTYPE: choosing a game and changing how it feels (throwaway, not for main)

    dotnet run --project src/Sense4Pc.App -- --prototype [--page Games|Controller|Diagnostics] [--state Ready]

Everything is in memory: no controller and no UDP port, and nothing is saved. "Feel it" and "Test with a Recording" light
up the controller drawing instead of playing. "Upload a Sound" opens a real 16-bit WAV file. The yellow bar switches
between the fake states and isn't part of the design.

This is the one design agreed on 2026-12-23. The three layouts it came from (Rules, Controller map, Effect studio) are in
this branch's history, in the commit "PROTOTYPE: three main-screen layouts for configuring how a game feels".

## What was agreed

For a Linux PC gamer with a DualSense who has never seen a Profile file.

- **Landing page** on every launch: supported games only. Each shows Built-in or Customized, when it changed, and any setup problem.
- **Controller page:** the controller with L2, R2, left Grip and right Grip; the game's Links; the editor for the picked Link. Picking a part filters the Links; picking a Link lights its parts. Parts light up as the game sets off their Effects.
- **Trigger Effects** show as a bar chart, **Haptic Effects** as a waveform with handles for strength, fades and length, plus start for a Sound. Sliders give exact values.
- **Grips:** a Haptic Effect plays in the left Grip, the right Grip or both.
- **Sounds:** WAV only, any length, at most 5 seconds play. The App keeps its own copy. Stereo goes left to left and right to right when both Grips play; otherwise it is mixed to one.
- **Effects** are named and shared within a game. "Make separate" splits one off. Deleting one names the Links that go with it.
- **Links:** States set off Trigger Effects and Moments set off Haptic Effects. One Effect per Game Event per part; a second offers to replace the first.
- **Saving** is explicit, with Revert. "Feel it" plays the unsaved version; a running game uses the saved one. Saving a Built-in Profile makes it the user's own (no Customize button); "Reset to Built-in" goes back. Leaving with unsaved changes asks.
- **Controller settings** apply to every game. The raw log and recording live in Diagnostics.
- **Later:** Links from controller buttons, freehand waveforms, other audio formats, editing continuous haptics.

## Data and actions the backend doesn't provide

Compared with `main` and the unmerged branch `issue-5-profiles` (read on 2026-12-23):

1. **Read and save a Profile's contents through code:** Effects, Links, names. That branch only lets the UI edit the JSON file.
2. **"Feel it":** play one unsaved Effect now.
3. **Which Grips a Haptic Effect plays in.** There, a pulse always plays in both, and a rule has one `haptic` output.
4. **Two Haptic Effects for one Game Event,** one per Grip. There, the first matching rule wins, and one haptic plays at a time.
5. **Start, length and fades for a Sound.** A `clip` there has only `file` and `volume`, and refuses files over 10 seconds.
6. **Add a Sound:** copy a file into the Profile's folder, and read its shape for the waveform.
7. **Which Link was just set off,** to light up parts.
8. **List of supported games,** with display name and when each was last changed.
9. **Setup problems** (Steam Input off, game vibration on): #9.
10. **Friendly names for Game Events** ("Shotgun fired"), and whether each is a State or a Moment.
11. **Overall haptic and trigger strength** settings.

Wording: that branch calls them "rules" and "clips"; the glossary now says Link and Sound.
