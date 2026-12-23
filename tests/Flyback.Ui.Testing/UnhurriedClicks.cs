using Avalonia;
using Avalonia.Input;
using Avalonia.Platform;

namespace Flyback.Ui.Testing;

/// <summary>Two presses in one place are a double click however long the machine took between them.</summary>
/// <remarks>
/// Headless stamps each press with the wall clock, so on a loaded machine a double
/// click could come out as two single ones.
/// </remarks>
internal sealed class UnhurriedClicks : DefaultPlatformSettings
{
    public override TimeSpan GetDoubleTapTime(PointerType type) => TimeSpan.FromHours(1);

    public static void Use() =>
        AvaloniaLocator.CurrentMutable.Bind<IPlatformSettings>().ToConstant(new UnhurriedClicks());
}
