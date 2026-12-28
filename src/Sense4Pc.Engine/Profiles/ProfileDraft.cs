using System.Text.Json;
using System.Text.Json.Nodes;

namespace Sense4Pc.Engine;

public sealed record DraftEffect(string Name, string Type, JsonObject Values, bool Editable);

/// <summary>A private working copy of the last valid Profile. Only Save publishes edits.</summary>
public sealed partial class ProfileDraft
{
    private readonly ProfileStore _store;
    private JsonObject _root;
    private string? _baseJson;
    private JsonObject Entries => _root["effects"]!.AsObject();

    internal ProfileDraft(ProfileStore store, Profile profile, string? baseJson)
    {
        _store = store;
        _root = profile.Source.DeepClone().AsObject();
        _baseJson = baseJson;
    }

    public bool HasConflict => _store.HasConflict(_baseJson);

    public bool IsDirty { get; private set; }

    public IReadOnlyList<DraftEffect> Effects => Entries.Select(entry =>
    {
        var values = entry.Value!.DeepClone().AsObject();
        var type = values["type"]!.GetValue<string>();
        values.Remove("type");
        return new DraftEffect(entry.Key, type, values, IsEditable(type));
    }).ToArray();

    public IReadOnlyList<string> Save()
    {
        string json;
        try
        {
            json = _root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex) when (ex is ArgumentException or JsonException or InvalidOperationException)
        {
            return ["The Profile contains a setting that can't be saved. Check the values and use finite numbers."];
        }

        var errors = _store.SaveDraft(_baseJson, json);
        if (errors.Count == 0)
        {
            _baseJson = json;
            IsDirty = false;
        }
        return errors;
    }

    public IReadOnlyList<string> ResetToBuiltIn()
    {
        var errors = _store.ResetDraft(_baseJson, out var builtIn);
        if (builtIn != null)
        {
            _baseJson = null;
            _root = builtIn.Source.DeepClone().AsObject();
            IsDirty = false;
        }
        return errors;
    }
}
