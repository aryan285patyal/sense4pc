namespace Sense4Pc.App.Prototype;

// PROTOTYPE. An in-memory stand-in for Profiles, with the names, ranges and messages of the issue-5-profiles branch.

internal enum FakeState { Ready, BuiltInProfile, SeveralGames, SetupProblem, EmptyProfile, Loading, NoController, NoPermission, PortInUse, HapticsUnavailable, InvalidProfile, SaveFailed }

internal enum Page { Games, Controller, Diagnostics }

internal enum Kind { Pulse, Sound, Resistance, WeaponClick, Automatic, Continuous }

internal enum Group { Weapons, Vehicles, Other }

internal enum Part { L2, R2, LeftGrip, RightGrip }

/// <summary>Loudness of a Sound over time, 0 to 1, per grip. Mono has the same array twice.</summary>
internal sealed record FakeSound(string File, float[] Left, float[] Right, double LengthMs)
{
    public bool Stereo => Left != Right;
}

internal sealed class FakeEffect
{
    public const double MaxPlayMs = 5000;

    public required string Name { get; set; }
    public Kind Kind { get; set; }
    public HashSet<Part> Parts { get; init; } = [Part.LeftGrip, Part.RightGrip];
    public double Hertz { get; set; } = 120;
    public double Amplitude { get; set; } = .8;
    public double AttackMs { get; set; } = 2;
    public double ReleaseMs { get; set; } = 40;
    public double DurationMs { get; set; } = 80;
    public double StartMs { get; set; }
    public FakeSound? Sound { get; set; }
    public int Start { get; set; } = 3;
    public int End { get; set; } = 6;
    public int Strength { get; set; } = 5;

    // Automatic: the hard point runs from Start to End, and ticks from End on.
    public int TickStrength { get; set; } = 8;
    public int RoundsPerMinute { get; set; } = 600;

    public bool IsHaptic => Kind is Kind.Pulse or Kind.Sound or Kind.Continuous;
    public bool Editable => Kind != Kind.Continuous;
    public string Summary => Kind switch
    {
        Kind.Pulse => $"{Hertz:0} Hz, {DurationMs:0} ms",
        Kind.Sound => $"{Sound!.File}, {DurationMs / 1000:0.0} s",
        Kind.Resistance => $"Resistance, strength {Strength} of 8",
        Kind.WeaponClick => $"Gun click, strength {Strength} of 8",
        Kind.Automatic => $"Automatic, {RoundsPerMinute} rounds a minute",
        _ => "Follows engine speed",
    };

    public string Where => IsHaptic ? Parts.Count == 2 ? "Both grips" : PartName(Parts.First()) : Parts.First().ToString();

    public static string PartName(Part part) => part switch { Part.LeftGrip => "Left grip", Part.RightGrip => "Right grip", _ => part.ToString() };

    public FakeEffect Copy(string? name = null) => new()
    {
        Name = name ?? Name, Kind = Kind, Parts = [.. Parts], Hertz = Hertz, Amplitude = Amplitude, AttackMs = AttackMs, ReleaseMs = ReleaseMs,
        DurationMs = DurationMs, StartMs = StartMs, Sound = Sound, Start = Start, End = End, Strength = Strength, TickStrength = TickStrength, RoundsPerMinute = RoundsPerMinute,
    };
}

/// <summary>A Game Event as the user sees it. States last and hold Trigger Effects; Moments play Haptic Effects.</summary>
internal sealed record FakeEvent(string Name, bool IsState, Group Group = Group.Weapons)
{
    /// <summary>The weapon a Weapons event is about, and what happens to it: "Rifle", "Equipped".</summary>
    public string Subject => Group == Group.Weapons ? Name.Split(' ')[0] : "";
    public string Short => Group == Group.Weapons ? char.ToUpperInvariant(Name.Split(' ')[1][0]) + Name.Split(' ')[1][1..] : Name;
}

internal sealed class FakeLink { public required FakeEvent Event { get; set; } public required FakeEffect Effect { get; set; } }

internal sealed record FakeGame(string Name, bool Customized, string Changed, string? Setup);

internal sealed record Question(string Text, IReadOnlyList<(string Label, bool Primary, Action Do)> Answers);

/// <summary>A Link being added: the part first, then the Game Event, then the Effect.</summary>
internal sealed class Draft { public Part? Part; public FakeEvent? Event; }

internal sealed class Session
{
    public static readonly FakeEvent Engine = new("Engine running", true, Group.Vehicles);
    public static readonly FakeEvent[] Events =
    [
        new("Pistol equipped", true), new("Rifle equipped", true), new("Shotgun equipped", true), new("Melee equipped", true), new("Heavy equipped", true),
        new("Pistol fired", false), new("Rifle fired", false), new("Shotgun fired", false), new("Heavy fired", false),
        new("In a vehicle", true, Group.Vehicles), new("On foot", true, Group.Other),
    ];

    private (List<FakeEffect> Effects, List<FakeLink> Links) _saved;
    private bool _customized;

    public Session(FakeState state, Page page)
    {
        (State, Page) = (state, page);
        _customized = state is not (FakeState.BuiltInProfile or FakeState.EmptyProfile);
        LoadBuiltIn();
        if (state == FakeState.EmptyProfile) { Effects.Clear(); Links.Clear(); }
        _saved = Snapshot(Effects, Links);
        if (state == FakeState.SaveFailed) { Dirty = true; SaveError = SaveFailure; }
    }

    private const string SaveFailure = "Couldn't save: No space left on device. Your changes are still here.";

    public FakeState State { get; }
    public Page Page { get; private set; }
    public List<FakeEffect> Effects { get; private set; } = [];
    public List<FakeLink> Links { get; private set; } = [];
    public Part? Part { get; private set; }
    public FakeLink? Link { get; private set; }
    public Draft? Adding { get; private set; }
    public Question? Asking { get; private set; }
    public bool Dirty { get; private set; }
    public string? SaveError { get; private set; }
    public string? Message { get; set; }
    public bool Testing { get; set; }
    public HashSet<Group> Collapsed { get; } = [];

    /// <summary>How far the triggers are pulled, 0 to 1. Faked by the slider in the yellow bar.</summary>
    public double Pull { get; private set; }
    public Action? Pulled { get; set; }
    public void SetPull(double pull) { Pull = pull; Pulled?.Invoke(); }
    public bool Recording { get; set; }
    public bool ExclusiveHaptics { get; set; }
    public double HapticStrength { get; set; } = 100;
    public double TriggerStrength { get; set; } = 100;
    public bool Customized => _customized;

    /// <summary>A value changed in place; no rebuild needed.</summary>
    public Action? Touched { get; set; }

    /// <summary>The page has to be rebuilt.</summary>
    public Action Refresh { get; set; } = () => { };

    /// <summary>A Link was set off (by the game, a Recording or "Feel it"); parts light up without a rebuild.</summary>
    public Action<FakeEffect, FakeLink?>? Fired { get; set; }

    public IReadOnlyList<FakeGame> Games
    {
        get
        {
            var gta = new FakeGame("GTA V", _customized, _customized ? "Changed today, 21:14" : "Not changed yet",
                State == FakeState.SetupProblem ? "Steam Input is off for this game, so GTA overwrites your triggers. Turn it on in the game's Steam controller settings, and turn vibration off in the game." : null);
            return State == FakeState.SeveralGames
                ? [gta, new("Example game two", false, "Not changed yet", null), new("Example game three", true, "Changed 12 December", null), new("Example game four", false, "Not changed yet", null)]
                : [gta];
        }
    }

    public bool Connected => State is not (FakeState.Loading or FakeState.NoController or FakeState.NoPermission);
    public string ControllerStatus => State switch
    {
        FakeState.Loading => "Looking for a USB DualSense…",
        FakeState.NoController => "No USB DualSense found. Plug one in with a USB cable.",
        FakeState.NoPermission => "Found a DualSense at /dev/hidraw1 but can't open it. Install the udev rule (docs/install/linux.md) and replug.",
        _ => "Connected: DualSense over USB (/dev/hidraw1)",
    };
    public string HapticsStatus => State switch
    {
        FakeState.HapticsUnavailable => "Haptics unavailable: the controller's audio device didn't start. Trying again…",
        _ when !Connected => "No USB DualSense audio device found.",
        _ => ExclusiveHaptics ? "Haptics on (exclusive, ALSA)" : "Haptics on (shared, PipeWire)",
    };
    public string? Problem => State switch
    {
        FakeState.NoController or FakeState.NoPermission => $"{ControllerStatus} You can still make changes.",
        FakeState.PortInUse => "Can't listen on 127.0.0.1:49650: Address already in use. Is sense-4-pc already running?",
        FakeState.HapticsUnavailable => $"{HapticsStatus} Triggers still work.",
        FakeState.InvalidProfile => "The Profile file was changed outside the App and has a mistake, so the last working version is in use. effects.shotgun-boom.strength: 12 should be at most 8",
        _ => null,
    };

    public bool CanFeel(FakeEffect e) => Connected && e.Editable && !(e.IsHaptic && State == FakeState.HapticsUnavailable);
    public IEnumerable<FakeLink> Shown => Links.Where(l => Part is not { } p || l.Effect.Parts.Contains(p));
    public static IEnumerable<FakeEvent> EventsFor(Part part) => Events.Where(e => e.IsState == (part is Prototype.Part.L2 or Prototype.Part.R2));

    // Navigation

    public void Go(Page page)
    {
        void Leave() { (Page, Part, Link, Adding, Message, Testing) = (page, null, null, null, null, false); }
        if (page == Page.Games && Dirty)
            Ask("Save your changes to GTA V?", ("Save", true, () => { if (TrySave()) Leave(); }), ("Discard", false, () => { Restore(); Leave(); }));
        else { Leave(); Refresh(); }
    }

    public void Pick(Part part)
    {
        if (Adding is { Part: null }) Adding.Part = part;
        else
        {
            Part = Part == part ? null : part;
            Adding = null;
            if (Part is { } p && Link?.Effect.Parts.Contains(p) == false) Link = null;
        }
        Refresh();
    }

    public void Pick(FakeLink? link) { (Link, Adding) = (link, null); Refresh(); }

    // Editing

    public void Touch() { Dirty = true; SaveError = null; Touched?.Invoke(); }

    public void Change(Action change) { change(); Dirty = true; (SaveError, Message) = (null, null); Refresh(); }

    public void StartAdding() { (Adding, Link, Message) = (new Draft { Part = Part }, null, null); Refresh(); }

    public void StopAdding() { Adding = null; Refresh(); }

    /// <summary>Links the draft's Game Event to an Effect, after offering to replace what it clashes with.</summary>
    public void Add(FakeEffect effect)
    {
        var on = Adding!.Event!;
        Message = null;
        Place(on, effect, null, () =>
        {
            if (!Effects.Contains(effect)) Effects.Add(effect);
            Links.Add(Link = new FakeLink { Event = on, Effect = effect });
            if (Part is { } p && !effect.Parts.Contains(p)) Part = null;
            Adding = null;
        });
    }

    public void SetEvent(FakeLink link, FakeEvent on) => Place(on, link.Effect, link, () => link.Event = on);

    public void SetParts(FakeLink link, params Part[] parts)
    {
        var wanted = link.Effect.Copy();
        wanted.Parts.Clear();
        wanted.Parts.UnionWith(parts);
        // The Effect may be shared, so every Game Event that plays it has to be free on the new part.
        var clashes = Links.Where(l => l.Effect == link.Effect).SelectMany(l => Clashes(l.Event, wanted, link.Effect)).Distinct().ToList();
        Replace(clashes, () => { link.Effect.Parts.Clear(); link.Effect.Parts.UnionWith(parts); if (Part is { } p && !parts.Contains(p)) Part = null; });
    }

    /// <summary>One Effect per Game Event per part.</summary>
    private List<FakeLink> Clashes(FakeEvent on, FakeEffect effect, FakeEffect? except) =>
        Links.Where(l => l.Event == on && l.Effect != except && l.Effect.Parts.Overlaps(effect.Parts)).ToList();

    private void Place(FakeEvent on, FakeEffect effect, FakeLink? moving, Action place) =>
        Replace(Clashes(on, effect, null).Where(l => l != moving).ToList(), place);

    private void Replace(List<FakeLink> clashes, Action place)
    {
        if (clashes.Count == 0) { Change(place); return; }
        var what = string.Join(", ", clashes.Select(l => $"\"{l.Effect.Name}\" ({l.Effect.Where.ToLowerInvariant()}) when {l.Event.Name.ToLowerInvariant()}"));
        Ask($"Already playing there: {what}. Replace it?", ("Replace", true, () => Change(() => { Links.RemoveAll(clashes.Contains); place(); })));
    }

    public void RemoveLink(FakeLink link) => Change(() => { Links.Remove(link); Link = null; });

    public void Separate(FakeLink link) => Change(() => { var copy = link.Effect.Copy(FreeName(link.Effect.Name)); Effects.Add(copy); link.Effect = copy; });

    public void DeleteEffect(FakeEffect effect)
    {
        var links = Links.Where(l => l.Effect == effect).ToList();
        Ask($"Delete \"{effect.Name}\"? Also removes: {string.Join(", ", links.Select(l => l.Event.Name))}.",
            ("Delete", true, () => Change(() => { Effects.Remove(effect); Links.RemoveAll(links.Contains); Link = null; })));
    }

    public string FreeName(string name)
    {
        for (var i = 2; ; i++)
            if (Effects.All(e => e.Name != $"{name} {i}")) return $"{name} {i}";
    }

    public FakeEffect NewEffect(Part part)
    {
        var haptic = part is Prototype.Part.LeftGrip or Prototype.Part.RightGrip;
        return new FakeEffect { Name = Adding!.Event!.Name, Kind = haptic ? Kind.Pulse : Kind.Resistance, Parts = haptic ? [Prototype.Part.LeftGrip, Prototype.Part.RightGrip] : [part] };
    }

    public void AddSound(string path)
    {
        try
        {
            var sound = Sounds.Read(path);
            Add(new FakeEffect
            {
                Name = Path.GetFileNameWithoutExtension(path), Kind = Kind.Sound, Sound = sound, Amplitude = 1, AttackMs = 0,
                DurationMs = Math.Min(sound.LengthMs, FakeEffect.MaxPlayMs), ReleaseMs = Math.Min(50, sound.LengthMs / 2),
            });
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Message = $"Can't use {Path.GetFileName(path)}: {ex.Message}";
            Refresh();
        }
    }

    // Saving

    public bool TrySave()
    {
        if (State == FakeState.SaveFailed) { SaveError = SaveFailure; Refresh(); return false; }
        (_saved, _customized, Dirty) = (Snapshot(Effects, Links), true, false);
        Refresh();
        return true;
    }

    public void Revert() { Restore(); Refresh(); }

    public void ResetToBuiltIn() => Ask("Go back to the Built-in Profile? This deletes your version of GTA V, including its Sounds.",
        ("Reset", true, () => { LoadBuiltIn(); (_saved, _customized, Dirty, Link, SaveError) = (Snapshot(Effects, Links), false, false, null, null); Refresh(); }));

    private void Restore() { (Effects, Links) = Snapshot(_saved.Effects, _saved.Links); (Dirty, Link, Adding, SaveError) = (false, null, null, null); }

    private static (List<FakeEffect>, List<FakeLink>) Snapshot(List<FakeEffect> effects, List<FakeLink> links)
    {
        var copies = effects.ToDictionary(e => e, e => e.Copy());
        return ([.. copies.Values], links.Select(l => new FakeLink { Event = l.Event, Effect = copies[l.Effect] }).ToList());
    }

    public void Ask(string text, params (string, bool, Action)[] answers)
    {
        Asking = new Question(text, [.. answers.Select(a => (a.Item1, a.Item2, (Action)(() => { Asking = null; a.Item3(); Refresh(); }))), ("Cancel", false, () => { Asking = null; Refresh(); })]);
        Refresh();
    }

    private void LoadBuiltIn()
    {
        FakeEffect pistolClick = new() { Name = "Pistol click", Kind = Kind.WeaponClick, Parts = [Prototype.Part.R2], Start = 4, End = 6, Strength = 6 },
            rifleAuto = new() { Name = "Rifle trigger", Kind = Kind.Automatic, Parts = [Prototype.Part.R2], Start = 3, End = 6, Strength = 8 },
            shotgunWeight = new() { Name = "Shotgun weight", Kind = Kind.Resistance, Parts = [Prototype.Part.R2], Start = 2, Strength = 7 },
            aim = new() { Name = "Aim weight", Kind = Kind.Resistance, Parts = [Prototype.Part.L2], Start = 5, Strength = 2 },
            pistolCrack = new() { Name = "Pistol crack", Hertz = 160, DurationMs = 60 },
            rifleTick = new() { Name = "Rifle tick", Hertz = 130, Amplitude = .9, ReleaseMs = 30, DurationMs = 50, Parts = [Prototype.Part.RightGrip] },
            boom = new() { Name = "Shotgun boom", Kind = Kind.Sound, Sound = Sounds.Boom(), Amplitude = .9, AttackMs = 0, StartMs = 120, DurationMs = 1300, ReleaseMs = 500 },
            engine = new() { Name = "Engine rumble", Kind = Kind.Continuous };
        Effects = [pistolClick, rifleAuto, shotgunWeight, aim, pistolCrack, rifleTick, boom, engine];
        FakeEvent On(string name) => Events.Single(e => e.Name == name);
        Links =
        [
            new() { Event = On("Pistol equipped"), Effect = pistolClick }, new() { Event = On("Rifle equipped"), Effect = rifleAuto },
            new() { Event = On("Shotgun equipped"), Effect = shotgunWeight }, new() { Event = On("Rifle equipped"), Effect = aim },
            new() { Event = On("Shotgun equipped"), Effect = aim }, new() { Event = On("Pistol fired"), Effect = pistolCrack },
            new() { Event = On("Rifle fired"), Effect = rifleTick }, new() { Event = On("Shotgun fired"), Effect = boom },
            new() { Event = Engine, Effect = engine },
        ];
    }
}
