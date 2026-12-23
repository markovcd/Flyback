using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Flyback.Ui.Controls;

/// <summary>
/// Where every tooltip opens: under the pointer, or above it where there is no room, and
/// never over it, since a tip under the pointer takes the press meant for what it explains.
/// </summary>
/// <remarks>
/// Avalonia's own placement shifts a tip down by the same distance whether it opens below
/// or above, so one flipped at the bottom of the screen covers the pointer. Here the
/// distance is part of the anchor instead, which flips with the tip.
/// </remarks>
internal static class TipPlacement
{
    /// <summary>How far under the pointer's tip a tooltip starts, clear of the cursor's own picture.</summary>
    private const double Below = 20;

    /// <summary>How far over the pointer one ends, where it opens above.</summary>
    private const double Above = 8;

    private static readonly WeakReference<Visual?> Root = new(null);

    private static Point pointer;

    private static bool used;

    /// <summary>Makes this the placement of every control's tooltip that asks for no other, for the whole program.</summary>
    public static void Use()
    {
        if (used) return;

        used = true;

        ToolTip.ToolTipOpeningEvent.AddClassHandler<Control>(Opening);

        InputElement.PointerMovedEvent.AddClassHandler<TopLevel>(Seen, RoutingStrategies.Tunnel, handledEventsToo: true);
        InputElement.PointerPressedEvent.AddClassHandler<TopLevel>(Seen, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private static void Opening(Control explained, RoutedEventArgs e)
    {
        if (explained.IsSet(ToolTip.PlacementProperty)) return;

        ToolTip.SetPlacement(explained, PlacementMode.Custom);
        ToolTip.SetCustomPopupPlacementCallback(explained, Place);
    }

    private static void Seen(TopLevel window, PointerEventArgs e)
    {
        var root = TopOf(window);

        Root.SetTarget(root);
        pointer = e.GetPosition(root);
    }

    /// <summary>What the window's whole tree hangs from, which a tip's anchor is measured against.</summary>
    private static Visual TopOf(Visual visual) => visual.GetVisualAncestors().LastOrDefault() ?? visual;

    private static void Place(CustomPopupPlacement tip)
    {
        // Opened by a script or a key, with no pointer in this window: beside the control it explains.
        var at = Root.TryGetTarget(out var root) && root == TopOf(tip.Target)
            ? new Rect(pointer, new Size(1, 1))
            : tip.AnchorRectangle;

        tip.AnchorRectangle = new Rect(at.X, at.Y - Above, at.Width, at.Height + Above + Below);
        tip.Anchor = PopupAnchor.BottomLeft;
        tip.Gravity = PopupGravity.BottomRight;
        tip.Offset = default;
    }
}
