namespace Sense4Pc.Device.Linux;

public enum SteamInputOverride { Unknown, Default, Disabled, Enabled }

/// <summary>Reads the per-game override without treating a global default as proof that Steam Input is enabled.</summary>
public static class SteamInput
{
    public static SteamInputOverride ReadGtaOverride(string steamFolder)
    {
        try
        {
            var users = Path.Combine(steamFolder, "userdata");
            var configs = Directory.EnumerateDirectories(users)
                .Select(user => Path.Combine(user, "config", "localconfig.vdf"))
                .Where(File.Exists)
                .OrderByDescending(File.GetLastWriteTimeUtc);
            var config = configs.FirstOrDefault();
            return config is null ? SteamInputOverride.Unknown : ReadOverride(File.ReadLines(config));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return SteamInputOverride.Unknown;
        }
    }

    // Steam writes a quoted key per line before a block, and quoted key/value pairs inside.
    // Only consider a direct setting in the GTA V Enhanced app block, never a different game.
    private static SteamInputOverride ReadOverride(IEnumerable<string> lines)
    {
        var blocks = new Stack<string>();
        var key = "";
        foreach (var line in lines)
        {
            var text = line.Trim();
            if (text == "{")
            {
                blocks.Push(key);
                key = "";
            }
            else if (text == "}")
            {
                if (!blocks.TryPop(out _))
                    return SteamInputOverride.Unknown;
            }
            else if (text.StartsWith('"'))
            {
                var end = text.IndexOf('"', 1);
                if (end < 0)
                    continue;
                key = text[1..end];
                if (key.Equals("UseSteamControllerConfig", StringComparison.OrdinalIgnoreCase)
                    && blocks.TryPeek(out var app) && app == "3240220"
                    && blocks.ElementAtOrDefault(1)?.Equals("apps", StringComparison.OrdinalIgnoreCase) == true)
                    return text[(end + 1)..].Trim() switch
                    {
                        "\"0\"" => SteamInputOverride.Disabled,
                        "\"2\"" => SteamInputOverride.Enabled,
                        _ => SteamInputOverride.Default,
                    };
            }
        }
        return SteamInputOverride.Default;
    }
}
