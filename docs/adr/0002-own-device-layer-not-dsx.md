# Own the DualSense device layer instead of depending on DSX

sense-4-pc talks to the controller directly (HID output reports for triggers, the controller's USB audio channels for haptics) rather than sending commands to DSX over UDP. Depending on DSX would require users to buy and run a third-party app, and would block a standalone Steam release. A DSX-compatible UDP input may be added later so that existing DSX game mods can drive sense-4-pc, but DSX is never a dependency.
