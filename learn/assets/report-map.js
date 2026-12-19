/*
 * DualSense USB output report (report 0x02), byte by byte.
 * Shared data for lessons and reference sheets. Indexes are USB report indexes:
 * byte 0 is the report ID, the 47-byte common block is bytes 1..47.
 *
 * Sources:
 *   L = Linux hid-playstation.c (Sony Interactive Entertainment)
 *   S = SDL SDL_hidapi_ps5.c
 *   D = dualsensectl main.c
 *   N = Nielk1 TriggerEffectGenerator
 */
window.DS = window.DS || {};

DS.USB_REPORT_ID = 0x02;
DS.USB_LEN = 48; // what Windows HidP_GetCaps reports, and what SDL sends (1 + 47)

DS.groups = {
  header:   'Report header',
  flags:    'Valid flags',
  rumble:   'Rumble motors',
  audio:    'Audio and power',
  trigR:    'Right trigger (R2)',
  trigL:    'Left trigger (L2)',
  leds:     'LEDs and lightbar',
  reserved: 'Unknown / reserved',
};

// [first, last, group, name, note, sources]
const F = [
  [0, 0, 'header', 'report_id', '0x02 on USB. Bluetooth uses 0x31 with a different header.', 'L S'],
  [1, 1, 'flags', 'valid_flag0', 'Bit set = "apply this field": rumble, triggers, audio volumes.', 'L D'],
  [2, 2, 'flags', 'valid_flag1', 'Bit set = "apply this field": mic LED, power save, lightbar, player LEDs.', 'L'],
  [3, 3, 'rumble', 'motor_right', 'Rumble-emulation strength, right side (0x00-0xFF).', 'L S'],
  [4, 4, 'rumble', 'motor_left', 'Rumble-emulation strength, left side (0x00-0xFF).', 'L S'],
  [5, 5, 'audio', 'headphone_volume', '0x00-0x7F.', 'L'],
  [6, 6, 'audio', 'speaker_volume', '0x00-0xFF.', 'L'],
  [7, 7, 'audio', 'mic_volume', '0x00-0x40.', 'L'],
  [8, 8, 'audio', 'audio_control', 'Output path select (headphones / speaker).', 'L'],
  [9, 9, 'leds', 'mute_button_led', '0 off, 1 solid, 2 pulse (SDL comment).', 'L S'],
  [10, 10, 'audio', 'power_save_control', 'Bit 4 mutes the microphone.', 'L'],
  [11, 11, 'trigR', 'right trigger: mode', 'Effect mode byte, e.g. 0x05 Off, 0x21 Feedback.', 'S D N'],
  [12, 21, 'trigR', 'right trigger: param[0..9]', 'Ten parameter bytes. Meaning depends on the mode.', 'S D N'],
  [22, 22, 'trigL', 'left trigger: mode', 'Effect mode byte, same encoding as the right trigger.', 'S D N'],
  [23, 32, 'trigL', 'left trigger: param[0..9]', 'Ten parameter bytes. Meaning depends on the mode.', 'S D N'],
  [33, 37, 'reserved', 'unknown', 'Not named by any source read so far.', 'S'],
  [38, 38, 'audio', 'audio_control2', 'Speaker preamp gain.', 'L'],
  [39, 39, 'flags', 'valid_flag2', 'Bit 1 lightbar setup, bit 2 rumble v2.', 'L S'],
  [40, 41, 'reserved', 'reserved', '', 'L'],
  [42, 42, 'leds', 'lightbar_setup', 'Bit 1 = fade the lightbar out (LIGHT_OUT).', 'L'],
  [43, 43, 'leds', 'led_brightness', '', 'L'],
  [44, 44, 'leds', 'player_leds', '0x1F = all five; 0x20 = change instantly, no fade (SDL comment).', 'L S'],
  [45, 45, 'leds', 'lightbar_red', '', 'L S'],
  [46, 46, 'leds', 'lightbar_green', '', 'L S'],
  [47, 47, 'leds', 'lightbar_blue', '', 'L S'],
];

DS.fields = F.map(([first, last, group, name, note, src]) => ({ first, last, group, name, note, src }));

DS.fieldAt = function (i) {
  return DS.fields.find(f => i >= f.first && i <= f.last) || null;
};

// Bit meanings for the three valid-flag bytes. null = not named in any source.
DS.flagBits = {
  1: { label: 'valid_flag0', bits: [
    'compatible vibration (rumble v1)', 'haptics select', 'right trigger', 'left trigger',
    null, 'speaker volume', 'mic volume', 'audio control' ] },
  2: { label: 'valid_flag1', bits: [
    'mic mute LED', 'power save control', 'lightbar colour', 'release LEDs',
    'player LEDs', null, null, 'audio control 2' ] },
  39: { label: 'valid_flag2', bits: [
    null, 'lightbar setup', 'compatible vibration 2 (rumble v2)', null, null, null, null, null ] },
};

// Trigger effect mode bytes (first byte of each 11-byte trigger block).
DS.triggerModes = [
  { mode: 0x05, name: 'Off', official: true, params: 'all zero; returns the trigger to neutral', src: 'D N' },
  { mode: 0x21, name: 'Feedback', official: true, params: 'bytes 1-2 active-zone bitmask, bytes 3-6 packed 3-bit strengths', src: 'D N' },
  { mode: 0x25, name: 'Weapon', official: true, params: 'start/end zones and strength', src: 'D N' },
  { mode: 0x26, name: 'Vibration', official: true, params: 'zones, amplitudes and frequency', src: 'D N' },
  { mode: 0x01, name: 'Simple_Feedback', official: false, params: 'byte 1 start position, byte 2 strength (raw)', src: 'N' },
];

DS.hex = b => b.toString(16).toUpperCase().padStart(2, '0');
