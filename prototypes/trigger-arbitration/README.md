# PROTOTYPE: trigger arbitration spike (ticket #1)

Throwaway. Nothing here ships. It exists to settle ADR 0005, and lives on the
`prototype/1-trigger-arbitration` branch, never on main. Linux first (ADR 0006):
GTA V Enhanced runs under Proton, the DualSense is on **USB**.

Three questions:

1. With Steam Input **off**, how often does GTA write the trigger fields? (`analyse_capture.py`)
2. With Steam Input **on**, do our trigger-only hidraw writes still change the resistance? Does GTA still write triggers? (`trigger_probe.py`, then `analyse_capture.py`)
3. Does the controller show up as a 4-channel audio device, and are channels 3–4 felt in the actuators, through PipeWire and through raw ALSA? (`haptic_test.py`)

All scripts are plain Python 3 with no dependencies. Run them from the repo root.

## The threshold for "rarely" (locked before measuring)

ADR 0005 says "if GTA writes rarely, re-assert on a timer". Decided on 2026-12-19, before any numbers:

- **Re-assert is viable** if, while shooting **and** while driving, trigger writes are event-driven: **≤ 2 writes/s, with a median gap ≥ 500 ms**.
- **Re-assert is ruled out** by a continuous stream: **≥ 10 writes/s**.
- Anything between the two counts as not rare: move on to the Steam Input option.

Under a continuous stream, a timer would fight GTA every frame and the triggers would twitch.

## Set up once

```sh
sudo apt install tshark            # gives dumpcap; answer "No" to "non-superusers capture" (usbmon needs its own access anyway)
sudo modprobe usbmon
lsusb | grep 054c                  # "Bus 001 ..." means the interface is usbmon1
sudo setfacl -m u:$USER:r /dev/usbmon1   # lets you capture without sudo; resets on reboot
```

hidraw access needs nothing extra: Steam's `/lib/udev/rules.d/60-steam-input.rules` already grants the logged-in user the DualSense's hidraw node.

GTA V Enhanced: story mode only, with BattlEye disabled in the launcher (ADR 0003). Borderless windowed, so you can alt-tab.

Each capture below is one command, with a fixed length (replace `usbmon1` if the bus differs):

```sh
dumpcap -i usbmon1 -a duration:60 -w off-shooting.pcapng
```

## Step 0: baseline (GTA closed)

1. `python3 prototypes/trigger-arbitration/trigger_probe.py`
2. Press `1`: both triggers should go fully stiff. Press `2`: stiff from halfway. Press `0`: released. `q` quits.

If this doesn't work, the probe is broken and step 2 means nothing. Stop and report.

## Step 1: haptic audio

```sh
python3 prototypes/trigger-arbitration/haptic_test.py info       # 4-channel playback? PipeWire profiles?
python3 prototypes/trigger-arbitration/haptic_test.py pipewire   # through PipeWire
python3 prototypes/trigger-arbitration/haptic_test.py alsa       # through raw ALSA (hw:CARD=Controller)
```

The pattern is: left actuator, pause, right actuator, pause, both swept 40→300 Hz, both pulsing. Channels 1–2 are silent, so any sound from the controller speaker means the mapping is wrong.

Already known (2026-12-19): ALSA offers 4 channels (FL FR RL RR, S16LE, 48 kHz), but the default PipeWire "HiFi" profiles expose only a **mono** speaker sink. `pipewire` switches the device to `pro-audio` for the test and restores the old profile afterwards. If `alsa` reports *Device or resource busy*, PipeWire holds the card: the script prints the `wpctl set-profile <id> 0` command to release it.

## Step 2: captures with Steam Input OFF

Steam > GTA V Enhanced > Properties > Controller > **Disable Steam Input**.

| file | what to do | length |
|---|---|---|
| `off-baseline.pcapng` | Steam open, GTA **not** running, controller untouched | 30 s |
| `off-idle.pcapng` | In story mode, stand still, no input | 30 s |
| `off-shooting.pcapng` | Switch weapons through the wheel, fire several classes | 60 s |
| `off-driving.pcapng` | Enter a vehicle, drive, accelerate and brake hard | 60 s |

```sh
python3 prototypes/trigger-arbitration/analyse_capture.py off-baseline.pcapng off-idle.pcapng off-shooting.pcapng off-driving.pcapng
```

The baseline shows what Steam and the kernel's `hid-playstation` driver write without GTA. A USB capture can't tell which process sent a report, so subtract the baseline.

If shooting and driving show **zero** trigger writes and the triggers feel normal in GTA, Proton probably isn't giving GTA the DualSense through hidraw (the game sees a generic pad, so it can't send trigger effects). Check that the triggers feel adaptive in GTA at all. If they don't, set the launch option `PROTON_ENABLE_HIDRAW=0x054C/0x0CE6 %command%` and capture again. Write down which way it was.

## Step 3: probe with Steam Input ON

Steam > GTA > Properties > Controller > **Enable Steam Input**. Start GTA in story mode.

1. Run the probe. hidraw has no exclusive open, so it should open fine. If it doesn't, write down the error.
2. Press `1` once (no hold), alt-tab back into GTA and pull the triggers. Stiff or not? Does it stay stiff while you play?
3. Back in the probe, press `h` (hold: re-sends every 100 ms), alt-tab into GTA and pull the triggers again.
4. Press `q` (this releases the triggers).

Steam may switch to its desktop controller configuration while the terminal has focus, so judge the feel inside GTA.

## Step 4: captures with Steam Input ON (probe not running)

Save `on-shooting.pcapng` and `on-driving.pcapng` (the same activities as step 2) and run the analyser on them. Trigger writes of ~0 mean GTA can't see the DualSense and has stopped writing triggers. Check the "distinct trigger effects" list too: Steam itself may write some, which would overwrite ours just like GTA.

## Verdict on re-assert (step 2)

Ruled out by the locked threshold: while shooting and driving GTA streams trigger writes at 50–60/s on average (~100/s in bursts, median gap 11 ms), far above the 10/s line. GTA re-sends the same effect at ~100 Hz while active and every 500 ms when idle, so a timer would fight it on every frame. Next option in ADR 0005: Steam Input on (steps 3 and 4).

GTA's effects use the newer Sony modes: 0x21 (zone resistance), 0x25 (weapon) and 0x26 (vibration). Most writes look very light (e.g. `0x21 [00 02 ...]`: one zone, lowest strength), which probably explains why the triggers feel adaptive but weak.

## Verdict on Steam Input (steps 3 and 4)

Chosen. With Steam Input on, GTA sees only Steam's virtual Xbox pad and sends no trigger writes. Ours reach the controller, and one write is enough: it holds until we change it. GTA shows Xbox button prompts.

The cost beyond glyphs and lightbar: GTA's classic rumble mutes the audio haptics while it plays. Not tried yet: turning vibration off in GTA or in Steam Input.

Also noted: `GTA5_Enhanced_BE.exe` (BattlEye) was running during this session. The probe only writes to the controller, but a Game Adapter must not run like that (ADR 0003).

## Results

| measurement | value |
|---|---|
| step 0: probe (Steam open, GTA closed) | open read+write OK; 1 / 2 / 0 all felt right, 2026-12-19 |
| 4-channel playback on ALSA | yes (FL FR RL RR), 2026-12-19 |
| PipeWire default profile | HiFi, mono sink only; pro-audio needed |
| ch 3–4 felt via PipeWire (pro-audio)? | yes: ch 3 = left grip, ch 4 = right grip, speaker silent (needs AUX0–3 mapping, no remix), 2026-12-19 |
| ch 3–4 felt via raw ALSA? | yes, same pattern (hw:CARD=Controller), 2026-12-19 |
| off-baseline trigger writes/s | 0: no output reports at all from Steam or the kernel (21 s) |
| off-idle trigger writes/s | 1.95/s, median gap 502 ms: a 2 Hz keep-alive of the same effect (16 s) |
| off-shooting trigger writes/s, median gap | 60.8/s, median gap 11 ms, bursts of ~100/s; only 2.1 changes/s (37 s) |
| off-driving trigger writes/s, median gap | 51.1/s, median gap 11 ms, ~85–100/s throughout the drive; 0.5 changes/s (44 s) |
| GTA reached DualSense via hidraw by default? | yes: triggers adaptive in GTA without launch options (but weak) |
| Steam on: probe open result | opens fine while Steam holds hidraw; GTA itself has no hidraw node open, 2026-12-23 |
| Steam on: single write changes resistance? stays? | yes, and it stayed stiff through ~20 s of shooting |
| Steam on: hold mode changes resistance? | yes, steady at 10 writes/s, no twitching |
| on-shooting / on-driving trigger writes/s | 0 / 0 (72 s and 170 s; no trigger writes at all, from GTA or Steam) |
| Steam on: classic rumble in GTA? | works; Steam sends it as report 0x02 with valid flag 0x02, under 1 report/s |
| Steam on: audio haptics (ch 3–4) while GTA rumbles? | muted during GTA's rumble, back by themselves afterwards |

Then ADR 0005 goes from `proposed` to `accepted`, with the option the decision rule selects and these numbers.
