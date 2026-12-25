# PROTOTYPE: choosing a game and changing how it feels (throwaway, not for main)

    dotnet run --project src/Sense4Pc.App -- --prototype [--page Games|Controller|Diagnostics] [--state Ready]

Everything is in memory: no controller and no UDP port, and nothing is saved. "Feel it" and "Test with a Recording" light
up the controller drawing instead of playing, and the slider in the yellow bar stands in for pulling the trigger. "Upload a Sound" opens a real 16-bit WAV file. The yellow bar switches
between the fake states and isn't part of the design.

This is the one design agreed on 2026-12-23 and 24. The three layouts it came from (Rules, Controller map, Effect studio) are in
this branch's history, in the commit "PROTOTYPE: three main-screen layouts for configuring how a game feels".

## What was agreed

For a Linux PC gamer with a DualSense who has never seen a Profile file.

- **Landing page** on every launch: supported games only. Each shows Built-in or Customized, when it changed, and any setup problem.
- **Controller page:** the game's Links on the left; on the right a small, clickable controller (L2, R2, left Grip, right Grip) at the top, with the editor for the picked Link below. Picking a part filters the Links; picking a Link lights its parts. Parts light up as the game sets off their Effects.
- **Groups:** Weapons, Vehicles and Other, each collapsible. The Game Event decides the group. Weapons are listed by weapon, so a rifle's trigger and haptic sit together.
- **Automatic** is a third type of Trigger Effect next to Resistance and Gun click: free, then a hard point, then ticks at the fire rate while held past it. The finger passing the hard point starts the ticks, not the game's shots, so for now it also ticks on an empty magazine. The fire rate is set on the Effect, 600 rounds a minute at first, in steps of 60. Only the rifle uses it in the Built-in Profile, with both strengths at maximum.
- **Trigger Effects** show as a bar chart with borders to drag and a marker that always shows where the trigger is now and which zone that is, **Haptic Effects** as a waveform with handles for strength, fades and length, plus start for a Sound. Sliders give exact values.
- **Grips:** a Haptic Effect plays in the left Grip, the right Grip or both.
- **Sounds:** WAV only, any length, at most 5 seconds play. The App keeps its own copy. Stereo goes left to left and right to right when both Grips play; otherwise it is mixed to one.
- **Effects** are named and shared within a game. "Make separate" splits one off. Deleting one names the Links that go with it.
- **Links:** States set off Trigger Effects and Moments set off Haptic Effects. One Effect per Game Event per part; a second offers to replace the first.
- **Saving** is explicit, with Revert. "Feel it" plays the unsaved version; a running game uses the saved one. Saving a Built-in Profile makes it the user's own (no Customize button); "Reset to Built-in" goes back. Leaving with unsaved changes asks.
- **Controller settings** apply to every game. The raw log and recording live in Diagnostics.
- **After v1:** Steam Input setup warnings (#9), a different Effect in each Grip for one Game Event, overall strength settings, editing the engine rumble, stopping ticks on an empty magazine, matching each gun's fire rate, Links from controller buttons, freehand waveforms, other audio formats.

## Data and actions the backend doesn't provide

Compared with `main` at d74339f, which has Profiles, Links, Sounds and Grips:

1. **Read and save a Profile's contents through code:** Effects, Links, names. Today the UI can only edit the JSON file.
2. **"Feel it":** play one unsaved Effect now.
3. **Mixing a stereo Sound to one** when it plays in a single Grip. Today only that side of the file plays.
4. **Two Haptic Effects for one Game Event,** one per Grip. Today the first matching Link wins, a Link has one `haptic`, and one haptic plays at a time.
5. **Start, length and fades for a Sound.** A `sound` has only `file` and `volume`, and files over 10 seconds are refused.
6. **Add a Sound:** copy a file into the Profile's folder, and read its shape for the waveform.
7. **Which Link was just set off,** to light up parts.
8. **List of supported games,** with display name and when each was last changed.
9. **Setup problems** (Steam Input off, game vibration on): #9.
10. **Friendly names for Game Events** ("Shotgun fired"), and whether each is a State or a Moment.
11. **Overall haptic and trigger strength** settings.
12. **How far each trigger is pulled.** The App only writes to the controller today, and ADR 0001 describes it that way; reading it needs a change to the Device layer and a note in that ADR.
13. **The Automatic Effect:** in the Profile format, and in the Engine, which has to switch the trigger between the hard point and the ticks because the controller holds one mode at a time. The bytes that felt best are in #11.

Not needed for v1: 4, 9 and 11, though the prototype still draws them. The fire rate limits (300 to 1200) are a guess.
