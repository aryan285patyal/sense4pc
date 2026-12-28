using Sense4Pc.Device;

namespace Sense4Pc.Engine.Tests;

/// <summary>Records every trigger Effect it is given, in order.</summary>
internal sealed class FakeController(bool connected = true) : IController
{
    public bool DisconnectOnWrite { get; set; }

    public List<(Trigger Trigger, TriggerEffect Effect)> TriggerWrites { get; } = [];
    public List<LightbarColor> LightbarWrites { get; } = [];

    public void SetLightbar(LightbarColor color)
    {
        if (IsConnected)
            LightbarWrites.Add(color);
    }

    public bool IsConnected { get; private set; } = connected;

    public event Action<bool>? ConnectionChanged;

    public TriggerPositions? Positions { get; private set; }
    public event Action<TriggerPositions?>? PositionsChanged;

    public void Move(byte left, byte right)
    {
        var next = new TriggerPositions(left, right);
        if (next == Positions)
            return;
        Positions = next;
        PositionsChanged?.Invoke(Positions);
    }

    public string Status => IsConnected ? "Connected" : "Disconnected";

    public event Action<string>? StatusChanged { add { } remove { } }

    public void SetTrigger(Trigger trigger, TriggerEffect effect)
    {
        if (DisconnectOnWrite)
            Plug(false);
        if (IsConnected)
            TriggerWrites.Add((trigger, effect));
    }

    public void Plug(bool connected)
    {
        IsConnected = connected;
        if (!connected && Positions != null)
        {
            Positions = null;
            PositionsChanged?.Invoke(null);
        }
        ConnectionChanged?.Invoke(connected);
    }
}
