# Game Adapters talk to the core through shared typed contracts, sent as JSON over localhost UDP

Native Game Adapters such as the GTA V C++ adapter can't reference the managed Contracts library. They follow the same JSON wire format. The Contracts tests decode packets produced by the native reporter with `GameEventCodec` to catch differences.

Game Events are defined once, as C# records in a shared `Sense4Pc.Contracts` library that both the core and every C# Game Adapter reference. On the wire they travel as JSON with a `schemaVersion` field, sent fire-and-forget over UDP on localhost, so a crashed or missing core never stalls the game. We chose JSON over MessagePack because it stays readable in packet captures and size doesn't matter at these rates. This contract sits between Game Adapters and the core only. How the core reaches the controller (USB now, Bluetooth later) is a separate layer and doesn't affect it.
