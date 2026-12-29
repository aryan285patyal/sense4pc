using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Sense4Pc.Engine;
using Sense4Pc.Device;
using static Sense4Pc.App.PageStyle;

namespace Sense4Pc.App;

internal sealed class LinkRow : Button
{
    public DraftLink Link { get; }
    public LinkEvent Event { get; }
    public Part Parts { get; }
    public IReadOnlyList<string> Description { get; }

    public LinkRow(DraftLink link, IReadOnlyDictionary<string, DraftEffect> effects, Action<LinkRow> choose)
    {
        Link = link;
        Event = ProfileCatalog.Events.Single(e => e.On == link.On && e.Weapon == link.Weapon);
        var outputs = new List<string>();
        var details = new List<string>();
        var grips = link.Haptic is { } name
            ? Enum.Parse<Grips>(effects[name].Values["grips"]?.GetValue<string>() ?? "both", ignoreCase: true)
            : (Grips?)null;
        Parts = PartsFor(link, grips);
        if (link.LeftTrigger is { } left)
            Add("L2", left);
        if (link.RightTrigger is { } right)
            Add("R2", right);
        if (link.Haptic is { } haptic)
        {
            Add(grips switch
            {
                Grips.Left => "Left grip",
                Grips.Right => "Right grip",
                _ => "Both grips",
            }, haptic);
        }
        var summary = string.Join("  ·  ", outputs);
        Description = details;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Padding = new Thickness(12, 8);
        Background = Brushes.Transparent;
        Content = new StackPanel
        {
            Spacing = 3,
            Children = { Text(Event.DisplayName, 15, bold: true), Text(summary, 13, Muted) },
        };
        Click += (_, _) => choose(this);

        void Add(string label, string name)
        {
            var effect = effects[name];
            outputs.Add($"{label}  ·  {name}");
            var value = effect.Values;
            var strength = value["strength"] is System.Text.Json.Nodes.JsonObject map
                ? $"{map["out"]![0]}–{map["out"]![1]} with {map["from"]}"
                : $"{value["strength"]} of 8";
            var description = effect.Type switch
            {
                "automatic" => "Automatic",
                "weapon" => $"Gun click  ·  Strength {strength}",
                "resistance" => $"Resistance  ·  Strength {strength}",
                "pulse" => $"Pulse  ·  {value["frequency"]} Hz  ·  {value["durationMs"]} ms",
                "continuous" => "Continuous",
                "sound" => $"Sound  ·  {value["file"]}",
                _ => "Off",
            };
            details.Add($"{label}  ·  {name}");
            details.Add(description);
            if (effect.Type == "automatic")
                details.Add($"{value["rpm"]} RPM");
        }
    }

    public static Part PartsFor(DraftLink link, Grips? grips)
    {
        var parts = Part.None;
        if (link.LeftTrigger != null)
            parts |= Part.L2;
        if (link.RightTrigger != null)
            parts |= Part.R2;
        if (grips?.HasFlag(Grips.Left) == true)
            parts |= Part.LeftGrip;
        if (grips?.HasFlag(Grips.Right) == true)
            parts |= Part.RightGrip;
        return parts;
    }
}
