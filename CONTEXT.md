# sense-4-pc

Gives PC games that lack (or only partly have) DualSense support adaptive-trigger and HD-haptic feedback, one game at a time.

## Language

### Observing games

**Game Adapter**:
The per-game component that observes a running game and reports what is happening in it as Game Events. It knows nothing about how anything should feel.
_Avoid_: plugin, integration, mod

**Game Event**:
A normalized, game-agnostic fact about the game's current state or something that just happened in it (a weapon fired, wheel slip of 0.4).
_Avoid_: signal, message, telemetry packet

**Moment**:
A Game Event reporting that something just happened (a weapon fired, the player took damage). Delivered once.
_Avoid_: trigger (collides with the controller's triggers), action

**State**:
A Game Event reporting the current value of something that changes continuously (engine RPM, current weapon). Sent repeatedly; each one replaces the last.
_Avoid_: telemetry, status

### Producing feel

**Effect**:
A concrete controller output with a name: a Trigger Effect or a Haptic Effect. It belongs to one Profile, which can use it for several Game Events; editing it changes all of them.
_Avoid_: feedback, vibration, rumble, feel

**Trigger Effect**:
An Effect that sets how one trigger (L2 or R2) pushes back over its travel.

**Automatic**:
A Trigger Effect for automatic weapons. The trigger moves freely up to a hard point, then ticks at the weapon's fire rate for as long as it is held past it.
_Avoid_: machine, full auto, kick

**Haptic Effect**:
An Effect that plays a waveform in the left Grip, the right Grip or both. The waveform is either described by a few values or taken from a Sound.

**Grip**:
One of the controller's two handles, left or right, each with its own haptic actuator.
_Avoid_: motor, side

**Sound**:
An audio file the user has added to a User Profile for a Haptic Effect to play.
_Avoid_: clip, sample, upload

**Link**:
The connection in a Profile that makes a Game Event set off an Effect ("the Shotgun fired Link plays Shotgun boom").
_Avoid_: mapping, rule, binding

**Profile**:
User-editable data, one per game, that holds its Effects and the Links from Game Events to them. Profiles decide how a game feels; Game Adapters only decide what happened.
_Avoid_: config, preset, mapping file

**Built-in Profile**:
A Profile that ships with sense-4-pc and is read-only to users.
_Avoid_: default profile, stock profile

**User Profile**:
A Profile the user owns and can edit. It replaces the Built-in Profile for the same game.
_Avoid_: custom profile, override

### Testing

**Recording**:
A captured stream of Game Events from a real game session. It can be replayed through sense-4-pc without the game running.
_Avoid_: capture, replay file, log
