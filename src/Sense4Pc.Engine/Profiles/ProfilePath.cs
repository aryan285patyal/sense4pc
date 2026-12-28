using System.Text;

namespace Sense4Pc.Engine;

/// <summary>Names a place in a Profile for error messages, e.g. <c>links[2].when.weaponClass</c>.</summary>
internal static class ProfilePath
{
    public static string FromPointer(string pointer)
    {
        var path = new StringBuilder();
        foreach (var part in pointer.TrimStart('#').Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var name = part.Replace("~1", "/").Replace("~0", "~");
            if (path.Length > 0 && name.All(char.IsAsciiDigit))
                path.Append('[').Append(name).Append(']');
            else
                path.Append(path.Length > 0 ? "." : "").Append(name);
        }
        return path.Length > 0 ? path.ToString() : "Profile";
    }
}
