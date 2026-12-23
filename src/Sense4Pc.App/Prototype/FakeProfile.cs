namespace Sense4Pc.App.Prototype;

// PROTOTYPE. An in-memory stand-in for Profiles (#5), with the ranges of the real Effect models.

internal enum FakeState { Ready, BuiltInProfile, Loading, Empty, NoController, NoPermission, PortInUse, HapticsUnavailable, InvalidProfile, SaveFailed }

internal enum Kind { Haptic, Resistance, WeaponClick }

internal enum Part { R2, L2, Grips, Buttons }

internal sealed class FakeEffect
{
    public required string Name { get; set; }
    public Kind Kind { get; set; }

    // HapticEffect (issue-3-haptic-effects)
    public double Hertz { get; set; } = 120;
    public double Amplitude { get; set; } = .8;
    public double AttackMs { get; set; } = 2;
    public double ReleaseMs { get; set; } = 40;
    public double DurationMs { get; set; } = 80;

    // TriggerEffect (main)
    public Part Trigger { get; set; } = Part.R2;
    public int Start { get; set; } = 3;
    public int End { get; set; } = 6;
    public int Strength { get; set; } = 5;

    public bool IsHaptic => Kind == Kind.Haptic;
    public string Summary => Kind switch
    {
        Kind.Haptic => $"Haptic, {Hertz:0} Hz for {DurationMs:0} ms",
        Kind.Resistance => $"{Trigger} resistance, strength {Strength} of 8",
        _ => $"{Trigger} gun click, strength {Strength} of 8",
    };

    public FakeEffect Copy(string name) { var copy = (FakeEffect)MemberwiseClone(); copy.Name = name; return copy; }
}

/// <summary>Something that can set an Effect off. A lasting source holds a trigger Effect; a one-off one plays a haptic.</summary>
internal sealed record FakeSource(string Name, bool Lasting, bool IsInput = false, Part Part = Part.Grips)
{
    public override string ToString() => IsInput ? $"{Name} (controller)" : $"{Name} (game)";
}

internal sealed class FakeLink { public required FakeSource Source { get; set; } public required FakeEffect Effect { get; set; } }

/// <summary>Everything a layout shows, plus what is selected in it.</summary>
internal sealed class Session
{
    public static readonly FakeSource[] Sources =
    [
        new("Pistol equipped", true), new("Rifle equipped", true), new("Shotgun equipped", true),
        new("Pistol fired", false), new("Rifle fired", false), new("Shotgun fired", false),
        new("R2 pulled", false, true, Part.R2), new("L2 pulled", false, true, Part.L2),
        new("Cross pressed", false, true, Part.Buttons), new("Triangle pressed", false, true, Part.Buttons),
    ];

    public Session(FakeState state)
    {
        State = state;
        Reset();
    }

    public FakeState State { get; }
    public string Game => "GTA V";
    public bool Connected => State is not (FakeState.Loading or FakeState.NoController or FakeState.NoPermission);
    public bool ReadOnly => State == FakeState.BuiltInProfile && !Customized;
    public bool Customized { get; private set; }
    public List<FakeEffect> Effects { get; } = [];
    public List<FakeLink> Links { get; } = [];
    public FakeEffect? Effect { get; set; }
    public FakeLink? Link { get; set; }
    public Part Part { get; set; } = Part.R2;
    public bool Dirty { get; private set; }
    public string? SaveError { get; private set; }
    public string? Message { get; set; }
    public bool ExclusiveHaptics { get; set; }
    public double HapticStrength { get; set; } = 100;
    public double TriggerStrength { get; set; } = 100;

    /// <summary>A value changed in place; the layout doesn't need rebuilding.</summary>
    public Action? Touched { get; set; }

    /// <summary>The layout has to be rebuilt.</summary>
    public Action Refresh { get; set; } = () => { };

    public string Live => State switch
    {
        FakeState.PortInUse => "Not listening for the game",
        FakeState.Empty or FakeState.NoController or FakeState.NoPermission or FakeState.Loading => "Nothing received from the game yet",
        _ => "Game sending: rifle equipped",
    };

    public string ControllerStatus => State switch
    {
        FakeState.Loading => "Looking for a USB DualSense…",
        FakeState.NoController => "No USB DualSense found. Plug one in with a USB cable.",
        FakeState.NoPermission => "Found a DualSense at /dev/hidraw1 but can't open it. Install the udev rule (docs/install/linux.md) and replug.",
        _ => "Connected: DualSense over USB (/dev/hidraw1)",
    };

    public string? Problem => State switch
    {
        FakeState.NoController or FakeState.NoPermission => $"{ControllerStatus} You can still edit; you'll feel it once it's connected.",
        FakeState.PortInUse => "Can't listen on 127.0.0.1:49650: Address already in use. Is sense-4-pc already running?",
        FakeState.HapticsUnavailable => "Haptics unavailable: the controller's audio device didn't start. Trying again… Triggers still work.",
        FakeState.InvalidProfile => "Your GTA V Profile was changed outside the App and has an error, so the last working version is in use. Line 14: frequency must be a number.",
        _ => null,
    };

    public IEnumerable<FakeSource> SourcesFor(FakeEffect effect) => Sources.Where(s => s.Lasting != effect.IsHaptic);
    public IEnumerable<FakeEffect> EffectsFor(FakeSource source) => Effects.Where(e => e.IsHaptic != source.Lasting);
    public IEnumerable<FakeLink> LinksAt(Part part) => Links.Where(l => (l.Effect.IsHaptic ? Part.Grips : l.Effect.Trigger) == part || (l.Source.IsInput && l.Source.Part == part));

    public void Touch() { Dirty = true; SaveError = null; Touched?.Invoke(); }

    public void Change(Action change) { change(); Dirty = true; SaveError = null; Message = null; Refresh(); }

    public void Save()
    {
        if (State == FakeState.SaveFailed) SaveError = "Couldn't save: No space left on device. Your changes are still here.";
        else Dirty = false;
        Refresh();
    }

    public void Revert() { Reset(); Refresh(); }

    public void Customize() { Customized = true; Message = "This is now your own copy of the Built-in Profile."; Refresh(); }

    public FakeEffect NewEffect(Kind kind)
    {
        var effect = new FakeEffect { Name = kind == Kind.Haptic ? "New haptic" : "New trigger feel", Kind = kind };
        Effects.Add(effect);
        return Effect = effect;
    }

    public void Delete(FakeEffect effect)
    {
        Effects.Remove(effect);
        Links.RemoveAll(l => l.Effect == effect);
        if (Effect == effect) Effect = Effects.FirstOrDefault();
        if (Link?.Effect == effect) Link = null;
    }

    private void Reset()
    {
        (Dirty, SaveError, Message, Link, Effect) = (State == FakeState.SaveFailed, null, null, null, null);
        if (State == FakeState.SaveFailed) SaveError = "Couldn't save: No space left on device. Your changes are still here.";
        Effects.Clear();
        Links.Clear();
        if (State is FakeState.Empty or FakeState.Loading)
            return;
        FakeEffect pistolClick = new() { Name = "Pistol click", Kind = Kind.WeaponClick, Start = 4, End = 6, Strength = 6 },
            rifleWeight = new() { Name = "Rifle weight", Kind = Kind.Resistance, Start = 3, Strength = 4 },
            shotgunWeight = new() { Name = "Shotgun weight", Kind = Kind.Resistance, Start = 2, Strength = 7 },
            pistolCrack = new() { Name = "Pistol crack", Hertz = 160, Amplitude = .8, ReleaseMs = 40, DurationMs = 60 },
            rifleTick = new() { Name = "Rifle tick", Hertz = 130, Amplitude = .9, ReleaseMs = 30, DurationMs = 50 },
            shotgunBoom = new() { Name = "Shotgun boom", Hertz = 70, Amplitude = 1, ReleaseMs = 100, DurationMs = 140 },
            softTap = new() { Name = "Soft tap", Hertz = 220, Amplitude = .3, ReleaseMs = 15, DurationMs = 25 };
        Effects.AddRange([pistolCrack, rifleTick, shotgunBoom, softTap, pistolClick, rifleWeight, shotgunWeight]);
        void Add(string source, FakeEffect effect) => Links.Add(new FakeLink { Source = Sources.Single(s => s.Name == source), Effect = effect });
        Add("Pistol equipped", pistolClick); Add("Rifle equipped", rifleWeight); Add("Shotgun equipped", shotgunWeight);
        Add("Pistol fired", pistolCrack); Add("Rifle fired", rifleTick); Add("Shotgun fired", shotgunBoom);
        Add("Triangle pressed", softTap);
        (Effect, Link) = (shotgunBoom, Links[0]);
    }
}
