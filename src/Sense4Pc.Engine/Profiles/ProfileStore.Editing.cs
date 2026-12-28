namespace Sense4Pc.Engine;

public sealed partial class ProfileStore
{
    private static IReadOnlyList<string> Conflict => ["The Profile changed on disk. Reopen it before saving."];

    public ProfileDraft OpenDraft()
    {
        lock (_lock)
        {
            var status = Load();
            return new ProfileDraft(this, status.Profile, status.IsBuiltIn ? null : status.Profile.Json);
        }
    }

    private string? ReadUserProfile()
    {
        try
        {
            return File.ReadAllText(UserProfilePath);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException) when (!File.Exists(_folder))
        {
            return null;
        }
    }

    internal bool HasConflict(string? source)
    {
        lock (_lock)
        {
            try
            {
                return ReadUserProfile() != source;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return true;
            }
        }
    }

    internal IReadOnlyList<string> SaveDraft(string? source, string json)
    {
        lock (_lock)
        {
            try
            {
                if (ReadUserProfile() != source)
                    return Conflict;
                var result = Profile.Parse(json, _folder);
                if (result.Errors.Count > 0)
                    return result.Errors;

                Directory.CreateDirectory(_folder);
                WriteAtomically(Path.Combine(_folder, SchemaFile), ProfileSchema.Json);
                return WriteAtomically(UserProfilePath, json, checkProfile: true, source: source) ? [] : Conflict;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return [$"Can't save the Profile: {ex.Message}"];
            }
        }
    }

    private bool WriteAtomically(string path, string text, bool checkProfile = false, string? source = null)
    {
        var temporary = Path.Combine(_folder, Path.GetRandomFileName());
        var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write);
        try
        {
            using (var writer = new StreamWriter(file))
                writer.Write(text);
            if (checkProfile && ReadUserProfile() != source)
                return false;
            File.Move(temporary, path, overwrite: !checkProfile || source != null);
            return true;
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    internal IReadOnlyList<string> ResetDraft(string? source, out Profile? builtIn)
    {
        lock (_lock)
        {
            builtIn = null;
            var errors = new List<string>();
            try
            {
                if (ReadUserProfile() != source)
                    return Conflict;
                if (source == null)
                {
                    builtIn = _builtIn;
                    return [];
                }

                // The base was validated when opened or saved. A Sound may have gone missing since then.
                var sounds = ProfileReader.ParseJson(source)!["effects"]!.AsObject().Select(entry => entry.Value)
                    .Where(effect => effect!["type"]!.GetValue<string>() == "sound")
                    .Select(effect => effect!["file"]!.GetValue<string>())
                    .Distinct().ToArray();
                if (ReadUserProfile() != source)
                    return Conflict;
                File.Delete(UserProfilePath);
                builtIn = _builtIn;
                foreach (var sound in sounds)
                {
                    try
                    {
                        DeleteSound(sound);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        errors.Add($"The Profile was reset, but '{sound}' could not be removed: {ex.Message}");
                    }
                }
                return errors;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return [$"Can't reset the Profile: {ex.Message}"];
            }
        }
    }

    private void DeleteSound(string sound)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(_folder));
        var path = Path.GetFullPath(sound, root);
        if (!path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Only WAV files can be removed.");
        for (var parent = Path.GetDirectoryName(path); parent != root; parent = Path.GetDirectoryName(parent))
            if (parent == null || new DirectoryInfo(parent).LinkTarget != null)
                throw new IOException("The Sound is outside the Profile folder or behind a symbolic link.");
        File.Delete(path);
    }
}
