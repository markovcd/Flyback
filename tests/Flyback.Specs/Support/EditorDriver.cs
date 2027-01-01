using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Flyback.Core.Graph;
using Flyback.Editor;
using Flyback.Editor.Assist;
using Flyback.Editor.Bars;
using Flyback.Editor.Canvas;
using Flyback.Editor.Capture;
using Flyback.Editor.Composition;
using Flyback.Editor.Controls;
using Flyback.Editor.Files;
using Flyback.Editor.Hubs;
using Flyback.Editor.Inspect;
using Flyback.Editor.Keys;
using Flyback.Editor.Knobs;
using Flyback.Editor.Notices;
using Flyback.Editor.Shell;
using Flyback.Editor.Site;
using Flyback.Editor.Tutorials;
using Flyback.Editor.Windows;
using Flyback.Engine.Compile;
using Flyback.Engine.Tutorials;
using Flyback.Host;
using Flyback.Ui.Controls;
using Flyback.Ui.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Flyback.Specs.Support;

/// <summary>
/// The editor as somebody has it open: its window, built by the editor's own
/// container (ADR-0150), holding the scenario's patch and answering the keys a
/// person presses. Headless, so there is no screen and nothing to click by hand.
/// </summary>
/// <remarks>
/// Opened the first time a step asks for it, on the patch the scenario has built
/// by then, and closed with the scenario. Every step that touches it runs on the
/// one UI thread the session keeps, and hands the patch the editor now holds back
/// to <see cref="PatchContext"/>, so the screen and the speakers are checked
/// against what is on the canvas. Scenarios that open it take their
/// <see cref="HeadlessTurn"/>, so in a parallel run their durations are mostly
/// waiting: one takes a tenth of a second or so on its own, after the first window's two.
/// </remarks>
public sealed class EditorDriver(PatchContext context, HeadlessTurn turn) : HeadlessWindow(turn)
{
    /// <summary>How many turns the UI thread is given after a step, enough for a clipboard's round trip.</summary>
    private const int Turns = 4;

    private ServiceProvider? provider;

    private readonly List<string> said = [];

    /// <summary>Everything the canvas has said since the window opened.</summary>
    public IReadOnlyList<string> Said => said;

    /// <summary>What is selected on the canvas, as the editor holds it now.</summary>
    internal IReadOnlyList<NodeInstance> Selected => Read(canvas => canvas.Selection.Nodes);

    /// <summary>The window's title: the document's name, then the program's.</summary>
    public string Title => ReadWindow(open => open.Title ?? string.Empty);

    /// <summary>Whether the title says there is work to lose.</summary>
    public bool Unsaved => Read(_ => Shown!.Title?.EndsWith('•') == true);

    /// <summary>Whether the toolbar's undo has anything to take back.</summary>
    public bool CanUndo => Read(canvas => canvas.History.CanUndo);

    /// <summary>
    /// Where the editor keeps and looks for unsaved work, and whether it opens on the
    /// scenario's patch. Said before anything opens it.
    /// </summary>
    public EditorSetup Setup { get; set; } = new();

    /// <summary>Swaps any of the editor's services for the scenario's own. Said before anything opens it.</summary>
    public Action<IServiceCollection>? Services { get; set; }

    /// <summary>Whether the window opens on the scenario's patch, rather than on whatever it starts with itself.</summary>
    public bool OnThePatch { get; set; } = true;

    /// <summary>The size the window opens at, where it is not the one it starts at itself.</summary>
    public Size? Screen { get; set; }

    /// <summary>Opens the window, if it is not open already.</summary>
    public void Open() => Do(_ => { });

    /// <summary>The question up over the window, as its words, or null while there is none.</summary>
    public string? Asking => ReadWindow(open =>
        open.GetVisualDescendants().OfType<ModalOverlay>().FirstOrDefault() is { } dialog
            ? string.Join(" ", dialog.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text))
            : null);

    /// <summary>The preset the toolbar says is on the canvas, or null for a document that is none.</summary>
    public string? Showing => ReadWindow(open => (Presets(open).SelectedItem as PatchPreset)?.Name);

    /// <summary>Whether the file and preset controls can replace the patch.</summary>
    public bool CanOpenPatch => ReadWindow(open =>
        Named<Button>(open, "open").IsEnabled
        && Named<Button>(open, "presets-glyph").IsEnabled
        && !Presets(open).IsEnabled);

    /// <summary>Starts the recording state the editor's toolbar and close guard respond to.</summary>
    public void BeginRecording() => DoWindow((_, _) =>
    {
        Service<RecordingState>().SetRunning(true);
        Service<TakeRecording>().Mark();
    });

    /// <summary>Puts the assistant mid-turn, as the panel does while a message is being answered.</summary>
    public void AssistantStartsWorking() =>
        DoWindow((_, _) => Service<AssistantConversation>().Working = true);

    /// <summary>Tries the window close action and says whether the window remained open.</summary>
    public bool TryClose() => ReadWindow(open =>
    {
        open.Close();
        return open.IsVisible;
    });

    /// <summary>Everything the window's report line has said.</summary>
    public IReadOnlyList<string> Reported => ReadWindow(open => open.GetVisualDescendants().OfType<ReportLine>().Single().History);

    /// <summary>Picks a preset from the toolbar's list, which is where the gallery's tiles land too.</summary>
    public void PickPreset(string name) =>
        DoWindow((open, _) =>
        {
            var presets = Presets(open);
            var row = presets.ItemsSource!.Cast<object>().ToList().FindIndex(item => item is PatchPreset preset && preset.Name == name);

            presets.SelectedIndex = row >= 0 ? row : throw new InvalidOperationException($"No preset called {name}.");
        });

    /// <summary>Answers the question up over the window with the button so labeled.</summary>
    public void Answer(string label) =>
        DoWindow((open, _) =>
        {
            var dialog = open.GetVisualDescendants().OfType<ModalOverlay>().Single();

            UiTest.Press(dialog.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == label));
        });

    /// <summary>Drags a wire out of a module's output and lets it go over bare canvas, low on the left.</summary>
    public void DropWireFrom(Guid node, int output) =>
        DoWindow((open, canvas) =>
        {
            var from = canvas.TranslatePoint(
                canvas.GraphToScreen.Transform(NodeGeometry.OutputPort(canvas.History.Patch.Find(node)!, output)), open)!.Value;
            var bare = canvas.TranslatePoint(new Point(40, canvas.Bounds.Height - 40), open)!.Value;

            open.MouseDown(from, MouseButton.Left);
            open.MouseMove(bare);
            open.MouseUp(bare, MouseButton.Left);
        });

    /// <summary>Ctrl+drags a wire off one output and lets it go over another, or over the same one to put it back.</summary>
    public void LiftWire(Guid from, int output, Guid onto, int ontoOutput) =>
        DoWindow((open, canvas) =>
        {
            var patch = canvas.History.Patch;
            var start = OnWindow(open, canvas, NodeGeometry.OutputPort(patch.Find(from)!, output));
            var end = OnWindow(open, canvas, NodeGeometry.OutputPort(patch.Find(onto)!, ontoOutput));

            open.MouseDown(start, MouseButton.Left, RawInputModifiers.Control);
            open.MouseMove(end, RawInputModifiers.Control);
            open.MouseUp(end, MouseButton.Left, RawInputModifiers.Control);
        });

    /// <summary>Carries a module by its title bar to a point of the patch, with <paramref name="modifiers"/> held throughout.</summary>
    public void Carry(Guid node, Point to, RawInputModifiers modifiers = RawInputModifiers.None) =>
        DoWindow((open, canvas) =>
        {
            var found = canvas.History.Patch.Find(node)!;
            var from = OnWindow(open, canvas, new Point(found.X + NodeGeometry.Width / 2, found.Y + NodeGeometry.HeaderHeight / 2));
            var end = OnWindow(open, canvas, to);

            open.MouseDown(from, MouseButton.Left, modifiers);
            open.MouseMove(end, modifiers);
            open.MouseUp(end, MouseButton.Left, modifiers);
        });

    /// <summary>How bright the canvas under the module was before it was picked up.</summary>
    private int restingBrightness;

    /// <summary>Presses a module by its title bar and holds the button down, as the first moment of carrying it.</summary>
    public void PickUp(Guid node) =>
        DoWindow((open, canvas) =>
        {
            var found = canvas.History.Patch.Find(node)!;

            restingBrightness = BrightnessUnder(open, canvas, found);
            open.MouseDown(OnWindow(open, canvas, new Point(found.X + NodeGeometry.Width / 2, found.Y + NodeGeometry.HeaderHeight / 2)), MouseButton.Left);
        });

    /// <summary>Whether the canvas under a module is darker than it was before the module was picked up.</summary>
    public bool ShadowUnder(Guid node) =>
        Run(() =>
        {
            Settle();

            return BrightnessUnder(Window(), Canvas(), Canvas().History.Patch.Find(node)!) < restingBrightness;
        });

    /// <summary>The summed brightness of the strip of canvas just under a module, as the window drew it.</summary>
    private static int BrightnessUnder(MainWindow open, NodeEditor canvas, NodeInstance module)
    {
        var bounds = canvas.Geometry.Bounds(module, NodeCatalog.BuiltIn.Require(module.TypeId));
        var from = OnWindow(open, canvas, new Point(bounds.X + 10, bounds.Bottom + 3));
        var to = OnWindow(open, canvas, new Point(bounds.X + 40, bounds.Bottom + 8));

        using var frame = open.CaptureRenderedFrame() ?? throw new InvalidOperationException("the window rendered nothing");
        using var locked = frame.Lock();

        var bytes = new byte[locked.RowBytes * locked.Size.Height];
        System.Runtime.InteropServices.Marshal.Copy(locked.Address, bytes, 0, bytes.Length);

        var sum = 0;

        for (var y = (int)from.Y; y < (int)to.Y; y++)
            for (var x = (int)from.X; x < (int)to.X; x++)
            {
                var at = y * locked.RowBytes + x * 4;

                sum += bytes[at] + bytes[at + 1] + bytes[at + 2];
            }

        return sum;
    }

    /// <summary>Drags <paramref name="button"/> from one point of the patch to another, in one move.</summary>
    public void DragCanvas(Point from, Point to, MouseButton button) =>
        DoWindow((open, canvas) =>
        {
            var start = OnWindow(open, canvas, from);
            var end = OnWindow(open, canvas, to);

            open.MouseDown(start, button);
            open.MouseMove(end);
            open.MouseUp(end, button);
        });

    /// <summary>Turns the wheel, or scrolls two fingers on a trackpad, over a point of the patch.</summary>
    public void Scroll(Point graph, Vector notches, RawInputModifiers held = RawInputModifiers.None) =>
        DoWindow((open, canvas) => open.MouseWheel(OnWindow(open, canvas, graph), notches, held));

    /// <summary>Spreads two fingers on a trackpad over a point of the patch, or pinches them for less than 0.</summary>
    public void Pinch(Point graph, double magnification) =>
        DoWindow((open, canvas) =>
        {
            var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, isPrimary: true);
            var properties = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.Other);

            canvas.RaiseEvent(new PointerDeltaEventArgs(
                InputElement.PointerTouchPadGestureMagnifyEvent, canvas, pointer, open, OnWindow(open, canvas, graph), 1_000, properties, KeyModifiers.None, new Vector(magnification, magnification)));
        });

    /// <summary>Drags the well of an input's value up by <paramref name="up"/> pixels with the left button, in a few moves.</summary>
    public void DragWell(Guid node, int port, double up) =>
        DoWindow((open, canvas) =>
        {
            var from = OnWindow(open, canvas, Well(canvas, node, port));

            open.MouseDown(from, MouseButton.Left);
            for (var i = 1; i <= 4; i++) open.MouseMove(from - new Point(0, up * i / 4));
            open.MouseUp(from - new Point(0, up), MouseButton.Left);
        });

    /// <summary>Presses the well of an input's value and drags it up, keeping the button down.</summary>
    public void HoldWell(Guid node, int port, double up) =>
        DoWindow((open, canvas) =>
        {
            var from = OnWindow(open, canvas, Well(canvas, node, port));

            heldAt = from - new Point(0, up);
            open.MouseDown(from, MouseButton.Left);
            open.MouseMove(heldAt.Value);
        });

    /// <summary>Lets go of a well held by <see cref="HoldWell"/>.</summary>
    public void LetGoOfWell() =>
        DoWindow((open, _) => open.MouseUp(heldAt ?? throw new InvalidOperationException("no well is held"), MouseButton.Left));

    private Point? heldAt;

    /// <summary>The input whose turn the card over the canvas is showing, and its name; null with no card up.</summary>
    public (Guid Node, string Name)? TurnCard => Read(canvas =>
        canvas.Dial.Reading is var (pick, turn) ? (pick.Node, turn.Name) : ((Guid, string)?)null);

    /// <summary>How opaque a module's fill is drawn, which over the picture lets it through.</summary>
    public double FillOpacity(Guid node) => Read(canvas => canvas.FillOpacity(node));

    /// <summary>Whether an input is drawn faint, as one its module's formula never reads.</summary>
    public bool InputIdle(Guid node, int port) =>
        Read(canvas => canvas.History.Patch.Find(node) is { } found && ModuleFace.Idle(MathModules.FormulaOf(found), port));

    /// <summary>Whether an input's value sits in a well on the canvas.</summary>
    public bool HasWell(Guid node, int port) =>
        Read(canvas => canvas.History.Patch.Find(node) is { } found
            && ValueWell.Has(canvas.History.Patch, found, NodeCatalog.BuiltIn.Require(found.TypeId), port));

    /// <summary>The lines of the list of knobs dropped from a socket, or none while it is shut.</summary>
    public IReadOnlyList<string> KnobList => Read(canvas => canvas.KnobChoice.Rows.Select(row => row.Text).ToList());

    /// <summary>Picks the line of the list of knobs that reads <paramref name="text"/>, with the arrows and Enter.</summary>
    public void PickFromKnobList(string text)
    {
        var index = KnobList.ToList().FindIndex(line => line.Contains(text, StringComparison.Ordinal));
        if (index < 0) throw new InvalidOperationException($"no line of the list of knobs reads '{text}'");

        while (Read(canvas => canvas.KnobChoice.Index) != index) Press(PhysicalKey.ArrowDown);
        Press(PhysicalKey.Enter);
    }

    /// <summary>The name of the panel knob an input follows, or null where it follows none.</summary>
    public string? KnobOf(Guid node, int port) => Read(canvas =>
        ControlMap.Of(canvas.History.Patch.Find(node)!, port) is { } link ? canvas.History.Patch.Control(link.Control)?.Name : null);

    /// <summary>The value the panel knob an input follows gives it, or null where it follows none.</summary>
    public float? KnobReading(Guid node, int port) => Read(canvas =>
        ControlMap.Of(canvas.History.Patch.Find(node)!, port) is { } link && canvas.History.Patch.Control(link.Control) is { } knob
            ? link.At(knob.Value)
            : (float?)null);

    /// <summary>Clicks the well of an input's value, which gives it the keys.</summary>
    public void ClickWell(Guid node, int port) =>
        DoWindow((open, canvas) =>
        {
            var at = OnWindow(open, canvas, Well(canvas, node, port));

            open.MouseDown(at, MouseButton.Left);
            open.MouseUp(at, MouseButton.Left);
        });

    /// <summary>Types text into whatever on the canvas is taking it.</summary>
    public void TypeOnCanvas(string text) => DoWindow((open, _) => open.KeyTextInput(text));

    /// <summary>Clicks the well of an input's value with Alt held.</summary>
    public void AltClickWell(Guid node, int port) =>
        DoWindow((open, canvas) =>
        {
            var at = OnWindow(open, canvas, Well(canvas, node, port));

            open.MouseDown(at, MouseButton.Left, RawInputModifiers.Alt);
            open.MouseUp(at, MouseButton.Left, RawInputModifiers.Alt);
        });

    /// <summary>The middle of an input's well, on its module or on the edge of the shut box it is in.</summary>
    private static Point Well(NodeEditor canvas, Guid node, int port) =>
        canvas.Selection.Scene.RowOf(node, port) is var (bounds, socket)
            ? ValueWell.At(bounds, socket).Center
            : throw new InvalidOperationException("that input has no row on the canvas");

    /// <summary>Right-clicks a point of the patch, which over bare canvas or an open group opens the list of modules.</summary>
    public void RightClick(Point at) =>
        DoWindow((open, canvas) =>
        {
            var point = OnWindow(open, canvas, at);

            open.MouseDown(point, MouseButton.Right);
            open.MouseUp(point, MouseButton.Right);
        });

    /// <summary>
    /// Puts a finger down at each start, a point on the canvas's own control, moves them
    /// all to their ends together in a few steps, and lifts them in the order they went down.
    /// </summary>
    public void Touch(params (Point From, Point To)[] fingers) =>
        DoWindow((_, canvas) =>
        {
            const int steps = 8;

            var pointers = fingers.Select(_ => new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, false)).ToArray();
            ulong time = 1_000;

            for (var i = 0; i < fingers.Length; i++) canvas.Fingers.Down(canvas, pointers[i], fingers[i].From, time += 10);

            for (var step = 1; step <= steps; step++)
                for (var i = 0; i < fingers.Length; i++)
                    canvas.Fingers.Move(canvas, pointers[i], fingers[i].From + (fingers[i].To - fingers[i].From) * step / steps);

            for (var i = 0; i < fingers.Length; i++) canvas.Fingers.Up(canvas, pointers[i], fingers[i].To, time += 10);
        });

    /// <summary>Holds a finger still at a point of the patch until it is the right button, and lifts it.</summary>
    public void HoldFinger(Point graph) =>
        DoWindow((_, canvas) =>
        {
            var finger = new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true);
            var at = canvas.GraphToScreen.Transform(graph);

            canvas.Fingers.Down(canvas, finger, at, 1_000);
            canvas.Fingers.Held();
            canvas.Fingers.Up(canvas, finger, at, 1_000 + (ulong)Fingers.HoldTime.TotalMilliseconds);
        });

    private static Point OnWindow(MainWindow open, NodeEditor canvas, Point graph) =>
        canvas.TranslatePoint(canvas.GraphToScreen.Transform(graph), open)!.Value;

    /// <summary>Whether the open list of modules has its filter box holding the keyboard.</summary>
    public bool ListTakesKeys => ReadWindow(open =>
        (open.GetVisualDescendants().OfType<ModulePalette>().FirstOrDefault()
            ?? throw new InvalidOperationException("no list of modules is open"))
        .GetVisualDescendants().OfType<TextBox>().First().IsFocused);

    /// <summary>Taps a finger on a point of the patch.</summary>
    public void TapFinger(Point graph) =>
        DoWindow((_, canvas) =>
        {
            var finger = new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true);
            var at = canvas.GraphToScreen.Transform(graph);

            canvas.Fingers.Down(canvas, finger, at, 1_000);
            canvas.Fingers.Up(canvas, finger, at, 1_050);
        });

    /// <summary>Taps a finger twice in quick succession on a point of the patch.</summary>
    public void DoubleTapFinger(Point graph) =>
        DoWindow((_, canvas) =>
        {
            var at = canvas.GraphToScreen.Transform(graph);

            foreach (var time in (ulong[])[3_000, 3_200])
            {
                var finger = new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true);

                canvas.Fingers.Down(canvas, finger, at, time);
                canvas.Fingers.Up(canvas, finger, at, time + 50);
            }
        });

    /// <summary>Whether the canvas shows modules as their names alone, zoomed out past reading their rows.</summary>
    public bool Overview => Read(canvas => canvas.View.Overview);

    /// <summary>Where the middle of a module is on the canvas, in the canvas's own pixels.</summary>
    public Point OnScreen(NodeInstance node) => Read(canvas => canvas.View.OnScreen(canvas.Selection.Scene.Footprint(node)).Center);

    /// <summary>The size of the canvas, in its own pixels.</summary>
    public Size CanvasSize => Read(canvas => canvas.Bounds.Size);

    /// <summary>Taps a finger on the well of an input's value, which shows the step bar.</summary>
    public void TapWell(Guid node, int port) => TapFinger(Read(canvas => Well(canvas, node, port)));

    /// <summary>Taps a finger on the step bar's button labeled <paramref name="label"/>.</summary>
    public void TapStepButton(string label) =>
        DoWindow((_, canvas) =>
        {
            var finger = new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true);
            var at = canvas.StepBar.Center(label) ?? throw new InvalidOperationException($"no step bar shows '{label}'");

            canvas.Fingers.Down(canvas, finger, at, 5_000);
            canvas.Fingers.Up(canvas, finger, at, 5_050);
        });

    /// <summary>Zooms the view as far out as it goes, about the middle of the canvas.</summary>
    public void ZoomAllTheWayOut() =>
        Do(canvas => canvas.View.ZoomAt(new Point(canvas.Bounds.Width / 2, canvas.Bounds.Height / 2), -100));

    /// <summary>The names of the toolbar's shown buttons that are not wholly inside the window.</summary>
    public IReadOnlyList<string?> ToolbarButtonsOffScreen => ReadWindow(open =>
        Service<Toolbar>().View.GetVisualDescendants().OfType<Button>()
            .Where(b => b.IsEffectivelyVisible && !Inside(open, b))
            .Select(b => b.Name)
            .ToList());

    /// <summary>How many rows the toolbar's shown buttons stand in, counted by their middles, since a named button stands taller.</summary>
    public int ToolbarRows => ReadWindow(_ =>
    {
        var bar = Service<Toolbar>().View;

        return bar.GetVisualDescendants().OfType<Button>()
            .Where(b => b.IsEffectivelyVisible)
            .Select(b => Math.Round(b.TranslatePoint(new Point(0, b.Bounds.Height / 2), bar)!.Value.Y / 10))
            .Distinct()
            .Count();
    });

    /// <summary>Whether the toolbar's buttons print their names under their symbols.</summary>
    public bool ToolbarNamesShown => ReadWindow(_ => Service<Toolbar>().Overflow.LegendsShown);

    /// <summary>What the toolbar's menu offers, in order, or nothing while the menu's button is hidden.</summary>
    public IReadOnlyList<string> ToolbarMenu => ReadWindow(_ =>
    {
        var overflow = Service<Toolbar>().Overflow;

        if (!overflow.More.IsEffectivelyVisible) return [];

        var items = OpenToolbarMenu(overflow);

        overflow.More.Flyout!.Hide();
        return items.Select(item => item.Header as string ?? string.Empty).ToList();
    });

    /// <summary>Picks the item so labeled from the toolbar's menu, and lets whatever it opens come up.</summary>
    public void PickFromToolbarMenu(string label) =>
        DoWindow((open, _) =>
        {
            var item = OpenToolbarMenu(Service<Toolbar>().Overflow).SingleOrDefault(item => item.Header as string == label)
                       ?? throw new InvalidOperationException($"the toolbar's menu has no {label}");

            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

            for (var turn = 0; turn < 20 && !open.GetVisualDescendants().OfType<ModalOverlay>().Any(); turn++)
                Dispatcher.UIThread.RunJobs();
        });

    /// <summary>The menus along the top of the window, or nothing while it has no menu bar.</summary>
    public IReadOnlyList<string> MenuBar => ReadWindow(open =>
    {
        var bar = open.GetVisualDescendants().OfType<NativeMenuBar>().Single();

        return bar.IsEffectivelyVisible
            ? bar.GetVisualDescendants().OfType<MenuItem>().Select(item => item.Header as string ?? string.Empty).ToList()
            : [];
    });

    /// <summary>Opens the menu so titled on the window's menu bar and clicks the item so labeled.</summary>
    public void ChooseFromMenuBar(string menu, string label) =>
        DoWindow((open, _) =>
        {
            var title = open.GetVisualDescendants().OfType<NativeMenuBar>().Single()
                .GetVisualDescendants().OfType<MenuItem>().Single(item => item.Header as string == menu);

            title.Open();
            Dispatcher.UIThread.RunJobs();

            var item = Enumerable.Range(0, title.ItemCount).Select(title.ContainerFromIndex).OfType<MenuItem>()
                           .SingleOrDefault(item => item.Header as string == label)
                       ?? throw new InvalidOperationException($"the {menu} menu has no {label}");

            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        });

    /// <summary>Whether the settings are up over the window.</summary>
    public bool SettingsUp => ReadWindow(open =>
        open.GetVisualDescendants().OfType<TabControl>().Any(tabs => tabs.Name == "settingsTabs"));

    /// <summary>Opens the toolbar's menu and reads the items it shows, as drawn in its popup.</summary>
    private static List<MenuItem> OpenToolbarMenu(ToolbarOverflow overflow)
    {
        var menu = (MenuFlyout)overflow.More.Flyout!;

        menu.ShowAt(overflow.More);
        Dispatcher.UIThread.RunJobs();

        if (!menu.IsOpen) throw new InvalidOperationException("the toolbar's menu did not open");

        // Only an item laid out in the open popup is one a finger can reach.
        return menu.Items.OfType<MenuItem>().Where(item => TopLevel.GetTopLevel(item) is not null).ToList();
    }

    /// <summary>The names of the transport row's shown buttons, left to right.</summary>
    public IReadOnlyList<string?> TransportButtons => ReadWindow(_ =>
        Service<TransportRow>().View.GetVisualDescendants().OfType<Button>()
            .Where(b => b.IsEffectivelyVisible)
            .Select(b => b.Name)
            .ToList());

    /// <summary>The names of the transport row's shown buttons that are not wholly inside the window, or smaller than a finger.</summary>
    public IReadOnlyList<string?> TransportButtonsOutOfReach => ReadWindow(open =>
        Service<TransportRow>().View.GetVisualDescendants().OfType<Button>()
            .Where(b => b.IsEffectivelyVisible
                        && (!Inside(open, b) || b.Bounds.Width < TransportRow.Reach || b.Bounds.Height < TransportRow.Reach))
            .Select(b => b.Name)
            .ToList());

    /// <summary>How wide the seek bar is laid out.</summary>
    public double SeekBarWidth => ReadWindow(open => SeekBar(open).Bounds.Width);

    /// <summary>Whether the transport row is shown, and whether the playhead line standing in for it is.</summary>
    public (bool Row, bool Line) TransportShown => ReadWindow(open =>
        (Named<Border>(open, "transport").IsEffectivelyVisible, Service<TransportRow>().Seek.Line.IsEffectivelyVisible));

    /// <summary>Whether what the transport row folds away while narrow is on the screen, behind its button or in the row.</summary>
    public bool LengthOnScreen => ReadWindow(open =>
        open.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(b => b.Name == "seekLength") is { IsEffectivelyVisible: true } box
        && Inside(open, box));

    /// <summary>Opens what the narrow transport row keeps behind its button.</summary>
    public void OpenTransportMore() =>
        DoWindow((open, _) =>
        {
            var more = Named<Button>(open, "transport-more");

            (more.Flyout ?? throw new InvalidOperationException("the transport row's button opens nothing")).ShowAt(more);
        });

    /// <summary>How tall the canvas is laid out.</summary>
    public double CanvasHeight => Read(canvas => canvas.Bounds.Height);

    /// <summary>Presses a finger on the seek bar where <paramref name="from"/> falls, slides it to <paramref name="to"/>, and lifts it.</summary>
    public void SlideFingerAlongSeekBar(double from, double to) =>
        DoWindow((open, _) =>
        {
            var bar = SeekBar(open);
            var finger = new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true);
            var down = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
            var moving = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other);
            var up = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);
            Point On(double seconds) => bar.TranslatePoint(bar.At(seconds), open)!.Value;

            bar.RaiseEvent(new PointerPressedEventArgs(bar, finger, open, On(from), 1_000, down, KeyModifiers.None));

            for (var step = 1; step <= 4; step++)
                bar.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, bar, finger, open, On(from + (to - from) * step / 4), 1_000 + (ulong)step * 10, moving, KeyModifiers.None));

            bar.RaiseEvent(new PointerReleasedEventArgs(bar, finger, open, On(to), 1_100, up, KeyModifiers.None, MouseButton.Left));
        });

    /// <summary>
    /// Holds a finger on the button named <paramref name="name"/> until it counts as held,
    /// then lifts it: landing on its glyph, which takes the finger as a touch screen's does.
    /// </summary>
    public void HoldFingerOn(string name) =>
        DoWindow((open, _) =>
        {
            var button = Named<Button>(open, name);
            var at = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), open)!.Value;
            var under = button.Content as Control ?? button;
            var finger = new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true);
            var down = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
            var up = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);

            finger.Capture(under);
            under.RaiseEvent(new PointerPressedEventArgs(under, finger, open, at, 1_000, down, KeyModifiers.None));
            Service<TouchTips>().Held();
            under.RaiseEvent(new PointerReleasedEventArgs(under, finger, open, at, 1_000 + (ulong)TouchTips.HoldTime.TotalMilliseconds, up, KeyModifiers.None, MouseButton.Left));
        });

    /// <summary>The tip a held finger has up, or null while none is.</summary>
    public string? TipUp => ReadWindow(_ => Service<TouchTips>().Open is { } open ? ToolTip.GetTip(open) as string : null);

    /// <summary>Whether the toggle named <paramref name="name"/> is pressed in.</summary>
    public bool PressedIn(string name) => ReadWindow(open => Named<ToggleButton>(open, name).IsChecked == true);

    /// <summary>Whether the button the module panel names <paramref name="name"/> is shown and wholly inside the window.</summary>
    public bool PanelButtonOnScreen(string name) => ReadWindow(open =>
        open.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == name) is { IsEffectivelyVisible: true } button
        && Inside(open, button));

    /// <summary>Presses the button the module panel names <paramref name="name"/>.</summary>
    public void PressPanelButton(string name) =>
        DoWindow((open, _) =>
            UiTest.Press(Named<Button>(open, name)));

    /// <summary>Opens the plugins window from the toolbar, on its Packs tab.</summary>
    public void OpenPacksTab() =>
        DoWindow((open, _) =>
        {
            UiTest.Press(Named<Button>(open, "plugins"));

            // The window is put up once the plugins folder has been read, on a later turn than the click.
            UiTest.Pump(() => open.GetVisualDescendants().OfType<TabControl>().Any(tabs => tabs.Name == "pluginTabs"), open);

            Named<TabControl>(open, "pluginTabs").SelectedItem = Named<TabItem>(open, "packsTab");
        });

    /// <summary>Every line of words the packs page shows, in its own window or the plugins window's tab.</summary>
    public IReadOnlyList<string> PacksWindowText => ReadWindow(open => (IReadOnlyList<string>)[..
        Named<StackPanel>(open, "packsPage").GetVisualDescendants().OfType<TextBlock>()
            .Where(line => line.IsEffectivelyVisible)
            .Select(line => line.Text ?? string.Empty)]);

    /// <summary>The words a panel button shows, all of them together.</summary>
    public string PanelButtonText(string name) => ReadWindow(open =>
        string.Join(" ", Named<Button>(open, name).GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text)));

    /// <summary>Makes a randomize reach anywhere and land at once, on a seeded die.</summary>
    public void RandomizeAtOnce() =>
        DoWindow((_, _) =>
        {
            Service<Editor.Settings.OutputSettingRepository>().Current.Randomize = new RandomizeSettings { Amount = 1, GlideSeconds = 0 };
            Service<Editor.Knobs.KnobRandomizer>().Random = new Random(1);
        });

    /// <summary>Makes a module roll reach anywhere on each knob, on a seeded die.</summary>
    public void RollModulesOnASeededDie() =>
        DoWindow((_, _) =>
        {
            Service<Editor.Settings.OutputSettingRepository>().Current.Randomize = new RandomizeSettings { Amount = 1, GlideSeconds = 0 };
            Service<Editor.Knobs.ModuleDie>().Random = new Random(1);
        });

    /// <summary>Where an input of a module on the canvas is set.</summary>
    public float InputOf(Guid node, int port) => Read(canvas => canvas.History.Patch.Find(node)!.InputValues[port]);

    /// <summary>
    /// Presses the switch or the button the knob panel calls <paramref name="name"/>
    /// with the mouse, and lets it go unless <paramref name="hold"/>.
    /// </summary>
    public void PressPanelSwitch(string name, bool hold = false) =>
        DoWindow((open, canvas) =>
        {
            var at = PanelSwitchAt(open, canvas, name);

            open.MouseDown(at, MouseButton.Left);
            if (!hold) open.MouseUp(at, MouseButton.Left);
        });

    /// <summary>Lets go of the button the knob panel calls <paramref name="name"/>.</summary>
    public void LetGoOfPanelSwitch(string name) =>
        DoWindow((open, canvas) => open.MouseUp(PanelSwitchAt(open, canvas, name), MouseButton.Left));

    private static Point PanelSwitchAt(MainWindow open, NodeEditor canvas, string name)
    {
        var index = canvas.History.Patch.Controls!.FindIndex(control => control.Name == name);
        var played = open.GetVisualDescendants().OfType<ControlsPanel>().Single()
            .GetVisualDescendants().Where(control => control is Knob or PanelSwitch).Cast<Control>().ElementAt(index);

        played.ShouldBeOfType<PanelSwitch>();

        return played.TranslatePoint(new Point(played.Bounds.Width / 2, played.Bounds.Height / 2), open)!.Value;
    }

    /// <summary>Where the editor's panel knob called <paramref name="name"/> rests.</summary>
    public float KnobAt(string name) => Read(canvas => canvas.History.Patch.Controls!.Single(control => control.Name == name).Value);

    /// <summary>What the module panel says, all its words together.</summary>
    public string PanelText => ReadWindow(open =>
        string.Join(" ", Named<StackPanel>(open, "inspector")
            .GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text)));

    /// <summary>Whether the shortcut group the empty panel calls <paramref name="title"/> shows its rows.</summary>
    public bool ShortcutGroupOpen(string title) => ReadWindow(open =>
        Named<Button>(open, "shortcuts:" + title).Parent is Panel { Children: [_, { IsVisible: true }] });

    /// <summary>Presses the heading of the shortcut group the empty panel calls <paramref name="title"/>.</summary>
    public void PressShortcutGroup(string title) =>
        DoWindow((open, _) =>
            UiTest.Press(Named<Button>(open, "shortcuts:" + title)));

    /// <summary>How wide the report line at the foot of the window is laid out, beside the counts as they stand now.</summary>
    public double ReportWidth => ReadWindow(open =>
    {
        Service<StatusBar>().Update();
        open.UpdateLayout();

        return open.GetVisualDescendants().OfType<ReportLine>().Single().Bounds.Width;
    });

    /// <summary>Opens the preset gallery from the toolbar.</summary>
    public void OpenGallery() =>
        DoWindow((open, _) =>
            UiTest.Press(Named<Button>(open, "presets-glyph")));

    /// <summary>Chooses the open gallery's card for the preset called <paramref name="name"/>.</summary>
    public void ChooseCard(string name) =>
        DoWindow((open, _) => UiTest.Press(Card(open, name)));

    /// <summary>The type of every module on the canvas, as it is now.</summary>
    public IReadOnlyList<string> CanvasTypes => ReadWindow(open => (IReadOnlyList<string>)[.. CanvasIn(open).History.Patch.Nodes.Select(node => node.TypeId)]);

    /// <summary>The name the gallery's column beside the cards describes.</summary>
    public string? Described => ReadWindow(open => Named<TextBlock>(open, "detail-name").Text);

    /// <summary>Presses the gallery's button that opens the chosen card, and waits for the gallery to come down.</summary>
    public void UseChosenCard() =>
        Run(async () =>
        {
            var open = Window();

            UiTest.Press(Named<Button>(open, "use-preset"));

            await Until(() => !open.GetVisualDescendants().OfType<ModalOverlay>().Any(), () => $"the gallery to close. {Situation(open)}");

            context.Replace(Canvas().History.Patch);
            return true;
        });

    /// <summary>Presses the row of the gallery's left column labeled <paramref name="label"/>.</summary>
    public void PressGalleryRow(string label) =>
        DoWindow((open, _) => UiTest.Press(open.GetVisualDescendants().OfType<Button>()
            .Single(b => b.Name == "filter-row" && (string)b.Tag! == label)));

    /// <summary>Whether the row of the gallery's left column labeled <paramref name="label"/> stands pressed.</summary>
    public bool GalleryRowPressed(string label) => ReadWindow(open => open.GetVisualDescendants().OfType<Button>()
        .Single(b => b.Name == "filter-row" && (string)b.Tag! == label).Classes.Contains("pressed"));

    /// <summary>The presets whose cards the open gallery shows, once every card has said what it works with.</summary>
    public IReadOnlyList<string> CardsShown =>
        Run(async () =>
        {
            var open = Window();
            var cards = open.GetVisualDescendants().OfType<Button>().Where(b => b.Name == "tile").ToList();

            await Until(
                () => cards.All(card => Named<StackPanel>(card, "badges").Children.Count > 0),
                () => $"every card to say what it works with. {Situation(open)}");

            return (IReadOnlyList<string>)[.. cards.Where(card => card.IsEffectivelyVisible).Select(card => ((PatchPreset)card.Tag!).Name)];
        });

    private static Button Card(MainWindow open, string name) =>
        open.GetVisualDescendants().OfType<Button>().SingleOrDefault(b => b.Name == "tile" && ((PatchPreset)b.Tag!).Name == name)
        ?? throw new InvalidOperationException($"the gallery has no card for {name}");

    /// <summary>Whether the open preset gallery has a section for the preset site.</summary>
    public bool GalleryListsSite => ReadWindow(open =>
        open.GetVisualDescendants().OfType<Control>().Any(c => c.Name == "site-presets"));

    /// <summary>Whether the open preset gallery has the card to start from a prompt.</summary>
    public bool GalleryOffersPrompt => ReadWindow(open =>
        open.GetVisualDescendants().OfType<Control>().Any(c => c.Name == "prompt-card"));

    /// <summary>Types an idea into the gallery's prompt card.</summary>
    public void TypePrompt(string idea) =>
        DoWindow((open, _) => Named<TextBox>(open, "prompt-text").Text = idea);

    /// <summary>Presses Start on the prompt card and waits until <paramref name="sent"/> says the assistant has the prompt.</summary>
    public void StartPrompt(Func<bool> sent) =>
        Run(async () =>
        {
            var open = Window();

            UiTest.Press(Named<Button>(open, "start-prompt"));

            await Until(sent, () => $"the prompt to reach the assistant. {Situation(open)}");

            context.Replace(Canvas().History.Patch);
            return true;
        });

    /// <summary>What the assistant's box holds.</summary>
    public string MessageText => ReadWindow(open => Named<TextBox>(open, "instruction").Text ?? string.Empty);

    /// <summary>The model the assistant's column names under its header.</summary>
    public string AssistantModel => ReadWindow(open => Named<TextBlock>(open, "model").Text ?? string.Empty);

    /// <summary>Types a message into the assistant's box.</summary>
    public void TypeMessage(string message) =>
        DoWindow((open, _) => Named<TextBox>(open, "instruction").Text = message);

    /// <summary>Presses Expand beside the assistant's box and waits for what it holds to change.</summary>
    public void ExpandMessage() =>
        Run(async () =>
        {
            var open = Window();
            var box = Named<TextBox>(open, "instruction");
            var typed = box.Text;

            UiTest.Press(Named<Button>(open, "expand-message"));

            await Until(() => box.Text != typed && !box.IsReadOnly, () => $"the assistant to write the message out. {Situation(open)}");

            return true;
        });

    /// <summary>Presses Expand beside the assistant's box and waits for the box to be free again, whatever it then holds.</summary>
    public void ExpandMessageOnceDone() =>
        Run(async () =>
        {
            var open = Window();
            var box = Named<TextBox>(open, "instruction");

            UiTest.Press(Named<Button>(open, "expand-message"));

            await Until(() => !box.IsReadOnly, () => $"the assistant to finish writing the message out. {Situation(open)}");

            return true;
        });

    /// <summary>Every line of the assistant's transcript, as it is kept.</summary>
    public IReadOnlyList<string> TranscriptLines => ReadWindow(open =>
        open.GetVisualDescendants().OfType<TranscriptView>().Single().Lines.Select(line => line.Text).ToList());

    /// <summary>Opens the assistant's column beside the canvas on <paramref name="conversation"/>, for a step to read.</summary>
    internal AssistantPanel OpenAssistant(string? conversation) => Run(() =>
    {
        var open = Window();
        Service<Reactions>().Raise(new AssistantAsked(true));

        var panel = open.GetVisualDescendants().OfType<AssistantPanel>().Single();
        panel.Open(conversation);
        Settle();

        return panel;
    });

    /// <summary>Every piece of text in the assistant's column, its header's included.</summary>
    internal IReadOnlyList<string> AssistantTexts => ReadWindow(open =>
        (IReadOnlyList<string>)[.. open.GetVisualDescendants().OfType<AssistantPanel>().Single()
            .GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text ?? string.Empty)]);

    /// <summary>Waits for the assistant column's message box to be <paramref name="shown"/> or hidden.</summary>
    internal void WaitForComposer(bool shown) => Run(async () =>
    {
        var open = Window();
        await Until(
            () => Named<Border>(open, "composer").IsEffectivelyVisible == shown,
            () => $"the message box to be {(shown ? "shown" : "hidden")}. {Situation(open)}");
        return true;
    });

    /// <summary>Whether the assistant's column is open beside the canvas.</summary>
    public bool AssistantColumnOpen => ReadWindow(open =>
        open.GetVisualDescendants().OfType<AssistantPanel>().Single().IsVisible);

    /// <summary>Opens the tutorials' column from the toolbar and presses the card of the tutorial called <paramref name="title"/>.</summary>
    public void StartTutorial(string title)
    {
        DoWindow((open, _) => Named<ToggleButton>(open, "tutorial").IsChecked = true);
        DoWindow((open, _) =>
        {
            var tutorial = ShippedTutorials.Find(title) ?? throw new InvalidOperationException($"No tutorial called {title}.");
            UiTest.Press(Named<Button>(open, $"tutorial-{tutorial.Id}"));
        });
    }

    /// <summary>The step the tutorials' column says to do now.</summary>
    public string TutorialStep => ReadWindow(open => Named<TextBlock>(open, "tutorial-step").Text ?? string.Empty);

    /// <summary>What the column says the patch still lacks, or null where it says nothing.</summary>
    public string? TutorialHint => ReadWindow(open =>
        open.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Name == "tutorial-hint")?.Text);

    /// <summary>The steps the column has ticked off, by title.</summary>
    public IReadOnlyList<string> TutorialTicked => ReadWindow(open =>
        UiTest.All<TutorialPanel>(open).Single() is { Taking: { } taking } panel
            ? (IReadOnlyList<string>)[.. taking.Steps.Where((_, i) => panel.Done[i]).Select(s => s.Title)]
            : []);

    /// <summary>Whether the status bar shows the letter and the rule before it.</summary>
    public (bool Letter, bool Rule) StatusBarLetter => ReadWindow(open => (
        Named<Button>(open, "letter").IsVisible,
        Named<TextBlock>(open, "statusRule").IsVisible));

    /// <summary>Whether the open preset gallery's filter box holds the keyboard.</summary>
    public bool GalleryTakesKeys => ReadWindow(open =>
        Named<TextBox>(open, "preset-filter").IsFocused);

    /// <summary>The answers the question up over the window offers, and whether each is wholly inside the window.</summary>
    public IReadOnlyList<(string Label, bool OnScreen)> Answers => ReadWindow(open =>
        open.GetVisualDescendants().OfType<ModalOverlay>().Single()
            .GetVisualDescendants().OfType<Button>()
            .Where(b => b.Content is string)
            .Select(b => ((string)b.Content!, Inside(open, b)))
            .ToList());

    /// <summary>Picks a module by name from the list that is open.</summary>
    public void PickFromList(string name) =>
        DoWindow((open, _) =>
        {
            var list = open.GetVisualDescendants().OfType<ModulePalette>().FirstOrDefault()
                ?? throw new InvalidOperationException("no list of modules is open");

            var entry = list.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == name);

            entry.Focus();
            UiTest.Press(entry);
        });

    /// <summary>
    /// What the module panel says beside the row captioned <paramref name="caption"/>,
    /// or null where it has no such row.
    /// </summary>
    public string? PanelRow(string caption) =>
        ReadWindow(open => Row(open, caption) is var (label, row)
            ? string.Join(" ", row.GetVisualDescendants().OfType<TextBlock>().Where(t => t != label).Select(t => t.Text))
            : null);

    /// <summary>Whether the row captioned <paramref name="caption"/> has a button so named.</summary>
    public bool RowOffers(string caption, string button) =>
        ReadWindow(open => Row(open, caption) is var (_, row) && RowButton(row, button) is not null);

    /// <summary>Presses the button so named on the row captioned <paramref name="caption"/>.</summary>
    public void PressInRow(string caption, string button) =>
        DoWindow((open, _) =>
        {
            var (_, row) = Row(open, caption) ?? throw new InvalidOperationException($"the panel has no row '{caption}'");

            UiTest.Press(RowButton(row, button) ?? throw new InvalidOperationException($"the row '{caption}' has no {button}"));
        });

    /// <summary>What the module panel says the selected module is, beside its name.</summary>
    public string? PanelKind() =>
        ReadWindow(open => open.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Name == "plate-kind")?.Text);

    /// <summary>Renames the one module selected: a double-click on its name on the panel, then typing and Enter.</summary>
    /// <remarks>One turn of the thread from click to Enter, so no other scenario's window takes the focus in between.</remarks>
    public void Rename(string name) =>
        DoWindow((open, _) =>
        {
            var title = Named<TextBlock>(open, "moduleName");
            var at = title.TranslatePoint(new Point(title.Bounds.Width / 2, title.Bounds.Height / 2), open)!.Value;

            open.MouseDown(at, MouseButton.Left);
            open.MouseUp(at, MouseButton.Left);
            open.MouseDown(at, MouseButton.Left);
            open.MouseUp(at, MouseButton.Left);
            Settle();

            var box = open.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(b => b.Classes.Contains(ModulePlate.NameBoxClass))
                ?? throw new InvalidOperationException("the name did not become a box to type into");

            box.Focus();
            box.Text = name;
            open.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            open.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        });

    /// <summary>Opens the settings from the toolbar, on the tab so named.</summary>
    public void OpenSettings(string tab) =>
        DoWindow((open, _) =>
        {
            UiTest.Press(Named<Button>(open, "settings"));

            // The dialog is put up on a later turn than the click.
            for (var turn = 0; turn < 20 && !open.GetVisualDescendants().OfType<ModalOverlay>().Any(); turn++)
                Dispatcher.UIThread.RunJobs();

            Settle();

            var tabs = Named<TabControl>(open, "settingsTabs");

            tabs.SelectedItem = tabs.Items.OfType<TabItem>().Single(item => (item.Header as TextBlock)?.Text == tab);
        });

    /// <summary>Picks the row so worded in the list so named, on the settings window that is up.</summary>
    public void PickSetting(string name, string row) =>
        DoWindow((open, _) => Named<ComboBox>(open, name).SelectedItem = row);

    /// <summary>The colors the editor starts in next time, as the Canvas settings last saved them.</summary>
    public string NextColorScheme => Run(() => Service<CanvasSection>().ColorScheme);

    /// <summary>Points the Decisions tab's For picker at the use so worded, on the settings window that is up.</summary>
    public void PickDecisionUse(string wording) =>
        DoWindow((open, _) => Named<ComboBox>(open, "decisionUse").SelectedItem = wording);

    /// <summary>Types into the box so named on the settings window that is up.</summary>
    public void TypeSetting(string name, string value) =>
        DoWindow((open, _) => Named<TextBox>(open, name).Text = value);

    /// <summary>What the box so named on the settings window that is up holds.</summary>
    public string SettingText(string name) => ReadWindow(open => Named<TextBox>(open, name).Text ?? string.Empty);

    /// <summary>The labels of the switches the page's gear offers, opening its panel.</summary>
    public IReadOnlyList<string> PageSettings => ReadWindow(open =>
    {
        UiTest.Press(Named<Button>(open, "settings"));
        Dispatcher.UIThread.RunJobs();

        return (IReadOnlyList<string>)[.. PageSwitches().Where(box => Ancestors(box).Prepend(box).All(c => c.IsVisible)).Select(box => (string)box.Content!)];
    });

    /// <summary>Ticks or clears the switch so labeled on the page's settings panel, which is open.</summary>
    public void TickOnPage(string label, bool on) =>
        DoWindow((_, _) => PageSwitches().Single(box => box.Content as string == label).IsChecked = on);

    private IEnumerable<CheckBox> PageSwitches() =>
        ((Control)Service<Editor.Composition.PageSettings>().Flyout.Content!).GetLogicalDescendants().OfType<CheckBox>();

    private static IEnumerable<Control> Ancestors(Control control)
    {
        for (var at = control.Parent as Control; at is not null; at = at.Parent as Control) yield return at;
    }

    /// <summary>Ticks or clears the box so labeled on the question up over the window.</summary>
    public void Tick(string label, bool on) =>
        DoWindow((open, _) =>
            open.GetVisualDescendants().OfType<ModalOverlay>().Single()
                .GetVisualDescendants().OfType<CheckBox>().Single(box => box.Content as string == label)
                .IsChecked = on);

    /// <summary>Types a number into the box so named on the question up over the window.</summary>
    public void Type(string name, double value) =>
        DoWindow((open, _) =>
            open.GetVisualDescendants().OfType<ModalOverlay>().Single()
                .GetVisualDescendants().OfType<NumericUpDown>().Single(box => box.Name == name)
                .Value = (decimal)value);

    /// <summary>
    /// Drags the panel knob called <paramref name="name"/> by its name and lets go over
    /// the knob called <paramref name="onto"/>, at <paramref name="across"/> of its width.
    /// </summary>
    public void DropKnob(string name, string onto, double across) =>
        DoWindow((open, _) =>
        {
            var names = open.GetVisualDescendants().OfType<TextBlock>()
                .Where(text => text.Name == "knob-name" && text.FindAncestorOfType<Editor.Knobs.ControlsPanel>() is not null)
                .ToList();
            var held = names.Single(text => text.Text == name);
            var cell = names.Single(text => text.Text == onto).FindAncestorOfType<Border>()!;
            var from = held.TranslatePoint(new Point(held.Bounds.Width / 2, held.Bounds.Height / 2), open)!.Value;
            var to = cell.TranslatePoint(new Point(cell.Bounds.Width * across, cell.Bounds.Height / 2), open)!.Value;

            open.MouseDown(from, MouseButton.Left);
            open.MouseMove(from + new Point(10, 0));
            open.MouseMove(to);
            open.MouseUp(to, MouseButton.Left);
        });

    /// <summary>The knob panel's knobs by name, a row at a time from the top, each left to right.</summary>
    public IReadOnlyList<string> KnobRows => ReadWindow(open =>
        open.GetVisualDescendants().OfType<TextBlock>()
            .Where(name => name.Name == "knob-name" && name.FindAncestorOfType<Editor.Knobs.ControlsPanel>() is not null)
            .Select(name => (Name: name.Text ?? string.Empty, At: name.TranslatePoint(default, open)!.Value))
            .GroupBy(knob => Math.Round(knob.At.Y))
            .OrderBy(row => row.Key)
            .Select(row => string.Join(" ", row.OrderBy(knob => knob.At.X).Select(knob => knob.Name)))
            .ToList());

    /// <summary>Rests the pointer over a point on the canvas, in the patch's own coordinates.</summary>
    internal void Hover(Func<NodeEditor, Point> graph) =>
        DoWindow((open, canvas) =>
            open.MouseMove(canvas.TranslatePoint(canvas.GraphToScreen.Transform(graph(canvas)), open)!.Value));

    /// <summary>What the canvas's tooltip says, or null while it says nothing.</summary>
    public string? Tip => Read(canvas => ToolTip.GetTip(canvas) as string);

    /// <summary>Clicks the seek bar where <paramref name="seconds"/> falls along it.</summary>
    public void Seek(double seconds) =>
        DoWindow((open, _) =>
        {
            var bar = SeekBar(open);
            var at = bar.TranslatePoint(bar.At(seconds), open)!.Value;

            open.MouseDown(at, MouseButton.Left);
            open.MouseUp(at, MouseButton.Left);
        });

    /// <summary>Puts the patch's clock at <paramref name="seconds"/>, as time passing would, for a transport with no seek bar.</summary>
    public void PutClock(double seconds) => DoWindow((_, _) => Service<Playback>().SeekTo(seconds));

    /// <summary>Lets the editor run for <paramref name="time"/>, for a check that nothing happens in it.</summary>
    public void Idle(TimeSpan time) => Run(async () =>
    {
        await Task.Delay(time);
        return true;
    });

    /// <summary>Whether the transport row shows the seek bar rather than saying Endless.</summary>
    public bool ShowsSeekBar => ReadWindow(open => SeekBar(open).IsVisible && !Named<TextBlock>(open, "seekEndless").IsVisible);

    /// <summary>Whether the transport row says Endless where the seek bar and loop were.</summary>
    public bool SaysEndless => ReadWindow(open =>
        Named<TextBlock>(open, "seekEndless").IsVisible
        && !SeekBar(open).IsVisible
        && !Named<ToggleButton>(open, "seekLoop").IsVisible);

    /// <summary>Switches the seek bar's loop on, as a click on it does.</summary>
    public void LoopSeekBar() =>
        DoWindow((open, _) =>
        {
            var loop = Named<ToggleButton>(open, "seekLoop");
            var at = loop.TranslatePoint(new Point(loop.Bounds.Width / 2, loop.Bounds.Height / 2), open)!.Value;

            open.MouseDown(at, MouseButton.Left);
            open.MouseUp(at, MouseButton.Left);
        });

    /// <summary>
    /// Waits for the patch's clock and its pause to come to <paramref name="arrived"/>, for
    /// at most <paramref name="cap"/>, and throws saying what the last look found where they did not.
    /// </summary>
    /// <remarks>
    /// The clock moves on the UI thread's timers, and headless fires those only while a
    /// dispatch is waiting on the thread, so each look waits there rather than beside it.
    /// Both are read in one dispatch: the jobs run after each, so two reads can straddle a change.
    /// A read is taken before the jobs its dispatch then runs, so a slow job can carry a look past
    /// <paramref name="cap"/> with the change it made unread; only a look begun after the cap gives up.
    /// </remarks>
    public void WaitForClock(Func<double, bool, bool> arrived, TimeSpan cap)
    {
        var until = DateTime.UtcNow + cap;
        var looks = 0;
        var longest = TimeSpan.Zero;

        while (true)
        {
            var started = DateTime.UtcNow;
            var (clock, paused) = ReadWindow(open => (TimeOf(open), IsPaused(open)));

            looks++;

            if (arrived(clock, paused)) return;

            if (started > until)
                throw new TimeoutException(
                    $"Waited {cap.TotalSeconds:0.#} s for the clock over {looks} looks, the longest {longest.TotalSeconds:0.0} s; "
                    + $"the last found it at {clock:0.000} s, {(paused ? "paused" : "playing")}. {ReadWindow(Situation)}");

            Run(async () =>
            {
                await Task.Delay(20);
                return true;
            });

            if (DateTime.UtcNow - started is var took && took > longest) longest = took;
        }
    }

    /// <summary>Waits for the patch to pause, for at most <paramref name="cap"/>, and throws saying where it got to where it did not.</summary>
    public void WaitForStop(TimeSpan cap) => WaitForClock((_, paused) => paused, cap);

    /// <summary>Which edge of the full-screen picture the transport waits at, or null while it is not showing.</summary>
    public Avalonia.Layout.VerticalAlignment? TransportEdge => ReadWindow(open =>
        open.GetVisualDescendants().OfType<TransportOverlay>().SingleOrDefault() is { IsEffectivelyVisible: true } transport
            ? transport.VerticalAlignment
            : (Avalonia.Layout.VerticalAlignment?)null);

    /// <summary>Whether the full-screen transport has a sound button, or null while it is not showing.</summary>
    public bool? TransportHasSound => ReadWindow(open =>
        open.GetVisualDescendants().OfType<TransportOverlay>().SingleOrDefault() is { IsEffectivelyVisible: true } transport
            ? transport.HasSound
            : (bool?)null);

    /// <summary>Which edge of the full-screen picture the knobs wait at.</summary>
    public Avalonia.Layout.VerticalAlignment KnobsEdge => ReadWindow(open =>
        open.GetVisualDescendants().OfType<StageKnobs>().Single().VerticalAlignment);

    /// <summary>Types a length into the box beside the seek bar, and presses Enter.</summary>
    public void SetSeekLength(string typed) =>
        DoWindow((open, _) =>
        {
            var box = Named<TextBox>(open, "seekLength");

            box.Focus();
            box.Text = typed;
            open.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            open.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        });

    /// <summary>How many seconds the seek bar spans.</summary>
    public double SeekLength => ReadWindow(open => SeekBar(open).Maximum);

    /// <summary>Clicks the toolbar's Volume at <paramref name="share"/> of the way along it.</summary>
    public void ClickVolume(double share) =>
        DoWindow((open, _) =>
        {
            var slider = Volume(open);
            var at = slider.TranslatePoint(new Point(slider.Bounds.Width * share, slider.Bounds.Height / 2), open)!.Value;

            open.MouseDown(at, MouseButton.Left);
            open.MouseUp(at, MouseButton.Left);
        });

    /// <summary>Whether the toolbar's Volume can be turned.</summary>
    public bool CanTurnVolume => ReadWindow(open => Volume(open).IsEffectivelyEnabled);

    /// <summary>Whether the toolbar shows the Output's Volume at all.</summary>
    public bool ShowsVolume => ReadWindow(open => Volume(open).IsEffectivelyVisible);

    /// <summary>How many times real time the editor says the sound renders at, or 0 while it has not measured it.</summary>
    public double SoundSpeed => ReadWindow(_ => Service<Playback>().SoundSpeed);

    /// <summary>Whether the IL compiler has built everything handed to it within <paramref name="within"/>.</summary>
    public bool IlSettles(TimeSpan within) => Service<IlCompiler>().Settled().Wait(within);

    /// <summary>What a script driving the editor is told of how it is doing.</summary>
    public JsonObject Readout => ReadWindow(_ => Service<EditorReadout>().Read());

    /// <summary>What the status bar says the patch costs, written afresh.</summary>
    public string StatusCount => ReadWindow(open =>
    {
        Service<StatusBar>().Update();
        return Named<TextBlock>(open, "statusCount").Text ?? string.Empty;
    });

    /// <summary>The status bar's sound headroom, written afresh: whether it shows, its oversampling, rungs lit and tip.</summary>
    public (bool Shown, string Oversample, int Lit, string Tip) Headroom => ReadWindow(open =>
    {
        var bar = Service<StatusBar>();
        bar.Update();
        var panel = Named<StackPanel>(open, "soundHeadroom");

        return (panel.IsVisible, Named<TextBlock>(open, "soundOversample").Text ?? string.Empty, bar.Sound.Rungs.Lit, ToolTip.GetTip(panel) as string ?? string.Empty);
    });

    private static Slider Volume(MainWindow window) =>
        Named<Slider>(window, "volume");

    /// <summary>Where the patch's clock is, in seconds: what the status bar says after "t =".</summary>
    public double Clock => ReadWindow(TimeOf);

    /// <summary>Whether the toolbar offers to play rather than to pause.</summary>
    public bool Paused => ReadWindow(IsPaused);

    private static double TimeOf(MainWindow open) => open.GetVisualDescendants().OfType<PreviewHost>().First().Time;

    private static bool IsPaused(MainWindow open) => ToolTip.GetTip(Named<Button>(open, "pause")) as string == TransportRow.PlayTip;

    /// <summary>The names of the buttons on the toolbar, left to right.</summary>
    public IReadOnlyList<string?> ToolbarButtons => ReadWindow(_ =>
        Service<Toolbar>().View.GetVisualDescendants().OfType<Button>().Select(b => b.Name).ToList());

    /// <summary>Presses a toolbar toggle into <paramref name="on"/>, as a click does.</summary>
    public void Toggle(string name, bool on) => DoWindow((open, _) => Toggler(open, name).IsChecked = on);

    /// <summary>Whether the keys along the foot of the window are up.</summary>
    public bool KeysUp => ReadWindow(open => Named<Keybed>(open, "keybed").IsVisible);

    /// <summary>The notes of the keys on the screen, left to right.</summary>
    public IReadOnlyList<string> Keys => ReadWindow(open => Named<Keybed>(open, "keybed").Row.Select(key => key.Name).ToList());

    /// <summary>The finger on a key of the screen and the key under it, from <see cref="PressKey"/> until <see cref="LiftKey"/>.</summary>
    private (Pointer Finger, Border Key)? fingerOnKey;

    /// <summary>Puts a finger down on the key labeled <paramref name="note"/> and holds it there.</summary>
    public void PressKey(string note) =>
        DoWindow((open, _) =>
        {
            var key = Named<Keybed>(open, "keybed").GetVisualDescendants().OfType<Border>()
                .Single(border => border.Name?.StartsWith("key-", StringComparison.Ordinal) == true && AutomationProperties.GetName(border) == note);

            var finger = new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true);

            fingerOnKey = (finger, key);
            key.RaiseEvent(new PointerPressedEventArgs(
                key,
                finger,
                open,
                key.TranslatePoint(new Point(key.Bounds.Width / 2, key.Bounds.Height / 2), open)!.Value,
                1_000,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
                KeyModifiers.None));
        });

    /// <summary>Lifts the finger <see cref="PressKey"/> put down.</summary>
    public void LiftKey() =>
        DoWindow((open, _) =>
        {
            var (finger, key) = fingerOnKey ?? throw new InvalidOperationException("no finger is on a key");

            key.RaiseEvent(new PointerReleasedEventArgs(
                key,
                finger,
                open,
                key.TranslatePoint(new Point(key.Bounds.Width / 2, key.Bounds.Height / 2), open)!.Value,
                1_100,
                new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased),
                KeyModifiers.None,
                MouseButton.Left));
            fingerOnKey = null;
        });

    /// <summary>What the picture holds of the computer keyboard's first voice: its <paramref name="signal"/>, or 0 where it reads none.</summary>
    public double KeyboardHeld(string signal) => ReadWindow(open =>
    {
        var block = open.GetVisualDescendants().OfType<PreviewHost>().Single().Live;
        var key = block.Keys.FirstOrDefault(candidate =>
            candidate.StartsWith(MidiSources.Keyboard + "/auto/", StringComparison.Ordinal)
            && candidate.EndsWith("/" + signal, StringComparison.Ordinal));

        return key is null ? 0d : block.At(block.Keys.ToList().IndexOf(key));
    });

    /// <summary>Whether the toolbar button named <paramref name="name"/> is on the bar or in its menu at all.</summary>
    public bool ToolbarShows(string name) => ReadWindow(open => Named<ToggleButton>(open, name).IsVisible);

    /// <summary>Whether a toolbar toggle is pressed in, and whether it can be pressed at all.</summary>
    public (bool On, bool Enabled) Toggled(string name) => ReadWindow(open =>
    {
        var toggle = Toggler(open, name);

        return (toggle.IsChecked == true, toggle.IsEnabled);
    });

    /// <summary>How wide the canvas is laid out.</summary>
    public double CanvasWidth => Read(canvas => canvas.Bounds.Width);

    /// <summary>How wide the preview is laid out.</summary>
    public double PreviewWidth => ReadWindow(open => open.GetVisualDescendants().OfType<PreviewHost>().Single().Bounds.Width);

    private static ToggleButton Toggler(MainWindow open, string name) =>
        Named<ToggleButton>(open, name);

    /// <summary>The size the picture is drawn at, before it is scaled to its box.</summary>
    public PixelSize PictureSize => ReadWindow(open => open.GetVisualDescendants().OfType<PreviewHost>().First().Resolution);

    /// <summary>Whether the picture has the whole window.</summary>
    public bool PictureFullScreen => ReadWindow(_ => Service<FullScreenPreview>().IsFullScreen);

    /// <summary>Makes the open patch's own text the document, as opening it from a <c>.fbks</c> would.</summary>
    public void TakeTextAsDocument() => DoWindow((_, _) =>
    {
        var document = Service<Document>();
        document.TakeSource(document.AsText());
    });

    /// <summary>
    /// Fades the patch over the picture as its wait running out would. The wait itself is made
    /// the longest there is, so a slow machine's steps never outlast it and fade the patch again.
    /// </summary>
    public void LeaveLivePatchAlone() => DoWindow((_, _) =>
    {
        var live = Service<LivePatching>();
        live.Look = new LivePatchingLook { ModuleFadeSeconds = LivePatchingLook.LongestWait, TextFadeSeconds = LivePatchingLook.LongestWait };
        live.Fade.Fade();
    });

    /// <summary>Whether the patch over the picture has faded away.</summary>
    public bool LivePatchFaded => ReadWindow(_ => Service<LivePatching>().Fade.IsFaded);

    /// <summary>Puts the caret in the text view, as a click on its text would.</summary>
    public void ClickIntoText() => DoWindow((open, _) => Source(open).TextArea.Focus());

    /// <summary>Whether the modules stand over the full-screen picture, drawn so the picture shows through.</summary>
    public bool ModulesOverPicture => ReadWindow(open =>
        Service<LivePatching>().IsOn && open.GetVisualDescendants().OfType<NodeEditor>().Single() is { IsEffectivelyVisible: true, SeeThrough: true });

    /// <summary>Whether the patch's text stands over the full-screen picture, drawn so the picture shows through.</summary>
    public bool TextOverPicture => ReadWindow(open =>
        Service<LivePatching>().Coding && open.GetVisualDescendants().OfType<SourceView>().Single() is { IsEffectivelyVisible: true, SeeThrough: true });

    /// <summary>Whether the canvas is showing in its own pane, drawn on its own ground.</summary>
    public bool CanvasInItsPane => ReadWindow(open =>
        open.GetVisualDescendants().OfType<NodeEditor>().Single() is { IsEffectivelyVisible: true, SeeThrough: false } canvas
        && canvas.GetVisualParent() != Service<FullScreenPreview>().Columns);

    /// <summary>Double-clicks the picture, which gives it the whole window.</summary>
    public void FullScreen() =>
        DoWindow((open, _) => UiTest.DoubleClick(open.GetVisualDescendants().OfType<PreviewHost>().Single()));

    /// <summary>How many times the picture has been tapped, so each tap lands apart from the last.</summary>
    private int pictureTaps;

    /// <summary>
    /// Taps the picture once, as a click or a finger does. Each tap lands a little to the
    /// side of the one before, so two in a row are two taps rather than a double-click.
    /// </summary>
    public void TapPicture() =>
        DoWindow((open, _) =>
        {
            var preview = open.GetVisualDescendants().OfType<PreviewHost>().Single();
            var aside = pictureTaps++ % 2 * 24;
            var at = preview.TranslatePoint(new Point(preview.Bounds.Width / 2 + aside, preview.Bounds.Height / 2), open)!.Value;

            open.MouseDown(at, MouseButton.Left);
            open.MouseUp(at, MouseButton.Left);
        });

    /// <summary>What the line in the full-screen picture's corner says, or null while it is not showing.</summary>
    public string? Stats => ReadWindow(open =>
        open.GetVisualDescendants().OfType<StatsOverlay>().SingleOrDefault() is { IsEffectivelyVisible: true } stats
            ? stats.Said
            : null);

    /// <summary>Makes the selection exactly these modules, which is what clicking them with Ctrl held does.</summary>
    public void Select(params Guid[] ids) =>
        Do(canvas =>
        {
            canvas.Selection.Take(ids);
            canvas.Selection.Announce();
        });

    /// <summary>Deletes the first module on the canvas that is not the Output, as selecting it and pressing Delete does.</summary>
    public void DeleteAModule()
    {
        var module = CanvasIn(Shown!).History.Patch.Nodes.First(node => node.TypeId != OutputModule.TypeId);

        Select(module.Id);
        Press(PhysicalKey.Delete);
    }

    /// <summary>Presses a key, with Ctrl or anything else held, while the canvas has the focus.</summary>
    public void Press(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None) =>
        Do(canvas =>
        {
            var open = Shown!;

            // Onto the canvas or, where that is put away, onto whatever the window keeps the focus on.
            open.Activate();

            if (!canvas.Focus()) (open.FocusManager.GetFocusedElement() as InputElement)?.Focus();

            PressKey(open, key, modifiers);
        });

    /// <summary>Presses a key with Ctrl held, as every editing shortcut is.</summary>
    public void PressCtrl(PhysicalKey key, bool shift = false) =>
        Press(key, RawInputModifiers.Control | (shift ? RawInputModifiers.Shift : RawInputModifiers.None));

    /// <summary>Presses Ctrl+S, answered by a picker that is not the platform's, and waits for the status bar to say it saved.</summary>
    public void SaveToPicked()
    {
        PressCtrl(PhysicalKey.S);
        Run(async () => await Until(
            () => Shown!.GetVisualDescendants().OfType<ReportLine>().Single().History.Any(said => said.StartsWith("Saved ", StringComparison.Ordinal)),
            () => "the save to be said"));
    }

    /// <summary>Presses Ctrl+Shift+M and waits for the measurement to be pinned.</summary>
    public void Measure()
    {
        PressCtrl(PhysicalKey.M, shift: true);

        Run(async () =>
        {
            await Until(
                () => Service<MeasureLabels>().Report is not null && !Service<Measuring>().Running,
                () => "the measurement to be pinned");

            return true;
        });
    }

    /// <summary>What the last measurement pinned on one output, or null where nothing is.</summary>
    internal Engine.Measure.Measurement? Measured(Guid node, int port) => Run(() => Service<MeasureLabels>().Of(node, port));

    /// <summary>Sets Settings → Canvas → Measure for, and saves it.</summary>
    public void MeasureFor(double seconds) =>
        Run(() =>
        {
            var section = Service<CanvasSection>();

            section.View.GetVisualDescendants().OfType<ComboBox>().Single(box => box.Name == "measureWindow").SelectedIndex =
                CanvasSettings.MeasureWindows.ToList().IndexOf(seconds);
            section.Save();
            return true;
        });

    /// <summary>How long the pinned measurement ran for.</summary>
    public double? MeasuredSeconds => Run(() => Service<MeasureLabels>().Report?.Seconds);

    /// <summary>Whether the pinned measurement is out of date.</summary>
    public bool MeasurementStale => Run(() => Service<MeasureLabels>().Stale);

    /// <summary>Puts text on the clipboard, as copying it anywhere else would.</summary>
    public void Clip(string text) =>
        Run(async () =>
        {
            var clipboard = TopLevel.GetTopLevel(Window())?.Clipboard
                ?? throw new InvalidOperationException("no clipboard under the window");

            await clipboard.SetTextAsync(text);
            return true;
        });

    /// <summary>Shows the text view, writes <paramref name="source"/> into it and applies it, which makes the text the document.</summary>
    public void ApplyText(string source)
    {
        // Its own turn, since the text view is laid out only once it is showing.
        DoWindow((open, _) => Named<ToggleButton>(open, "code").IsChecked = true);

        DoWindow((open, _) =>
        {
            Source(open).Text = source;
            UiTest.Press(Named<Button>(open, "apply"));
        });
    }

    /// <summary>Hides the text view, so the canvas shows.</summary>
    public void ShowCanvas() => DoWindow((open, _) => Named<ToggleButton>(open, "code").IsChecked = false);

    /// <summary>Whether the text view is the one showing.</summary>
    public bool TextShowing => ReadWindow(open => Named<ToggleButton>(open, "code").IsChecked == true);

    /// <summary>What the tag in the canvas's corner says, or null while there is none.</summary>
    public string? OwnerTagSays => Read(_ => Service<OwnerTag>().Box is null ? null : OwnerTag.Label);

    /// <summary>Clicks the tag in the canvas's corner.</summary>
    public void PressOwnerTag() =>
        DoWindow((open, canvas) =>
        {
            var at = canvas.TranslatePoint(Service<OwnerTag>().Box!.Value.Center, open)!.Value;

            open.MouseDown(at, MouseButton.Left);
            open.MouseUp(at, MouseButton.Left);
        });

    /// <summary>What the text view holds.</summary>
    public string Text => ReadWindow(open => Source(open).Text);

    /// <summary>Shows the text view emptied, with the caret in it.</summary>
    public void StartTyping()
    {
        DoWindow((open, _) => Named<ToggleButton>(open, "code").IsChecked = true);

        DoWindow((open, _) =>
        {
            Source(open).Text = string.Empty;
            Source(open).TextArea.Focus();
        });
    }

    /// <summary>Types into the text view a keystroke at a time.</summary>
    public void TypeInText(string text) => DoWindow((open, _) =>
    {
        foreach (var letter in text)
        {
            open.KeyTextInput(letter.ToString());
            Dispatcher.UIThread.RunJobs();
        }
    });

    /// <summary>What the list under the caret offers, or null while it is shut.</summary>
    public IReadOnlyList<string>? Offered => ReadWindow(open =>
        open.GetVisualDescendants().OfType<SourceView>().Single().Completing.Showing?.Select(c => c.Label).ToArray());

    /// <summary>The socket the signature above the caret marks as being filled, or null while none shows.</summary>
    public string? SignatureFilling => ReadWindow(open =>
        open.GetVisualDescendants().OfType<SourceView>().Single().Signing.Showing is { Active: >= 0 } signature
            ? signature.Sockets[signature.Active].Name
            : null);

    /// <summary>What the tooltip says about the first <paramref name="word"/> in the text, as resting the pointer on it would show.</summary>
    public string? HoverOn(string word) => ReadWindow(open =>
    {
        var view = open.GetVisualDescendants().OfType<SourceView>().Single();
        var text = Source(open);
        var at = text.Document.GetLocation(text.Text.IndexOf(word, StringComparison.Ordinal) + 1);

        view.Hovering.Show(at.Line, at.Column);
        return view.Hovering.Showing?.Title;
    });

    /// <summary>Takes what the list under the caret has picked, as Enter does.</summary>
    public void ChooseOffered() => DoWindow((open, _) => open.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None));

    /// <summary>Whether leaving would lose anything, which a page asks about before it is left.</summary>
    public bool SomethingToLose => ReadWindow(_ => Service<UnsavedWork>().SomethingToLose);

    /// <summary>The open patch as text, as a page's <c>flyback.text()</c> reads it.</summary>
    public string ScriptedText => ReadWindow(_ => Service<Document>().AsText());

    /// <summary>Applies text as a page's <c>flyback.apply</c> does: null once applied, or what is wrong with it.</summary>
    public string? ApplyScripted(string source)
    {
        string? answer = null;

        DoWindow((_, _) => answer = Service<Document>().Apply(source));

        return answer;
    }

    /// <summary>
    /// Opens the gallery and waits for the preset site to answer or not, then says each
    /// tile it lists under the site's heading: its name and its stars as the tile reads them.
    /// </summary>
    public IReadOnlyList<(string Name, string Stars)> SharedInGallery() =>
        Run(async () =>
        {
            var open = Window();

            if (!open.GetVisualDescendants().OfType<ModalOverlay>().Any())
                UiTest.Press(Named<Button>(open, "presets-glyph"));

            TextBlock? Status() => open.GetVisualDescendants().OfType<TextBlock>().SingleOrDefault(t => t.Name == "site-status");

            await Until(
                () => Status() is { Text: not "Looking…" },
                () => $"the gallery to hear from the preset site. Its line on the site says: {Status()?.Text ?? "nothing, having no site section"}. {Situation(open)}");

            return (IReadOnlyList<(string, string)>)[.. SharedTiles(open).Select(tile => (
                ((SitePreset)tile.Tag!).Name,
                Named<TextBlock>(tile, "siteRating").Inlines!.Text ?? string.Empty))];
        });

    /// <summary>Picks a tile the gallery lists under the site's heading, and waits for the editor to say what came of it.</summary>
    public void PickShared(string name) =>
        Run(async () =>
        {
            var open = Window();
            var report = open.GetVisualDescendants().OfType<ReportLine>().Single();

            // Counted rather than looked for after a position: a line said again moves to the end.
            int Answered() => report.History.Count(line => line.Contains($"“{name}”", StringComparison.Ordinal)
                && !line.StartsWith("Downloading", StringComparison.Ordinal));

            var before = Answered();

            var tile = SharedTiles(open).SingleOrDefault(tile => ((SitePreset)tile.Tag!).Name == name)
                ?? throw new InvalidOperationException(
                    $"The gallery lists no “{name}” from the preset site; it lists: {string.Join(", ", SharedTiles(open).Select(t => ((SitePreset)t.Tag!).Name))}. {Situation(open)}");

            UiTest.Press(tile);

            await Until(() => Answered() > before, () => $"the editor to say what came of picking “{name}”. {Situation(open)}");

            context.Replace(Canvas().History.Patch);
            return true;
        });

    /// <summary>Whether the gallery's tile for a shared preset can be picked, and what it says the page lacks to open it.</summary>
    public (bool Pickable, string? Lacks) SharedTile(string name)
    {
        var listed = SharedInGallery();

        return ReadWindow(open =>
        {
            var tile = SharedTiles(open).SingleOrDefault(tile => ((SitePreset)tile.Tag!).Name == name)
                ?? throw new InvalidOperationException(
                    $"The gallery lists no “{name}” from the preset site; it lists: {string.Join(", ", listed.Select(t => t.Name))}. {Situation(open)}");

            return (tile.IsEnabled, tile.GetVisualDescendants().OfType<TextBlock>().SingleOrDefault(t => t.Name == "site-lacks")?.Text);
        });
    }

    /// <summary>Writes a letter from the status bar's glyph and sends it, then waits for the editor to say what came of it.</summary>
    public void SendLetter(string mood, string message) =>
        Run(async () =>
        {
            var open = Window();

            UiTest.Press(Named<Button>(open, "letter"));
            Settle();

            var letter = Named<DialogBody>(open, "letter");

            letter.GetVisualDescendants().OfType<RadioButton>().Single(choice => (string?)choice.Tag == mood).IsChecked = true;
            Named<TextBox>(letter, "message").Text = message;
            Settle();

            UiTest.Press(Named<Button>(letter, "send"));

            await Until(
                () => !open.GetVisualDescendants().OfType<ModalOverlay>().Any() || Named<TextBlock>(letter, "letterStatus").IsVisible,
                () => $"the letter to be sent or refused. {Situation(open)}");

            return true;
        });

    /// <summary>What a failure says of the window: everything the report line has said, and any question up over it.</summary>
    private static string Situation(MainWindow open)
    {
        var said = open.GetVisualDescendants().OfType<ReportLine>().SingleOrDefault()?.History ?? [];
        var asking = open.GetVisualDescendants().OfType<ModalOverlay>()
            .Select(dialog => string.Join(" ", dialog.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text)))
            .ToList();

        return $"The report line said: {(said.Count == 0 ? "nothing" : string.Join(" | ", said).TrimEnd('.'))}. "
            + (asking.Count == 0 ? "Nothing is up over the window." : $"Up over the window: {string.Join(" / ", asking)}");
    }

    /// <summary><see cref="UiTest.Named{T}"/>, with what the window was doing when it failed.</summary>
    private static T Named<T>(Visual within, string name) where T : Control
    {
        try
        {
            return UiTest.Named<T>(within, name);
        }
        catch (InvalidOperationException failed) when (within is MainWindow open)
        {
            throw new InvalidOperationException($"{failed.Message} {Situation(open)}", failed);
        }
    }

    private static IEnumerable<Button> SharedTiles(MainWindow open) =>
        open.GetVisualDescendants().OfType<Button>().Where(b => b.Name == "site-tile");

    /// <summary>Gives the UI thread turns until <paramref name="done"/>, for at most thirty seconds.</summary>
    /// <param name="waitingFor">What is said on giving up, read then.</param>
    private async Task Until(Func<bool> done, Func<string>? waitingFor = null)
    {
        var until = DateTime.UtcNow + TimeSpan.FromSeconds(30);

        while (!done())
        {
            if (DateTime.UtcNow > until) throw new TimeoutException($"Waited thirty seconds for {waitingFor?.Invoke() ?? "the editor"}");

            Settle();
            await Task.Delay(5);
        }
    }

    /// <summary>Opens a shared preset's file as a page sent one by <c>?file=</c> does, and answers whether it opened.</summary>
    public bool OpenShared(string name, string fileName, byte[] bytes) =>
        Run(() => Service<Editor.Gallery.SharedPresets>().OpenAsync(name, fileName, bytes));

    /// <summary>Presses Ctrl+V in the text view, with the caret at the end of the text.</summary>
    public void PasteIntoText() =>
        DoWindow((open, _) =>
        {
            var text = Source(open);

            text.CaretOffset = text.Document.TextLength;
            text.TextArea.Focus();

            open.KeyPressQwerty(PhysicalKey.V, RawInputModifiers.Control);
            open.KeyReleaseQwerty(PhysicalKey.V, RawInputModifiers.Control);
        });

    private static AvaloniaEdit.TextEditor Source(MainWindow open) =>
        Named<AvaloniaEdit.TextEditor>(open, "source");

    /// <summary>Runs what a step does to the canvas, where no key does it: a panel's button, say.</summary>
    internal void Do(Action<NodeEditor> act) => DoWindow((_, canvas) => act(canvas));

    /// <summary>Runs what a step does to the window, and gives the thread its turns to answer.</summary>
    internal void DoWindow(Action<MainWindow, NodeEditor> act) =>
        Run(async () =>
        {
            act(Window(), Canvas());

            // A clipboard answers asynchronously, off this thread and back onto it,
            // so the thread is given real turns rather than only its queue emptied.
            for (var turn = 0; turn < Turns; turn++)
            {
                Settle();
                await Task.Delay(1);
            }

            context.Replace(Canvas().History.Patch);
            return true;
        });

    internal T Read<T>(Func<NodeEditor, T> read) => Run(() => read(Canvas()));


    private T ReadWindow<T>(Func<MainWindow, T> read) => Run(() => read(Window()));

    /// <summary>A shell asks about unsaved work and cancels the close to do it, which nothing here would answer.</summary>
    protected override void Close(Window open) => ((MainWindow)open).CloseWithoutAsking();

    /// <summary>The window, opened the first time, on the scenario's patch where it is to be.</summary>
    private MainWindow Window()
    {
        if (Shown is MainWindow shown) return shown;

        provider = EditorServices.Provider(Setup, Services);
        var window = provider.Window();
        Shown = window;

        if (Screen is { } screen)
        {
            window.Width = screen.Width;
            window.Height = screen.Height;
        }

        window.Start();

        window.Show();
        Settle();

        var canvas = CanvasIn(window);

        canvas.Reactions.Add<CanvasSaid>(notice => said.Add(notice.Message));
        // As a file arrives: the canvas holds it, and no preset is said to be showing.
        if (OnThePatch)
        {
            window.ClearPresetSelection();
            canvas.History.Open(context.Patch);
        }

        canvas.Focus();
        Settle();

        return window;
    }

    private NodeEditor Canvas() => CanvasIn(Window());

    private T Service<T>() where T : notnull => provider!.GetRequiredService<T>();

    /// <summary>Has the editor listen on <paramref name="channel"/>, rather than the user's own, once it is let.</summary>
    internal void ChannelAt(string channel) => Run(() =>
    {
        Window();
        Service<DrivenEditor>().Channel = channel;
    });

    /// <summary>Whether the settings file says to let a program edit the open patch, as the next start reads it.</summary>
    internal bool LetsProgramsEdit => Run(() =>
        Service<EditorFolders>().SettingsPath is { } path && DrivenSettings.Load(path).LetProgramsEdit);

    /// <summary>
    /// Ticks Settings → Assistant → "Let a program on this computer edit the open patch" and
    /// saves, with the editor listening on <paramref name="channel"/> rather than the user's own.
    /// </summary>
    internal void LetAProgramDrive(string channel) => Run(() =>
    {
        Window();
        Service<DrivenEditor>().Channel = channel;

        var page = Service<AssistantSettingsPage>();
        Named<CheckBox>(page.Section(), "letProgramsEdit").IsChecked = true;
        page.Save();
    });

    /// <summary>
    /// Runs <paramref name="act"/> with the UI thread turning, as the editor's would while a
    /// program elsewhere waits on it: a call over the channel is answered there.
    /// </summary>
    internal T Turning<T>(Func<Task<T>> act) => Run(act);

    /// <summary>
    /// The caption on the module panel reading <paramref name="caption"/>, and the whole
    /// row it heads: everything up to the panel itself.
    /// </summary>
    private static (TextBlock Caption, Control Row)? Row(MainWindow window, string caption)
    {
        var panel = Named<StackPanel>(window, "inspector");

        if (panel.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Text == caption) is not { } label)
            return null;

        Control row = label;
        while (row.GetVisualParent() is Control parent && parent != panel) row = parent;

        return (label, row);
    }

    private static Button? RowButton(Control row, string name) =>
        row.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == name);

    private static SeekTrack SeekBar(MainWindow window) =>
        Named<SeekTrack>(window, "seek");

    private static ComboBox Presets(MainWindow window) =>
        Named<ComboBox>(window, "presets");

    /// <summary>Whether <paramref name="control"/> is laid out wholly inside the window.</summary>
    private static bool Inside(MainWindow window, Control control)
    {
        var bounds = control.Bounds;

        return control.TranslatePoint(default, window) is { } at
            && at.X >= -0.5 && at.Y >= -0.5
            && at.X + bounds.Width <= window.Bounds.Width + 0.5
            && at.Y + bounds.Height <= window.Bounds.Height + 0.5;
    }

    private static NodeEditor CanvasIn(Window window) =>
        window.GetVisualDescendants().OfType<NodeEditor>().Single();

}
