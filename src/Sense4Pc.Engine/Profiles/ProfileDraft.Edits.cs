using System.Text.Json.Nodes;

namespace Sense4Pc.Engine;

public sealed record DraftLink(string On, string? Weapon = null, string? LeftTrigger = null, string? RightTrigger = null, string? Haptic = null, string? Lightbar = null)
{
    internal static DraftLink Read(JsonNode row) => new(
        row["on"]!.GetValue<string>(), row["when"]?["weaponClass"]?.GetValue<string>(),
        row["leftTrigger"]?.GetValue<string>(), row["rightTrigger"]?.GetValue<string>(), row["haptic"]?.GetValue<string>(),
        row["lightbar"]?.GetValue<string>());

    internal JsonObject Write()
    {
        var row = new JsonObject { ["on"] = On };
        if (Weapon != null)
            row["when"] = new JsonObject { ["weaponClass"] = Weapon };
        if (LeftTrigger != null)
            row["leftTrigger"] = LeftTrigger;
        if (RightTrigger != null)
            row["rightTrigger"] = RightTrigger;
        if (Haptic != null)
            row["haptic"] = Haptic;
        if (Lightbar != null)
            row["lightbar"] = Lightbar;
        return row;
    }

    internal bool Matches(string on, string? weapon) => On == on && Weapon == weapon;

    internal bool Empty => LeftTrigger is null && RightTrigger is null && Haptic is null && Lightbar is null;
}

public sealed partial class ProfileDraft
{
    private JsonArray Rows => _root["links"]!.AsArray();
    public IReadOnlyList<DraftLink> Links => Rows.Select(row => DraftLink.Read(row!)).ToArray();

    private static bool IsEditable(string type) => type != "continuous";

    private bool Locked(string? name) =>
        name != null && Entries[name] is { } effect && !IsEditable(effect["type"]!.GetValue<string>());

    private string? CheckName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Any(char.IsControl))
            return "An Effect needs a name without control characters.";
        return Entries.ContainsKey(name) ? $"There is already an Effect named '{name}'." : null;
    }

    private string? CheckEditable(string name)
    {
        if (!Entries.ContainsKey(name))
            return $"There is no Effect named '{name}'.";
        return Locked(name) ? "Continuous Effects are read-only." : null;
    }

    public string? AddEffect(string name, string type, JsonObject values) =>
        CheckName(name) ?? SetEffect(name, type, values);

    public string? ChangeEffect(string name, string type, JsonObject values) =>
        CheckEditable(name) ?? SetEffect(name, type, values);

    private string? SetEffect(string name, string type, JsonObject values)
    {
        if (!IsEditable(type))
            return "Continuous Effects are read-only.";
        if (!ProfileCatalog.Settings.ContainsKey(type))
            return $"Unknown Effect type '{type}'.";
        var replacement = values.DeepClone().AsObject();
        replacement["type"] = type;
        Entries[name] = replacement;
        IsDirty = true;
        return null;
    }

    public string? CopyEffect(string name, string newName)
    {
        if ((CheckEditable(name) ?? CheckName(newName)) is { } error)
            return error;
        Entries[newName] = Entries[name]!.DeepClone();
        IsDirty = true;
        return null;
    }

    public string? RenameEffect(string name, string newName)
    {
        if (CopyEffect(name, newName) is { } error)
            return error;
        ReplaceReferences(name, newName);
        return null;
    }

    public string? DeleteEffect(string name)
    {
        if (CheckEditable(name) is { } error)
            return error;
        ReplaceReferences(name, null);
        return null;
    }

    private void ReplaceReferences(string name, string? replacement)
    {
        Entries.Remove(name);
        for (var i = Rows.Count - 1; i >= 0; i--)
        {
            var row = Rows[i]!.AsObject();
            foreach (var part in new[] { "leftTrigger", "rightTrigger", "haptic", "lightbar" })
            {
                if (row[part]?.GetValue<string>() != name)
                    continue;
                if (replacement is null)
                    row.Remove(part);
                else
                    row[part] = replacement;
                if (DraftLink.Read(row).Empty)
                    Rows.RemoveAt(i);
            }
        }
        IsDirty = true;
    }

    public string? AddLink(DraftLink link) => SetLink(null, link);

    public string? ChangeLink(int index, DraftLink link) => SetLink(index, link);

    public string? RemoveLink(int index)
    {
        if (index < 0 || index >= Rows.Count)
            return "There is no Link at that index.";
        if (Locked(Links[index].Haptic))
            return "Continuous assignments are read-only.";
        Rows.RemoveAt(index);
        IsDirty = true;
        return null;
    }

    private string? SetLink(int? index, DraftLink link)
    {
        var links = Links;
        if (index < 0 || index >= links.Count)
            return "There is no Link at that index.";
        if (link.Empty)
            return "Choose at least one Effect for the Link.";
        if (!ProfileCatalog.Events.Any(e => link.Matches(e.On, e.Weapon)))
            return "Choose a supported Game Event.";
        foreach (var name in new[] { link.LeftTrigger, link.RightTrigger, link.Haptic, link.Lightbar })
            if (name != null && !Entries.ContainsKey(name))
                return $"There is no Effect named '{name}'.";
        var previous = index is int i ? links[i] : null;
        if ((Locked(previous?.Haptic) || Locked(link.Haptic)) &&
            (previous is null || previous.Haptic != link.Haptic || !link.Matches(previous.On, previous.Weapon)))
            return "Continuous assignments are read-only.";
        if (links.Index().Any(pair => pair.Index != index && link.Matches(pair.Item.On, pair.Item.Weapon)))
            return "There is already a Link for that Game Event.";
        if (index is int at)
            Rows[at] = link.Write();
        else
            Rows.Add(link.Write());
        IsDirty = true;
        return null;
    }
}
