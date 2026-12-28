using Sense4Pc.Device;

namespace Sense4Pc.Engine.Tests;

/// <summary>Records every trigger Effect it is given, in order.</summary>
internal sealed class FakeController(bool connected = true) : IController
{
    public bool DisconnectOnWrite { get; set; }

    public List<(Trigger Trigger, TriggerEffect Effect)> TriggerWrites { get; } = [];

    public bool IsConnected { get; private set; } = connected;

    public event Action<bool>? ConnectionChanged;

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
        ConnectionChanged?.Invoke(connected);
    }
}
