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
| `resistance` | trigger | `position` 0-9 (where it starts), `strength` 1-8 |
| `weapon` | trigger | `start` 2-7, `end` 3-8 (after `start`), `strength` 1-8: gives way with a click |
| `pulse` | haptic, Moments | `frequency` 10-1000 Hz, `amplitude` 0-1, `attackMs`, `releaseMs`, `durationMs` (up to 5000) |
| `sound` | haptic, Moments | `file`: a WAV file in the Profile's folder, up to 10 seconds, mono or stereo (left and right grip); `volume` 0-1, optional |
| `continuous` | haptic, States | `frequency` 10-1000 Hz, `amplitude` 0-1: plays for as long as the game keeps sending the State |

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

If a `playerInVehicle` Link sets a trigger, add a `playerOnFoot` Link with an `off` Effect to release it, and the other
way round. When several States drive the same trigger, the latest one wins until ticket #6 adds priorities.

A trigger keeps its last Effect if the game stops sending; a `continuous` haptic stops after half a second.

One haptic Effect plays at a time: a pulse or sound silences a continuous one until it ends. Mixing is ticket #6.
