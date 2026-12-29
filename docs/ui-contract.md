# UI contract: what the backend gives the UI

The UI and the backend run in one process: the UI is Avalonia, inside `src/Sense4Pc.App` (ADR 0006).
There is no HTTP API. The "endpoints" are the C# members below. The only network endpoint, UDP
`127.0.0.1:49650`, is for Game Adapters (ADR 0004); the UI never uses it.

Build the UI against this file. If the UI needs something that isn't here, add it to
[Not provided](#not-provided) instead of inventing a member. A backend change that alters anything
here updates this file in the same commit.

Each section says where the code is: **on main**, or the pull request it is waiting in.

## Rules for every member

- Events are raised on background threads. Post to `Dispatcher.UIThread` before touching a control.
- Events carry only the new value and are not replayed to late subscribers. Subscribe first, then read
  the current value.
- Error texts are English sentences meant for the user. There are no error codes. Show the text; don't
  parse it.

## Controller: `IController` (on main)

Created by `Composition.CreateController()`, which throws `PlatformNotSupportedException` on anything but Linux.

| Member | Type | Meaning |
|---|---|---|
| `IsConnected` | `bool` | A DualSense is open for reading and writing. |
| `ConnectionChanged` | `event Action<bool>` | `IsConnected` changed. |
| `Status` | `string` | Sentence describing the connection. Always set. |
| `StatusChanged` | `event Action<string>` | `Status` changed. |

The controller is looked for every second, so every case below recovers without user action in the App
once its cause is fixed.

| Case | `IsConnected` | `Status` |
|---|---|---|
| Starting up | `false` | `Looking for a USB DualSense…` |
| Connected | `true` | `Connected: DualSense over USB (/dev/hidraw1)` |
| None plugged in | `false` | `No USB DualSense found. Plug one in with a USB cable.` |
| No permission | `false` | `Found a DualSense at /dev/hidraw1 but can't open it. Install the udev rule (docs/install/linux.md) and replug.` |
| Can't open, other reason | `false` | `Found a DualSense at /dev/hidraw1 but can't open it: <OS error>` |
| Unplugged | `false` | `Controller unplugged; looking for a USB DualSense…` |
| A read or write failed | `false` | `Controller stopped responding; looking for it again…` |
| The search itself failed | unchanged | `Error looking for the controller: <OS error>` |

"Unplugged" and "A read or write failed" last about a second, then become "Connected" or "None plugged in".

`IController` also has `SetTrigger` and `SetLightbar(LightbarColor)`. The Engine calls these methods.

### Trigger positions (PR #42)

| Member on `IController` | Type | Meaning |
|---|---|---|
| `Positions` | `TriggerPositions?` | Last USB sample, or null before the first report and after disconnect. |
| `PositionsChanged` | `event Action<TriggerPositions?>` | First sample, a change on either trigger, or null when the sample is lost. |

`TriggerPositions.Left` (L2) and `Right` (R2) are bytes from 0 (released) to 255 (fully pulled).
Both come from the same report. Reading is shared with the game and Steam Input. A connected
controller can briefly have no sample. Treat null as unavailable. Updates can come hundreds
of times a second. Read `Positions` on the UI refresh timer rather than posting every change.

## Haptics: `IHapticOutput` (on main)

Created by `Composition.CreateHapticOutput()`, which throws `PlatformNotSupportedException` on anything but Linux.

| Member | Type | Meaning |
|---|---|---|
| `Status` | `string` | Sentence describing the haptic output. Always set. |
| `StatusChanged` | `event Action<string>` | `Status` changed. |
| `Exclusive` | `bool`, settable | Takes the controller's audio device for sense-4-pc alone: lower latency, but its speaker and headset jack go silent. Can be set at any time; the switch takes up to a few seconds. |

The output reopens by itself about every half second until it works, so every case below recovers once its
cause is fixed. It is separate from `IController`: triggers can work while haptics don't, and the other way round.

| Case | `Status` |
|---|---|
| Starting up | `Looking for a USB DualSense…` |
| Reconnecting | `Reconnecting the DualSense audio device…` |
| Output disposed | `Haptics stopped.` |
| Working, shared | `Haptics on (shared, PipeWire)` |
| Working, exclusive | `Haptics on (exclusive, ALSA)` |
| None plugged in | `No USB DualSense audio device found.` |
| Exclusive, but the device is in use | `Haptics unavailable: another program is using the controller's audio. Waiting for it to be free…` |
| The audio profile changed, e.g. headphones plugged in | `Haptics unavailable: the controller's audio profile changed. Reconnecting…` |
| The device didn't start | `Haptics unavailable: the controller's audio device didn't start. Trying again…` |
| Any other failure, e.g. PipeWire not running | `Haptics unavailable: <OS or PipeWire error>` |

`IHapticOutput` also has `Start`. That is the Engine's; the UI doesn't call it.

### Saved setting: `Settings`

`Settings.Load()` returns the saved settings, or the defaults if there is no file. `Save()` writes them to
`~/.config/sense-4-pc/settings.json`. The only field is `ExclusiveHaptics` (`bool`, default `false`). `Load` can throw
`IOException`, `UnauthorizedAccessException` or `JsonException`; `Save` can throw the first two.

## Live Game Events: `GameEventReceiver` (on main)

| Member | Type | Meaning |
|---|---|---|
| `GameEventReceiver.Start()` | returns a receiver | Starts listening. Throws `SocketException` if the port is taken. |
| `Port` | `int` | The port it listens on (49650). |
| `Received` | `event Action<GameEvent>` | A Game Event arrived. |
| `Rejected` | `event Action<string>` | A packet was dropped; the text says why. |
| `HandlerFailed` | `event Action<Exception>` | Handling a Game Event failed. Listening continues. |

States repeat many times a second even when nothing changes, so don't add a row or animate for every one. Redrawing
that often also makes garbage collector pauses that break up the haptics.
`new RepeatFilter(TimeProvider.System).IsNews(gameEvent)` returns `false` for repeats. Use one filter per stream
and call it once per Game Event on a single thread. After two seconds of silence, the next State is news again.
There is no timestamp on a Game Event; the UI stamps it on arrival.

### Game Event types

| Type | Kind | Fields |
|---|---|---|
| `EquippedWeapon` | State | `WeaponClass`: `None`, `Melee`, `Pistol`, `Rifle`, `Shotgun`, `Heavy` |
| `WeaponFired` | Moment | `WeaponClass`, as above. One per shot. |
| `PlayerOnFoot` | State | None. Replaces `PlayerInVehicle`. |
| `PlayerInVehicle` | State | None. Replaces `PlayerOnFoot`. Driver or passenger. |
| `VehicleTelemetry` | State | `Rpm`: engine speed, 0 to 1. Changes with nearly every packet. |
| `WantedLevel` | State | `Stars`: integer from 0 to 5. The wire name is `wantedLevel`. |

The Engine remembers `EquippedWeapon` in vehicles and releases its triggers on entry. Weapon reports
in a vehicle leave pedal Effects alone. On foot, a weapon trigger releases after 500 ms of silence.

`GameEventCodec.Encode(gameEvent)` gives the JSON, e.g.
`{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"pistol"}`. More types will be added, so show an
unknown one generically instead of failing.

### Errors

| Case | How it arrives | Text |
|---|---|---|
| Port already in use | `SocketException` from `Start()`. The App keeps running but receives nothing until restarted. | OS error, e.g. `Address already in use` |
| Not JSON | `Rejected` | `Not valid JSON: <detail>` |
| Not a JSON object | `Rejected` | `Packet must be a JSON object.` |
| No version | `Rejected` | `Missing numeric schemaVersion.` |
| Other version | `Rejected` | `Unsupported schemaVersion 2 (expected 1).` |
| No type | `Rejected` | `Missing string type.` |
| Unknown type | `Rejected` | `Unknown Game Event type 'teleported'.` |
| Bad fields | `Rejected` | `Invalid equippedWeapon payload: <detail>` |

A few less likely decoder failures also arrive through `Rejected` with their own text.

## Recordings: `RecordingSession` (on main)

Call these from the UI thread.

| Member | Type | Meaning |
|---|---|---|
| `Folder` | `static string` | Where Recordings are saved: `~/.local/share/sense4pc/recordings`. May not exist yet. |
| `IsRecording` | `bool` | Incoming Game Events are being saved. |
| `IsReplaying` | `bool` | A Recording is loading or replaying. |
| `Changed` | `event Action` | One of the two flags changed. |
| `StartRecording()` | `void` | Starts a new file, `yyyy-MM-dd_HH-mm-ss-fff.jsonl`. Ignored if already recording. |
| `StopRecording()` | `void` | Ignored if not recording. |
| `ReplayAsync(path)` | `Task` | Completes when the replay ends, is stopped or fails. Never throws for a bad file. Ignored if already replaying. |
| `StopReplay()` | `void` | Stops playback. Weapon triggers and the light bar clear after 500 ms without their State. Other trigger Effects hold until the next State. |

- Recording and replaying can run at the same time.
- During a replay, live Game Events still arrive through `Received` but don't reach the controller.

`Recording.Load(path)` reads a file without playing it. `Events` is a list of `RecordedGameEvent`: `At`
(`TimeSpan` from the first event) and `GameEvent`. The last `At` is the length; the list can be empty. It reads
the whole file, so call it off the UI thread.

### Errors

`RecordingSession` reports outcomes only as text, through the `Action<string> log` passed to its constructor.

| Case | Text |
|---|---|
| Can't start recording | `✗ can't start recording: <OS error>` |
| Disk error while recording | `✗ recording stopped: <OS error>` |
| Error closing the file | `✗ error closing the Recording: <OS error>` |
| Replay refused | `✗ can't replay <file name>: <reason>` |

The reason for a refused replay is one of these. `Recording.Load` throws `InvalidDataException` with the same
text, or an `IOException` / `UnauthorizedAccessException` if the file can't be read.

- `This file is not a Recording.`
- `This Recording uses Game Event schema version 2, but this version of sense-4-pc only understands version 1.`
- `Line 14 of this Recording is damaged: <detail>`

The same log also carries normal progress: `● recording to <path>`, `■ recording stopped`,
`▶ replaying 3 Game Events from <file name>`, `▶ <Game Event JSON>` (`VehicleTelemetry` at most once a second), `■ replay finished`, `■ replay stopped`.
The live and replay logs skip repeated States. Recordings include every received Game Event.
At startup the App warns when Steam Input is explicitly disabled for GTA V Enhanced. For a default override,
the log prompts the user to check the Steam setting.

## Profiles: `ProfileStore` (on main)

One per game. The App creates it with `new ProfileStore(ProfileStore.DefaultFolder, "gta-v-enhanced")`, the only
game so far. The constructor loads the Profile and never throws for problems with the user's files.

| Member | Type | Meaning |
|---|---|---|
| `DefaultFolder` | `static string` | `~/.config/sense-4-pc/profiles`. |
| `UserProfilePath` | `string` | The User Profile's file, `<folder>/<game>.json`. May not exist. |
| `Current` | `ProfileStatus` | See below. |
| `Start()` | `void` | Starts looking for changes. The App calls it once, after everything has subscribed to `Changed`. |
| `Changed` | `event Action<ProfileStatus>` | The User Profile was saved, fixed, broken or deleted, or a Sound changed. Within a second of the save. |
| `Customize()` | returns `UserProfilePath` | Copies the Built-in Profile there, plus `profile.schema.json` for editors. Never overwrites an existing User Profile. Throws `IOException` or `UnauthorizedAccessException`. `Changed` follows. |

`ProfileStatus` has `Profile` (the one in use; `Profile.Game` is its game ID), `IsBuiltIn` and `Errors`:

| Case | `IsBuiltIn` | `Errors` |
|---|---|---|
| No User Profile | `true` | empty |
| User Profile in use | `false` | empty |
| User Profile broken when the App started | `true` | not empty |
| User Profile broken by a later save | as before the save | not empty; the last working Profile stays in use |

To go back to the Built-in Profile, delete `UserProfilePath`; `Changed` follows.

`Profile.Parse(json, folder)` checks a Profile without using it. It returns all mistakes of one kind at once: first wrong
settings, names and ranges; when those are fixed, names that don't exist and Sounds that can't be used. `ProfileSchema.Json` is
the JSON Schema, with the allowed range of every setting. The format is described in [profiles.md](profiles.md).

### Errors

Each is one line, `<place>: <what is wrong>`, in English:

- `effects.pistol-trigger.strength: 12 should be at most 8`
- `effects.pistol-trigger.strenght: not a known setting here`
- `effects.pistol-trigger: missing strength`
- `links[2].when.weaponClass: must be one of none, melee, pistol, rifle, shotgun, heavy`
- `links[2].haptic: there is no Effect named 'pistol-shto'`
- `effects.boom: can't use 'boom.wav': no such file`
- `Profile: not valid JSON (line 12): <detail>`
- `can't use the Profile folder <path>: <OS error>`

## Profile editing (issue #23)

Use the same `ProfileStore` instance as the running engine. All editing calls are synchronous.
Keep one draft per editor and call its methods serially.

- `store.Game` returns a `ProfileGame` with `Id`, `DisplayName`, `IsBuiltIn` and nullable
  `LastChangedUtc` (user file modification time, including a broken file, or null for the Built-in).
  Here `IsBuiltIn` means there is no User Profile on disk. Use `Current` for the active Profile.
  Create a store for each ID in `ProfileStore.SupportedGames` (a list of strings).
- `store.OpenDraft()` returns a `ProfileDraft` from the latest valid file, falling back to
  the active Profile if the file is broken. Reopen to revert.
  `IsDirty` tracks edits since opening or saving. Check `HasConflict` on `Changed` and before
  discarding edits. It compares the actual file contents with the draft's base, including creation
  and deletion. An unreadable file or a broken Profile also blocks saving.
- `draft.Effects` lists `DraftEffect` with `Name`, `Type`, `Values` (a detached `JsonObject`
  of settings without type) and `Editable`. Continuous Effects and their haptic assignments
  are read-only. Omitted grips mean both, omitted volume means 1.
- `ProfileCatalog.Settings` maps type to setting name to `SettingRange` with nullable
  `Minimum`, `Maximum`, `Whole`, `Choices`, `Optional` and nullable `Step` (60 for Automatic RPM). Bounds are inclusive for fixed
  values. Weapon and Automatic end must exceed start. See the schema for field mappings.
  For Automatic, the **Ticks start** control edits `end`, which sets where ticking begins.
  Ticks start above `end + 8` and stop at or below `end`. `tickStart` only positions the
  vibration in tick mode and must be between 1 and `end` inclusive.
- `ProfileCatalog.Events` lists `LinkEvent` with `On` (wire name), nullable `Weapon`
  (wire value), `DisplayName` (e.g. Shotgun fired), `Group` (Weapons, Vehicles or Other)
  and `IsMoment`. A null weapon matches all classes. Use triggers for States and haptics
  for Moments. Existing continuous haptics use States.
- `draft.Links` lists ordered `DraftLink` rows with `On`, `Weapon`, `LeftTrigger`,
  `RightTrigger`, `Haptic` and `Lightbar`. Each output is a nullable Effect name. Haptic parts come
  from the Effect's grips. The first matching row wins. Use one row per condition and
  put specific rows before catch-all rows.
- Use `AddEffect(name, type, values)`, `ChangeEffect(name, type, values)`,
  `CopyEffect(name, newName)`, `RenameEffect(name, newName)` and `DeleteEffect(name)`.
  Rename updates references. Delete clears references and removes rows left empty.
  Use `AddLink(link)`, `ChangeLink(index, link)` and `RemoveLink(index)` with zero-based
  indices from the current list. Refresh the lists after edits.
- Edits return a nullable error string. Null means success. Invalid indices, duplicate names
  or conditions, absent Effects, empty Links and changes to locked assignments return an error
  and leave the draft intact. Range and compatibility checks run on Save.
- `draft.Save()` and `draft.ResetToBuiltIn()` return a list of errors. An empty list means
  success. Save validates the whole Profile, atomically replaces the file and clears dirty
  state. Reset discards edits, removes the User Profile and its referenced WAVs inside the
  folder, and restores the Built-in in the same draft. Both use the normal store reload.
- On a conflict, keep the draft and offer to reopen the file. On validation or write failure,
  show the errors and keep the draft. The previous Profile file stays intact. Reset reports
  cleanup errors separately if the Profile was removed but a Sound could not be deleted.
  Only referenced WAV files are removed. A Sound behind a symlinked subfolder is left in place.
  A broken file that differs from the last working Profile must be fixed externally first.
  The store checks the file again before replacing it. External editors can still race the final rename.


## Feel it and Link activity (on main)

Use the same `EffectEngine` as the live game and Recording session. Preview takes concrete
Effects from `Sense4Pc.Device`. It works without a game, a Link or a saved Profile.
The preview methods return `string?` with null for success and a user-facing reason on failure.

- `engine.TryHaptic(effect)` plays a `HapticEffect.Pulse` or `HapticEffect.Sound` once with its
  chosen Grips. A later Moment or preview can replace it. Continuous Effects return an error.
  If audio is unavailable the error is the current `IHapticOutput.Status`.
- `engine.TryTrigger(trigger, effect)` holds a `TriggerEffect` on `Trigger.Left` or `Trigger.Right`.
  A `TriggerEffect.Automatic` switches with finger movement during preview.
  Call again to update it immediately. The game keeps updating the remembered Effect on that
  trigger. `engine.StopTryingTrigger(trigger)` restores the latest game Effect or `TriggerEffect.Off`.
  Stop is safe to repeat. Stop each preview when leaving the editor.
- A disconnected controller returns `IController.Status` for either preview. A disconnect
  ends trigger previews. A failed preview leaves the game Effects alone.
- `IHapticOutput.IsAvailable` is a boolean indicating that the audio stream is ready. Read it
  on `StatusChanged` and when opening the editor.
- `engine.LinkActivated` is an `event Action<LinkActivity>`. It carries `GameEvent`, the
  matched `Link` (a `DraftLink` from the active Profile), and nullable `Grips` for the haptic
  output. Use the Link's trigger names and Grips to light the parts. This reports Engine
  decisions, including during replay. Preview, unmatched events and reconnect writes
  produce no activity. Each matching Moment is reported. Repeated States for the same
  Link are coalesced, including changing RPM. A different Link, a release or a Profile
  switch lets the next activation through. Callbacks run on the event's thread.


## Not provided

Don't fake these in shipped UI. Tickets are named where one exists.

| The UI can't know | Ticket |
|---|---|
| Which game is running, or whether a Game Adapter is connected. Silence and "no game" look the same. | none |
| Which trigger Effect is on the controller now | none |
| Which kind of controller problem it is, other than by the `Status` text | none |
| Retrying the UDP port without restarting the App | none |
| Controller battery, model name, or Bluetooth | none |
| List, rename or delete Recordings; the UI can only read the files in `Folder` | none |
| Path of the Recording being made, or replay progress, other than from the log text | none |
| Which haptic Effect is playing | none |
| Other Game Events: damage, speed, throttle, brake | #8, #10 |
