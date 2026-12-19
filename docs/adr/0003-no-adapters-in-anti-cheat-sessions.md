# Game Adapters never run inside anti-cheat-protected sessions

No Game Adapter may read memory from, inject into, or hook a game while an anti-cheat system protects that session. An adapter must detect online or protected play and go quiet. This keeps users' accounts safe and keeps sense-4-pc distributable, at the cost of supporting only single-player or story modes in many games (GTA V: story mode only, with BattlEye disabled in the launcher). Telemetry APIs that a game officially offers are exempt, because they don't touch the game process.
