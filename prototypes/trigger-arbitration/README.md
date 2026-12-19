# PROTOTYPE: trigger arbitration spike (ticket #1)

Throwaway. Nothing here ships. It exists to settle ADR 0005, and lives on the
`prototype/1-trigger-arbitration` branch, never on main.

Two questions:

1. With Steam Input **off**, how often does GTA V Enhanced write the trigger fields? (`analyse_capture.py`)
2. With Steam Input **on**, do our trigger-only HID writes still reach the controller? Does GTA still write triggers? (`trigger_probe.py`, then `analyse_capture.py`)

Both scripts are plain Python 3 with no dependencies. The DualSense must be on **USB**.

## Set up once

- Install **USBPcap**. Re-run the Wireshark installer and tick "Install USBPcap", then reboot.
- In Wireshark, find which `USBPcapN` interface the DualSense is on: start a capture on each one and press a button. The one that floods with packets is it.
- GTA V Enhanced: story mode only, with BattlEye disabled in the launcher (ADR 0003).

## Before you look at any numbers: define "rarely"

ADR 0005 says "if GTA writes rarely, re-assert on a timer", but it gives no threshold. Fix one now, so the numbers can't bend it. Suggested rule: **re-assert is viable if, while shooting and driving, trigger writes are event-driven (≤ ~2/s, with a median gap ≥ 500 ms) rather than a continuous stream (≥ ~10/s).** Under a continuous stream, a timer would fight GTA every frame and the triggers would twitch, which ticket #9 forbids.

## Step 0: baseline (Steam closed, GTA closed)

1. `python prototypes/trigger-arbitration/trigger_probe.py`
2. Press `1`: both triggers should go fully stiff. Press `2`: stiff from halfway. Press `0`: released.

If this doesn't work, the probe is broken, and step 3 means nothing. Stop and report.

## Step 1: captures with Steam Input OFF

Steam > GTA V Enhanced > Properties > Controller > **Disable Steam Input**. Then, in Wireshark on the DualSense's `USBPcapN`, save one capture per activity (File > Save As, pcapng):

| file | what to do | length |
|---|---|---|
| `off-baseline.pcapng` | Steam open, GTA **not** running, controller untouched | 30 s |
| `off-idle.pcapng` | In story mode, stand still, no input | 30 s |
| `off-shooting.pcapng` | Switch weapons through the wheel, fire several classes | 60 s |
| `off-driving.pcapng` | Enter a vehicle, drive, accelerate and brake hard | 60 s |

Then run:

```
python prototypes/trigger-arbitration/analyse_capture.py off-baseline.pcapng off-idle.pcapng off-shooting.pcapng off-driving.pcapng
```

The baseline shows what Steam or Windows writes without GTA. A USB capture can't tell which process sent a report, so subtract the baseline.

## Step 2: probe with Steam Input ON

Steam > GTA > Properties > Controller > **Enable Steam Input**. Start GTA in story mode, in borderless windowed mode so you can alt-tab.

1. Run the probe. Note what it prints when it opens the device. **An open FAILED with SHARING_VIOLATION or ACCESS_DENIED is itself the answer: Steam blocks us.**
2. Press `1` once (no hold), alt-tab back into GTA, and pull the triggers. Stiff or not? Does it stay stiff while you play?
3. Back in the probe, press `h` (hold: re-sends every 100 ms), alt-tab into GTA, and pull the triggers again.
4. Press `q` (this releases the triggers).

Check focus in both directions. Steam may switch to its desktop controller configuration while the terminal has focus, so judge the feel inside GTA.

## Step 3: captures with Steam Input ON (probe not running)

Save `on-shooting.pcapng` and `on-driving.pcapng` (the same activities as step 1), and run the analyser on them. If trigger writes are ~0, GTA can't see the DualSense and stops writing triggers. Check the "distinct trigger effects" list too: Steam itself may write some.

## Results (fill in)

| measurement | value |
|---|---|
| off-baseline trigger writes/s | |
| off-idle trigger writes/s | |
| off-shooting trigger writes/s, median gap | |
| off-driving trigger writes/s, median gap | |
| Steam on: probe open result | |
| Steam on: single write changes resistance? stays? | |
| Steam on: hold mode changes resistance? | |
| on-shooting / on-driving trigger writes/s | |

Then ADR 0005 goes from `proposed` to `accepted`, with the option the decision rule selects and these numbers.
