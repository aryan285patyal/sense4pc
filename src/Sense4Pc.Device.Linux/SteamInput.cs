namespace Sense4Pc.Device.Linux;

/// <summary>Reads only an explicit per-game Steam Input override. Missing or ambiguous settings are unknown.</summary>
public static class SteamInput
{
    public static bool IsDisabledForGta(string steamFolder)
    {
        try
        {
            var users = Path.Combine(steamFolder, "userdata");
            var configs = Directory.EnumerateDirectories(users)
                .Select(user => Path.Combine(user, "config", "localconfig.vdf"))
                .Where(File.Exists)
                .OrderByDescending(File.GetLastWriteTimeUtc);
            var config = configs.FirstOrDefault();
            return config is not null && HasDisabledOverride(File.ReadLines(config));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // Steam writes a quoted key per line before a block, and quoted key/value pairs inside.
    // Only consider a direct setting in the GTA V Enhanced app block, never a different game.
    private static bool HasDisabledOverride(IEnumerable<string> lines)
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
                    return false;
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
                    return text[(end + 1)..].Trim() == "\"0\"";
            }
        }
        return false;
    }
}
