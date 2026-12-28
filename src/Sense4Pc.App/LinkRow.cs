using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Sense4Pc.Engine;
using static Sense4Pc.App.PageStyle;

namespace Sense4Pc.App;

internal sealed class LinkRow : Button
{
    public DraftLink Link { get; }
    public LinkEvent Event { get; }
    public Part Parts { get; private set; }
    public string Description { get; }

    public LinkRow(DraftLink link, IReadOnlyDictionary<string, DraftEffect> effects, Action<LinkRow> choose)
    {
        Link = link;
        Event = ProfileCatalog.Events.Single(e => e.On == link.On && e.Weapon == link.Weapon);
        var outputs = new List<string>();
        var details = new List<string>();
        if (link.LeftTrigger is { } left)
            Add(Part.L2, "L2", left);
        if (link.RightTrigger is { } right)
            Add(Part.R2, "R2", right);
        if (link.Haptic is { } haptic)
        {
            var grips = effects[haptic].Values["grips"]?.GetValue<string>();
            if (grips == "left")
                Add(Part.LeftGrip, "Left grip", haptic);
            else if (grips == "right")
                Add(Part.RightGrip, "Right grip", haptic);
            else
                Add(Part.LeftGrip | Part.RightGrip, "Both grips", haptic);
        }
        var summary = string.Join("  ·  ", outputs);
        Description = string.Join("\n", details);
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

        void Add(Part parts, string label, string name)
        {
            Parts |= parts;
            var effect = effects[name];
            outputs.Add($"{label}  ·  {name}");
            var value = effect.Values;
            var description = effect.Type switch
            {
                "automatic" => $"Automatic\n{value["rpm"]} RPM",
                "weapon" => $"Gun click  ·  Strength {value["strength"]} of 8",
                "resistance" => $"Resistance  ·  Strength {value["strength"]} of 8",
                "pulse" => $"Pulse  ·  {value["frequency"]} Hz  ·  {value["durationMs"]} ms",
                "continuous" => "Continuous",
                "sound" => $"Sound  ·  {value["file"]}",
                _ => "Off",
            };
            details.Add($"{label}  ·  {name}\n{description}");
        }
    }
}
