using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Shouldly;
using Xunit;

namespace Flyback.Editor.Tests.Controls;

/// <summary>A tooltip never opens over the pointer, where it would take the press meant for what it explains.</summary>
public sealed class TipPlacementTests : EditorTest
{
    [AvaloniaTheory]
    [InlineData(HorizontalAlignment.Left, VerticalAlignment.Top, false)]
    [InlineData(HorizontalAlignment.Right, VerticalAlignment.Center, false)]
    [InlineData(HorizontalAlignment.Left, VerticalAlignment.Bottom, true)]
    [InlineData(HorizontalAlignment.Right, VerticalAlignment.Bottom, true)]
    public void A_button_is_pressed_with_its_tip_up_wherever_it_stands(HorizontalAlignment across, VerticalAlignment down, bool above)
    {
        var pressed = 0;
        var button = new Button { Content = "Press", Width = 80, Height = 28, HorizontalAlignment = across, VerticalAlignment = down };
        ToolTip.SetTip(button, "What a press on this does, said at some length.");
        button.Click += (_, _) => pressed++;

        var window = Owned(new Window { Width = 800, Height = 600, Content = button });
        window.Show();
        Settle(window);

        var at = button.TranslatePoint(new Point(40, 14), window)!.Value;

        window.MouseMove(at);
        ToolTip.SetIsOpen(button, true);
        Settle(window);

        var tip = All<ToolTip>(window).Single();
        var over = new Rect(tip.TranslatePoint(default, window)!.Value, tip.Bounds.Size);

        over.Contains(at).ShouldBeFalse($"the tip at {over} covers the pointer at {at}");
        (over.Bottom <= at.Y).ShouldBe(above);
        new Rect(window.Bounds.Size).Contains(over).ShouldBeTrue($"the tip at {over} runs out of the window");

        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Settle(window);

        pressed.ShouldBe(1);
    }
}
