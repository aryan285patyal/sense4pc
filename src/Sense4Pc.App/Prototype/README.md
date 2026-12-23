# PROTOTYPE: main screen (throwaway, not for main)

Question: what should the main screen look like?
User (assumed): a Linux PC gamer with a DualSense.
Main job: configure how the current game feels. Create, edit and save haptic Effects, link them to what sets them off, and change controller settings. Seeing that the controller and game are working supports that job.

    dotnet run --project src/Sense4Pc.App -- --prototype [--variant A|B|C] [--state Ready]

Left/right arrow keys switch layout, up/down switch state (not while a slider or text box has focus; use the yellow bar). Everything is in memory: no controller, no UDP port, no files.

- **A, Rules:** starts from what happens. One page of "when → feel" rules, edited in place.
- **B, Controller map:** starts from the controller. Pick a part to see and change what it does.
- **C, Effect studio:** starts from the feeling. A library of Effects, a large editor, and what plays each one.

Fake data uses real models where they exist: `TriggerEffect` ranges and `EquippedWeapon` (main), `HapticEffect`, `WeaponFired` and exclusive haptics (branch `issue-3-haptic-effects`).

## Data and actions the layouts need that the backend doesn't provide

Needed by all three layouts:

1. **Profiles** (#5): list per game, load, save, revert, Customize, whether it is Built-in, and validation errors as values.
2. **Effects as named things in a Profile**: create, rename, duplicate, delete, and which links use one. #5 only says a Profile maps Game Events to Effects; it doesn't name or share them.
3. **Links**: add, change and remove "when X, play Y", plus the list of things that can be linked, with friendly names and whether each is a State or a Moment.
4. **Controller inputs as a source** ("R2 pulled", "Cross pressed"). No ticket covers this. The App only writes to the controller today; this needs it to read input, and the glossary only has Profiles mapping Game Events.
5. **"Feel it"**: play an Effect on the controller now, unsaved, without a game (#11 asks for this for triggers only).
6. **The current game**: which one is running, or that none is. No ticket.
7. **Overall haptic strength and trigger strength** settings. No ticket. Exclusive haptics exists in #3.
8. **Allowed ranges for haptic Effects.** `HapticEffect` has no limits; the prototype invents 20-400 Hz and 10-1000 ms. Trigger ranges are known.
9. **The kind of controller problem** as a value, to offer the right fix without parsing `Status`.
