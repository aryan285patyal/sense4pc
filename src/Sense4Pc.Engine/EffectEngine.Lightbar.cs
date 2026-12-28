using Sense4Pc.Device;

namespace Sense4Pc.Engine;

public sealed partial class EffectEngine
{
    private LightbarColor? _lightbar;
    private ProfileLink? _lightbarLink;

    private void SetLightbar(LightbarColor color)
    {
        if (_lightbar == color)
            return;
        _lightbar = color;
        _controller.SetLightbar(color);
    }
}
