namespace Sense4Pc.Engine;

/// <summary>Which Profile is active, and what is wrong with the User Profile, if anything.</summary>
/// <param name="Profile">The Profile to use. With errors, the last one that worked.</param>
/// <param name="IsBuiltIn">Whether <paramref name="Profile"/> is the Built-in Profile rather than the user's.</param>
/// <param name="Errors">Why the User Profile, as it is on disk now, isn't used. Fit to show the user.</param>
public sealed record ProfileStatus(Profile Profile, bool IsBuiltIn, IReadOnlyList<string> Errors);

/// <summary>
/// Finds the Profile for one game: the User Profile <c>&lt;game&gt;.json</c> in the user's folder if there is one, else
/// the Built-in Profile. After <see cref="Start"/>, reloads when that file or a WAV file in the folder changes.
/// </summary>
/// <remarks>
/// Looks at the files a few times a second rather than using <see cref="FileSystemWatcher"/>, which misses edits
/// behind a symbolic link and goes dead when the folder is deleted.
/// </remarks>
public sealed partial class ProfileStore : IDisposable
{
    private const string SchemaFile = "profile.schema.json";

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(200);

    private static readonly EnumerationOptions AllFiles = new() { RecurseSubdirectories = true, MaxRecursionDepth = 4, IgnoreInaccessible = false, AttributesToSkip = 0 };

    private readonly string _folder;
    private readonly string _game;
    private readonly Profile _builtIn;
    private readonly Lock _lock = new();
    private readonly Timer _poll;
    /// <summary>What the files looked like when last loaded, and at the last look.</summary>
    private (string? Profile, string Sounds) _loaded, _seen;
    private bool _disposed;

    /// <summary>Loads the Profile. Never throws for problems with the user's files: see <see cref="Current"/>.</summary>
    public ProfileStore(string folder, string game)
    {
        (_folder, _game) = (folder, game);
        UserProfilePath = Path.Combine(folder, $"{game}.json");
        _builtIn = Profile.BuiltIn(game);
        _poll = new Timer(_ => Poll());
        Current = new ProfileStatus(_builtIn, IsBuiltIn: true, []);
        _loaded = _seen = Look();
        Current = Load();
    }

    /// <summary>The per-user Profile folder: <c>~/.config/sense-4-pc/profiles</c> on Linux.</summary>
    public static string DefaultFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "sense-4-pc", "profiles");

    /// <summary>Where the User Profile is, or would be.</summary>
    public string UserProfilePath { get; }

    public ProfileStatus Current { get; private set; }

    /// <summary>The User Profile was saved, fixed, broken or deleted, or a Sound changed. Raised on a background thread, one at a time.</summary>
    public event Action<ProfileStatus>? Changed;

    /// <summary>
    /// Copies the Built-in Profile, and the schema editors check it with, to the user's folder. Leaves an existing User
    /// Profile alone. <see cref="Changed"/> follows. Returns <see cref="UserProfilePath"/>.
    /// </summary>
    /// <exception cref="IOException">The files can't be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The files can't be written.</exception>
    public string Customize()
    {
        lock (_lock)
        {
            Directory.CreateDirectory(_folder);
            WriteAtomically(Path.Combine(_folder, SchemaFile), ProfileSchema.Json);
            if (!File.Exists(UserProfilePath))
                File.WriteAllText(UserProfilePath, Profile.BuiltInJson(_game));
        }
        return UserProfilePath;
    }

    /// <summary>Starts looking for changes. Subscribe to <see cref="Changed"/> first.</summary>
    public void Start()
    {
        RefreshSchema();
        _poll.Change(PollInterval, Timeout.InfiniteTimeSpan);
    }

    /// <summary>A newer version may allow more in a Profile than the schema <see cref="Customize"/> once wrote.</summary>
    private void RefreshSchema()
    {
        var path = Path.Combine(_folder, SchemaFile);
        try
        {
            if (File.Exists(path) && File.ReadAllText(path) != ProfileSchema.Json)
                WriteAtomically(path, ProfileSchema.Json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Only editors use it, so an old one does no harm to the Profile.
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _poll.Dispose();
        }
    }

    private void Poll()
    {
        ProfileStatus? changed = null;
        lock (_lock)
        {
            if (_disposed)
                return;
            var now = Look();
            // Editors save in several steps, so wait until two looks agree.
            if (now == _seen && now != _loaded)
            {
                _loaded = now;
                Current = changed = Load();
            }
            _seen = now;
        }

        if (changed is not null)
            Changed?.Invoke(changed);
        lock (_lock)
            if (!_disposed)
                _poll.Change(PollInterval, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Changes whenever the User Profile or a Sound does.</summary>
    private (string? Profile, string Sounds) Look()
    {
        try
        {
            return (ReadUserProfile(), LookForSounds());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (null, ex.Message);
        }
    }

    private string LookForSounds()
    {
        try
        {
            return string.Join('\n', SoundFiles().Order(StringComparer.Ordinal).Select(path =>
            {
                var file = new FileInfo(path);
                file = file.ResolveLinkTarget(returnFinalTarget: true) as FileInfo ?? file;
                return $"{path} {(file.Exists ? $"{file.LastWriteTimeUtc.Ticks} {file.Length}" : "missing")}";
            }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex.Message;
        }
    }

    private IEnumerable<string> SoundFiles()
    {
        try
        {
            return Directory.GetFiles(_folder, "*", AllFiles)
                .Where(path => path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase));
        }
        catch (DirectoryNotFoundException) when (!File.Exists(_folder))
        {
            return [];
        }
    }

    private ProfileStatus Load()
    {
        string? json;
        try
        {
            json = ReadUserProfile();
            if (json is null)
                return new ProfileStatus(_builtIn, IsBuiltIn: true, []);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Current with { Errors = [$"can't use the Profile folder {_folder}: {ex.Message}"] };
        }

        var (profile, errors) = Profile.Parse(json, _folder);
        if (profile is not null && profile.Game != _game)
            errors = [$"game: must be '{_game}' in this file, not '{profile.Game}'"];
        return errors.Count > 0
            ? Current with { Errors = errors }
            : new ProfileStatus(profile!, IsBuiltIn: false, []);
    }
}
