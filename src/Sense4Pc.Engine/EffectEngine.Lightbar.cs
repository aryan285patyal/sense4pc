using Sense4Pc.Device;

namespace Sense4Pc.Engine;

public sealed partial class EffectEngine
{
    private LightbarColor? _lightbar;
    private ProfileLink? _lightbarLink;

    private void RestoreLightbar(ProfileOutputs[] outputs)
    {
        var lightbar = outputs.LastOrDefault(output => output.Lightbar is not null);
        _lightbarLink = lightbar.Link;
        if (lightbar.Lightbar is not null || _lightbar is not null)
            SetLightbar(lightbar.Lightbar ?? default);
    }

    private void SetLightbar(LightbarColor color)
    {
        if (_lightbar == color)
            return;
        _lightbar = color;
        _controller.SetLightbar(color);
    }
}
