using Flyback.Core.Graph;

namespace Flyback.Engine.Language;

/// <summary>What the way a number is written says of the socket it belongs on.</summary>
internal static class NumberDisplays
{
    /// <summary>How a socket that takes a number written this way shows it, or null for a plain one, which any may take.</summary>
    public static PortDisplay? Display(this NumberStyle style) => style switch
    {
        NumberStyle.Note => PortDisplay.Note,
        NumberStyle.Duration => PortDisplay.Duration,
        _ => null,
    };
}
