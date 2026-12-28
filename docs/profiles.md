# Profiles

A Profile is a JSON file that decides how one game feels. The Built-in Profile ships with the App. Press
**Customize** to copy it to `~/.config/sense-4-pc/profiles/<game>.json`; from then on your copy is used instead.
Saving it applies it within a second. If it has a mistake, the App says where, and the last version that worked
stays active. Delete the file to go back to the Built-in Profile.

`profile.schema.json` next to it lets editors such as VS Code complete and check names and values.

```json
{
  "$schema": "./profile.schema.json",
  "profileVersion": 1,
  "game": "gta-v-enhanced",
  "effects": {
    "pistol-trigger": { "type": "weapon", "start": 4, "end": 6, "strength": 6 },
    "engine": {
      "type": "continuous",
      "frequency": { "from": "rpm", "in": [0, 1], "out": [35, 120] },
      "amplitude": 0.3
    }
  },
  "links": [
    { "on": "equippedWeapon", "when": { "weaponClass": "pistol" }, "rightTrigger": "pistol-trigger" },
    { "on": "vehicleTelemetry", "haptic": "engine" }
  ]
}
```

## Effects

Each has a name of your choice, and several Links can use the same one.

| `type` | For | Settings |
|---|---|---|
| `off` | trigger | none: no resistance |
| `lightbar` | light bar, States | `red`, `green`, `blue` from 0 to 255. All zero turns it off. |
| `resistance` | trigger | `position` 0-9 (where it starts), `strength` 1-8 |
| `weapon` | trigger | `start` 2-7, `end` 3-8 (after `start`), `strength` 1-8: gives way with a click |
| `automatic` | trigger | `start`, `end`, `tickStart`, `hardStrength`, `tickStrength`, `rpm` (see below) |
| `pulse` | haptic, Moments | `frequency` 10-1000 Hz, `amplitude` 0-1, `attackMs`, `releaseMs`, `durationMs` (up to 5000) |
| `sound` | haptic, Moments | `file`: a WAV file in the Profile's folder, up to 10 seconds, mono or stereo (left and right grip); `volume` 0-1, optional |
| `continuous` | haptic, States | `frequency` 10-1000 Hz, `amplitude` 0-1: plays for as long as the game keeps sending the State |

**Automatic.** The GTA rifle uses these settings.

```json
{ "type": "automatic", "start": 80, "end": 152, "tickStart": 80,
  "hardStrength": 255, "tickStrength": 255, "rpm": 600 }
```

All six values are integers. Positions use the full travel from 0 to 255. The trigger moves freely
until the hard point at `start` (1–246). Its `end` (2–247) must be greater than `start`.
`end` sets where ticking begins. Pull past `end + 8` to start ticking and ease back to `end` or
below to restore the hard point. Between the thresholds the previous mode holds.
`tickStart` only positions the vibration in tick mode. It must be from 1 through `end` so you
feel the ticks as soon as the mode switches. Both strengths run from 1 to 255.
`rpm` runs from 300 to 1200 in steps of 60.
The controller ticks once per 60 RPM each second, so 600 RPM gives 10 ticks per second.
The finger controls the ticks, even with an empty magazine. The rate limits are provisional
pending a check by hand. A User Profile keeps its existing rifle settings until edited or reset.

Every haptic Effect also takes `grips`: `left`, `right` or `both` (the default). A stereo `sound` in one Grip plays only that
Grip's channel.

**Following a value.** `position`, the `strength` of a trigger Effect, and the `frequency` and `amplitude` of a
`continuous` one can follow a number in the Game Event: `{ "from": "rpm", "in": [0, 1], "out": [35, 120] }`. Values
outside `in` stop at its ends. A trigger `strength` may go down to 0 this way, which means no resistance.

## Links

`on` names the Game Event, and `when` (optional) narrows it down. The first Link that matches wins. If none matches
a State, the outputs its other Links drive are released.

| `on` | Kind | `when` | Numbers to follow | Outputs |
|---|---|---|---|---|
| `equippedWeapon` | State | `weaponClass`: `none`, `melee`, `pistol`, `rifle`, `shotgun`, `heavy` | | `leftTrigger`, `rightTrigger`, `haptic` |
| `weaponFired` | Moment | `weaponClass` | | `haptic` |
| `playerOnFoot` | State | | | `leftTrigger`, `rightTrigger`, `haptic` |
| `playerInVehicle` | State | | | `leftTrigger`, `rightTrigger`, `haptic` |
| `vehicleTelemetry` | State | | `rpm`, 0 to 1 | `leftTrigger`, `rightTrigger`, `haptic` |
| `wantedLevel` | State | | `stars`, 0 to 5 | `leftTrigger`, `rightTrigger`, `haptic`, `lightbar` |

Any State Link can also set `lightbar`. Each color channel can follow a numeric field. The GTA Built-in
Profile maps `stars` to red intensity, from off at zero stars to full red at five. The light bar clears
after 500 ms without a report from its State.

Weapon trigger Effects release on entry to a vehicle. Weapon reports during the drive update the remembered
class without taking over a pedal. On foot, the Engine releases weapon triggers after 500 ms without a weapon
report, including when GTA pauses in a menu. A fresh report restores the Effect.

If a `playerInVehicle` Link sets a trigger, add a `playerOnFoot` Link with an `off` Effect to release it, and the other
way round. For other competing States, the latest one wins until ticket #6 adds priorities.

Other triggers keep their last Effect if the game stops sending. A `continuous` haptic stops after half a second.

One haptic Effect plays at a time: a pulse or sound silences a continuous one until it ends. Mixing is ticket #6.
