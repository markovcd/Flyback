namespace Flyback.Core.Graph;

/// <summary>What an input with nothing patched into it holds: its number, and the panel knob that turns it where it follows one.</summary>
internal readonly record struct Resting(float Number, ControlLink? Link)
{
    /// <summary>What input <paramref name="port"/> of <paramref name="node"/>, a <paramref name="spec"/>, rests on.</summary>
    public static Resting Of(NodeInstance node, int port, PortSpec spec) => new(node.Number(port, spec), ControlMap.Of(node, port));

    /// <summary>Rests input <paramref name="port"/> of <paramref name="node"/> on the same.</summary>
    public void On(NodeInstance node, int port)
    {
        node.InputValues[port] = Number;

        if (Link is { } link) ControlMap.Link(node, port, link);
    }
}
