using System.Text.Json;
using System.Text.Json.Nodes;

namespace Sense4Pc.Engine;

public sealed record DraftEffect(string Name, string Type, JsonObject Values, bool Editable);

/// <summary>A private working copy of the last valid Profile. Only Save publishes edits.</summary>
public sealed partial class ProfileDraft
{
    private readonly ProfileStore _store;
    private JsonObject _root;
    private string? _source;
    private JsonObject Entries => _root["effects"]!.AsObject();

    internal ProfileDraft(ProfileStore store, Profile profile, string? source)
    {
        _store = store;
        _root = profile.Source.DeepClone().AsObject();
        _source = source;
    }

    public bool HasConflict => _store.HasConflict(_source);

    public bool IsDirty { get; private set; }

    public IReadOnlyList<DraftEffect> Effects => Entries.Select(entry =>
    {
        var values = entry.Value!.DeepClone().AsObject();
        var type = values["type"]!.GetValue<string>();
        values.Remove("type");
        return new DraftEffect(entry.Key, type, values, type != "continuous");
    }).ToArray();

    public IReadOnlyList<string> Save()
    {
        var json = _root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        var errors = _store.SaveDraft(_source, json);
        if (errors.Count == 0)
        {
            _source = json;
            IsDirty = false;
        }
        return errors;
    }

    public IReadOnlyList<string> ResetToBuiltIn()
    {
        var errors = _store.ResetDraft(_source, out var builtIn);
        if (builtIn != null)
        {
            _source = null;
            _root = builtIn.Source.DeepClone().AsObject();
            IsDirty = false;
        }
        return errors;
    }
}
