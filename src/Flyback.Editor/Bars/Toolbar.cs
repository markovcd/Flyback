using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Flyback.Assist;
using Flyback.Editor.Canvas;
using Flyback.Editor.Controls;
using Flyback.Editor.Gallery;
using Flyback.Editor.Hubs;
using Flyback.Editor.Notices;
using Flyback.Editor.Shell;
using Flyback.Ui.Controls;
using Colors = Flyback.Ui.Controls.Colors;

namespace Flyback.Editor.Bars;

/// <summary>
/// The bar along the top: every button on it, what each says, and the order they
/// stand in (ADR-0148). A press raises a notice, and the part that does the thing
/// reacts to it, as it does to the same thing asked for with a key.
/// </summary>
internal sealed class Toolbar
    : IReactTo<ViewChanged>,
        IReactTo<TakeMarked>,
        IReactTo<MeasureModeChanged>,
        IReactTo<Touched>,
        IReactTo<OwnershipChanged>,
        IReactTo<HistoryChanged>,
        IReactTo<EditStateChanged>,
        IReactTo<ConversationChanged>
{
    private readonly Document document;
    private readonly RecordingState recording;

    /// <summary>Whether the record button shows the square, and in the fault red, redrawn only when that changes.</summary>
    private (bool Stop, bool Red) recordLook;

    /// <summary>The square while a take is running: the one red every scheme shares.</summary>
    private static readonly IBrush RecordingInk = new ImmutableSolidColorBrush(Colors.Fault);

    /// <summary>What the layout button does to the canvas, which is what it says by default.</summary>
    public const string TidyTip =
        "Lay the modules out so the patch reads left to right  (Ctrl+L). "
        + "Ctrl+click lays out only what is selected, leaving the rest where it is  (Ctrl+Shift+L); "
        + "so does the button beside a selection";

    /// <summary>What the swap button says while it can be pressed.</summary>
    public const string SwapTip =
        "Swap the preview and the canvas, for a bigger picture while you patch.";

    /// <summary>What it says while it cannot.</summary>
    public const string NoPictureToSwapTip =
        "Nothing is wired into the Output's 'color', so there is no picture to swap in.";

    /// <summary>What the side button does while it can be pressed.</summary>
    public const string SideTip =
        "Show the preview and the inspector beside the canvas, or give the canvas their width.";

    /// <summary>What it does while the canvas is swapped into that column.</summary>
    public const string SideSwappedTip =
        "Show the canvas and the inspector beside the picture, or give the picture their width.";

    /// <summary>What it does in a window too narrow for the canvas and the column side by side.</summary>
    public const string SideNarrowTip =
        "Show the preview and the inspector in the canvas's place, or the canvas again.";

    /// <summary>What it does in such a window while the picture is swapped into the canvas's place.</summary>
    public const string SideNarrowSwappedTip =
        "Show the canvas and the inspector in the picture's place, or the picture again.";

    public Button Open { get; } = ToolbarButtons.Drawn("open", Glyphs.Open(), "Open a patch (CTRL+O)…", "OPEN");

    public Button Save { get; } = ToolbarButtons.Drawn("save", Glyphs.Save(), "Save this patch (CTRL+S)…", "SAVE");

    public Button Undo { get; } = ToolbarButtons.Drawn("undo", Glyphs.Undo(), "Take back the last edit  (Ctrl+Z)", "UNDO");

    public Button Redo { get; } = ToolbarButtons.Drawn("redo", Glyphs.Redo(), "Put it back  (Ctrl+Shift+Z)", "REDO");

    /// <summary>
    /// What laying out means, and whether it is worth doing at all, depends on
    /// which view is showing, so its tip and whether it is on follow <see cref="OwnershipChanged"/>.
    /// </summary>
    public Button Tidy { get; } = ToolbarButtons.Drawn("tidy", Glyphs.Tidy(), TidyTip, "TIDY");

    /// <summary>The module list, for a hand with no right button and no Space bar. Shown once a finger has touched the canvas.</summary>
    public Button Add { get; } = ToolbarButtons.Drawn("add", Glyphs.Add(), "Add a module in the middle of the view  (Space, or hold a finger on the canvas)", "ADD");

    /// <summary>Framing the whole patch, the other thing a hand has no key for. Shown with <see cref="Add"/>.</summary>
    public Button Frame { get; } = ToolbarButtons.Drawn("frame", Glyphs.Frame(), "Bring the whole patch into view  (Ctrl+F)", "FRAME");

    /// <summary>Picking every module out, the key a hand with no Ctrl lacks. Shown with <see cref="Add"/>.</summary>
    public Button SelectAll { get; } = ToolbarButtons.Drawn("select-all", Glyphs.SelectAll(), "Select every module  (Ctrl+A)", "ALL");

    /// <summary>Adding what the clipboard holds. Shown with <see cref="Add"/>; Copy and Cut are on the inspector, beside the selection they take.</summary>
    public Button Paste { get; } = ToolbarButtons.Drawn("paste", Glyphs.Paste(), "Paste the modules on the clipboard into the middle of the view  (Ctrl+V)", "PASTE");

    /// <summary>Plays the patch as it stands in the viewer, in a tab of its own. Only in a page.</summary>
    public Button Viewer { get; } = ToolbarButtons.Drawn("view-it", Glyphs.Viewer(), "View it: play this patch in the viewer, in a tab of its own. The editor pauses behind it.", "VIEW");

    public ToggleButton Code { get; } = ToolbarButtons.Toggle("code", Glyphs.Code(), "Show the patch as text  (F2)", "TEXT");

    public ToggleButton Knobs { get; } =
        ToolbarButtons.Toggle("controls", Glyphs.Knob(), "Show the knob panel, for turning the patch by hand or from a MIDI controller  (Ctrl+K)", "KNOBS");

    /// <summary>Shows the keys along the foot of the window that play a MIDI In, for a finger. On the bar only while one listens.</summary>
    public ToggleButton Keys { get; } =
        ToolbarButtons.Toggle("keys", Glyphs.Keys(), "Show keys that play the patch's MIDI In, as the computer keyboard does.", "KEYS");

    /// <summary>
    /// Puts the picture in the wide column and the canvas where the picture was.
    /// Enabled only while there is a picture to put there.
    /// </summary>
    public ToggleButton Swap { get; } = ToolbarButtons.Toggle("swap", Glyphs.Swap(), NoPictureToSwapTip, "SWAP");

    /// <summary>Puts the column beside the canvas away and gives the canvas its width. Disabled while swapped.</summary>
    public ToggleButton Side { get; } = ToolbarButtons.Toggle("side", Glyphs.Side(), SideTip, "SIDE");

    /// <summary>Shows the transport row along the foot of the window, or gives its height to the canvas.</summary>
    public ToggleButton Transport { get; } =
        ToolbarButtons.Toggle("transport", Glyphs.Transport(), "Show the row that plays the patch: pause, the seek bar, its length, loop and Volume.", "ROW");

    /// <summary>Starts and stops a take (ADR-0080). What it shows follows <see cref="TakeMarked"/>. Only outside a page.</summary>
    public Button Record { get; } = ToolbarButtons.Drawn("record", Glyphs.Record(), RecordTip, "REC");

    /// <summary>Runs the patch for a few seconds from the playhead and pins what each output carries. Only outside a page.</summary>
    public Button Measure { get; } = ToolbarButtons.Drawn("measure", Glyphs.Measure(), MeasureTip, "MEASURE");

    /// <summary>What the record button offers while there is something to record.</summary>
    public const string RecordTip =
        "Record what the patch is doing now, knobs and all, as a video or a sound file.  (Ctrl+R)  "
        + "Press again to stop. Settings → Recording sets the count-in and the quality.";

    public const string NothingToRecordTip =
        "Nothing is wired into the Output, so there is nothing to record. "
        + "Patch something into its 'color' or its 'left'.";

    public const string StopTakeTip = "End this take and write the file.  (Ctrl+R)";

    public const string CountingTip = "Call off the count and record nothing.  (Ctrl+R)";

    public const string StillFinishingTip = "The last take is still being written.";

    public const string MeasureTip =
        "Measure: see the numbers each module is producing, shown next to it on the canvas. "
        + "Select modules to check only those. Press again to hide them, or to measure again after an edit.  (Ctrl+Shift+M)";

    public ToggleButton Assistant { get; } =
        ToolbarButtons.Toggle("assistant", Glyphs.Spark(), "Describe a patch and have one built.", "ASK");

    public Button Settings { get; } = ToolbarButtons.Drawn("settings", Glyphs.Settings(), "Open the settings.", "SETUP");

    public Button Plugins { get; } = ToolbarButtons.Drawn("plugins", Glyphs.Plug(), "Find, install and update plugins.", "PLUGINS");

    public Button Packs { get; } = ToolbarButtons.Drawn("packs", Glyphs.Plug(), "Find, install and remove module packs.", "PACKS");

    public Button About { get; } = ToolbarButtons.Drawn("about", Glyphs.About(), "What this is, who wrote it, and what it may be done with.", "ABOUT");

    /// <summary>The Flyback mark, first on the bar, back to the site's front page. Only where the host has one.</summary>
    public Button Home { get; } = ToolbarButtons.Drawn("home", new LogoMark { Width = 30, Height = 30 }, "Back to the Flyback site.");

    /// <summary>The bar itself.</summary>
    public Control View { get; }

    /// <param name="document">What Undo and Redo have behind and ahead of them.</param>
    /// <param name="presets">The preset slot, first on the bar.</param>
    /// <param name="assistants">Whether this window has an assistant.</param>
    /// <param name="recording">Whether a take is running, which no other patch may be opened under.</param>
    /// <param name="host">Whether the editor is in a page, whose bar has none of what a page cannot do.</param>
    /// <param name="settings">Whether the buttons are labeled.</param>
    public Toolbar(Document document, PresetSlot presets, Assistants assistants, Reactions reactions, IDialog dialog, RecordingState recording, EditorHost host, CanvasSection settings, Flyback.Editor.Packs.PackShelf packs)
    {
        this.document = document;
        this.recording = recording;
        FollowHistory();

        Open.Click += (_, _) => reactions.Raise(new OpenAsked());
        Save.Click += (_, _) => reactions.Raise(new SaveAsked());
        Undo.Click += (_, _) => reactions.Raise(new UndoAsked());
        Redo.Click += (_, _) => reactions.Raise(new RedoAsked());
        Add.Click += (_, _) => reactions.Raise(new ModuleAsked());
        Frame.Click += (_, _) => reactions.Raise(new FrameAsked());
        SelectAll.Click += (_, _) => reactions.Raise(new SelectAllAsked());
        Paste.Click += (_, _) => reactions.Raise(new PasteAsked());
        Viewer.Click += (_, _) => reactions.Raise(new ViewAsked());
        Code.IsCheckedChanged += (_, _) => reactions.Raise(new CodeAsked(Code.IsChecked == true));
        Knobs.IsCheckedChanged += (_, _) => reactions.Raise(new KnobsAsked(Knobs.IsChecked == true));
        Keys.IsCheckedChanged += (_, _) => reactions.Raise(new KeysAsked(Keys.IsChecked == true));
        Side.IsChecked = true;
        Side.IsCheckedChanged += (_, _) => reactions.Raise(new SideAsked(Side.IsChecked == true));
        Swap.IsCheckedChanged += (_, _) => reactions.Raise(new SwapAsked(Swap.IsChecked == true));
        Transport.IsChecked = true;
        Transport.IsCheckedChanged += (_, _) => reactions.Raise(new TransportAsked(Transport.IsChecked == true));
        Assistant.IsCheckedChanged += (_, _) => reactions.Raise(new AssistantAsked(Assistant.IsChecked == true));
        Record.Click += (_, _) => reactions.Raise(new RecordAsked());
        Measure.Click += (_, _) => reactions.Raise(new MeasureAsked());
        Settings.Click += (_, _) => reactions.Raise(new SettingsAsked());
        Plugins.Click += (_, _) => reactions.Raise(new PluginsAsked());
        Packs.Click += (_, _) => reactions.Raise(new PacksAsked());
        About.Click += async (_, _) => await Controls.About.Show(dialog);
        Home.Click += (_, _) => host.Home?.Invoke();

        // A locked canvas says why in its tip, and that is wasted unless a
        // disabled button is still allowed to show it. The same for a patch with
        // no picture to swap in, and for a side column the canvas is standing in.
        ToolTip.SetShowOnDisabled(Tidy, true);
        ToolTip.SetShowOnDisabled(Swap, true);
        ToolTip.SetShowOnDisabled(Side, true);
        ToolTip.SetShowOnDisabled(Record, true);

        // A Click says which button was pressed and nothing about what was held
        // down while it was, so that is read on the way in. The key offers both
        // layouts and so does the button, because a modifier is how a toolbar
        // offers the narrower of two things without a second glyph for it.
        var modifiers = KeyModifiers.None;

        Tidy.AddHandler(
            InputElement.PointerPressedEvent,
            (_, e) => modifiers = e.KeyModifiers,
            RoutingStrategies.Tunnel);

        Tidy.Click += (_, _) =>
        {
            reactions.Raise(new TidyAsked(OnlySelected: (modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0));
            modifiers = KeyModifiers.None;
        };

        Assistant.IsEnabled = assistants.Count > 0;
        ToolTip.SetTip(Assistant, assistants.Count > 0
            ? "Describe a patch and have one built. Nothing is sent until you ask, and what "
              + "comes back is an edit Ctrl+Z takes off again."
            : "This window has no assistant.");

        // What is done to the patch, in the order it is done: pick one, open or
        // save one, take an edit back. Tidy sits with undo and redo rather than
        // with the files, because it is an edit and is taken back like one.
        var patchwork = ToolbarButtons.Group();

        if (host.Home is not null) patchwork.Children.Add(Home);
        patchwork.Children.Add(presets.View);
        if (host.OffersViewer) patchwork.Children.Add(Viewer);

        if (host.OpensFiles)
        {
            patchwork.Children.Add(Open);
            patchwork.Children.Add(Save);
        }

        // First among the edits, where a hand looks for them; a mouse has the canvas for both.
        Add.IsVisible = Frame.IsVisible = SelectAll.IsVisible = Paste.IsVisible = false;

        patchwork.Children.Add(ToolbarButtons.Separator());
        patchwork.Children.Add(Add);
        patchwork.Children.Add(Frame);
        patchwork.Children.Add(SelectAll);
        patchwork.Children.Add(Paste);
        patchwork.Children.Add(Undo);
        patchwork.Children.Add(Redo);
        patchwork.Children.Add(Tidy);
        patchwork.Children.Add(ToolbarButtons.Separator());
        if (host.Assists) patchwork.Children.Add(Assistant);
        patchwork.Children.Add(Code);
        patchwork.Children.Add(Knobs);
        patchwork.Children.Add(Keys);
        patchwork.Children.Add(Swap);
        patchwork.Children.Add(Side);
        patchwork.Children.Add(Transport);

        if (host.Measures || host.Records) patchwork.Children.Add(ToolbarButtons.Separator());
        if (host.Measures) patchwork.Children.Add(Measure);
        if (host.Records) patchwork.Children.Add(Record);

        // The other end of the bar, because none of these is about the patch:
        // they are the program itself, and a thing reached for once a session
        // does not belong in the path of the things reached for constantly.
        var program = ToolbarButtons.Group();

        program.Children.Add(Settings);

        Action? showPacks = null;

        if (host.InstallsPlugins) program.Children.Add(Plugins);

        // Where plugins are not installed, packs have a window of their own, shown once one is installed.
        else if (packs.Installs)
        {
            void ShowPacks()
            {
                var wanted = packs.Installed().Count > 0;

                if (wanted == program.Children.Contains(Packs)) return;
                if (wanted) program.Children.Insert(program.Children.IndexOf(Settings) + 1, Packs);
                else program.Children.Remove(Packs);
            }

            ShowPacks();
            showPacks = ShowPacks;
        }

        if (host.ShowsAbout) program.Children.Add(About);

        // Left to right, rather than the program group docked to the far edge —
        // everything reached from the toolbar sits together at the near side instead
        // of one end chasing the window's width. One row however narrow the window:
        // what does not fit folds into the menu at the end. Unmargined itself: each
        // group carries its own margin already, from ToolbarButtons.Group(), and a
        // second one here would double the gaps.
        var bar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var programRule = ToolbarButtons.Separator();

        bar.Children.Add(patchwork);
        bar.Children.Add(programRule);
        bar.Children.Add(program);

        // The first to fold is the first listed: the program's own buttons, reached
        // for once a session, before the files, and the views last.
        Overflow = new ToolbarOverflow(
            bar,
            [
                (About, "About"),
                (Plugins, "Plugins"),
                (Packs, "Packs"),
                (Settings, "Settings"),
                (Swap, "Swap the preview and the canvas"),
                (Assistant, "Assistant"),
                (Tidy, "Lay out the modules"),
                (Save, "Save…"),
                (Open, "Open…"),
                (Viewer, "View it"),
                (Code, "Show the patch as text"),
                (Keys, "Keys on the screen"),
                (Knobs, "Knob panel"),
                (Transport, "Transport row"),
                (Redo, "Redo"),
                (Measure, "Measure"),
                (Record, "Record"),
                (SelectAll, "Select every module"),
                (Paste, "Paste"),
                (Frame, "Bring the whole patch into view"),
            ],
            [(program, programRule)]);

        bar.Children.Add(Overflow.More);

        View = new Border
        {
            Background = new SolidColorBrush(Colors.Toolbar),
            BorderBrush = new SolidColorBrush(Colors.Edge),
            BorderThickness = new Thickness(0, 0, 0, 1),
            ClipToBounds = true,
            Child = bar,
        };

        View.SizeChanged += (_, e) => Overflow.Fit(e.NewSize.Width);

        if (showPacks is not null)
        {
            packs.Changed += () =>
            {
                showPacks();
                Overflow.Fit(View.Bounds.Width);
            };
        }

        // Every button with a legend under its symbol.
        ContentControl[] labeled =
        [
            presets.Button, Viewer, Open, Save, Add, Frame, SelectAll, Paste, Undo, Redo, Tidy,
            Assistant, Code, Knobs, Keys, Swap, Side, Transport, Measure, Record, Settings, Plugins, Packs, About,
        ];

        Overflow.Legends = shown =>
        {
            foreach (var button in labeled) ToolbarButtons.ShowLegend(button, shown);
        };

        Label(settings.ToolbarLabels);
        settings.ToolbarLabelsShown += Label;
    }

    /// <summary>Whether the settings ask for legends; the bar drops them while the window is too narrow.</summary>
    public bool Labeled { get; private set; }

    /// <summary>Shows the legends under the buttons, or hides them for a lower bar.</summary>
    private void Label(bool shown)
    {
        Labeled = shown;

        Overflow.LegendsWanted = shown;
        Overflow.Fit(View.Bounds.Width);
    }

    /// <summary>The menu what does not fit on the bar folds into.</summary>
    public ToolbarOverflow Overflow { get; }

    /// <summary>The code button follows the view, however the view was switched.</summary>
    public Task On(ViewChanged notice)
    {
        if (Code.IsChecked != notice.ShowingCode) Code.IsChecked = notice.ShowingCode;

        return Task.CompletedTask;
    }

    public Task On(HistoryChanged notice)
    {
        FollowHistory();
        return Task.CompletedTask;
    }

    public Task On(EditStateChanged notice)
    {
        FollowHistory();
        return Task.CompletedTask;
    }

    public Task On(ConversationChanged notice)
    {
        FollowHistory();
        return Task.CompletedTask;
    }

    /// <summary>Grays Undo and Redo out when there is nothing behind or ahead.</summary>
    private void FollowHistory()
    {
        Undo.IsEnabled = document.CanUndo;
        Redo.IsEnabled = document.CanRedo;
    }

    /// <summary>What laying out means, and whether it is worth doing, follows who owns the patch and which view is showing.</summary>
    public Task On(OwnershipChanged notice)
    {
        FollowHistory();
        Tidy.IsEnabled = notice.ShowingCode || !notice.Owned;

        ToolTip.SetTip(Tidy, notice.ShowingCode
            ? "Fold the long lines so the patch reads down the page  (Ctrl+L)"
            : notice.Owned
                ? "The text is the document, so the canvas is laid out from it on every "
                  + "apply. Fold the text instead."
                : TidyTip);

        return Task.CompletedTask;
    }

    public Task On(Touched notice)
    {
        Add.IsVisible = Frame.IsVisible = SelectAll.IsVisible = Paste.IsVisible = true;
        Overflow.Fit(View.Bounds.Width);
        return Task.CompletedTask;
    }

    /// <summary>The Record button shows what pressing it would do now, and no other patch is opened under a take.</summary>
    public Task On(TakeMarked notice)
    {
        Open.IsEnabled = !recording.Running;
        Record.IsEnabled = notice.Mode is TakeMode.Ready or TakeMode.Counting or TakeMode.Recording;

        var look = (Stop: notice.Mode is TakeMode.Counting or TakeMode.Recording, Red: notice.Mode is TakeMode.Recording);

        if (look != recordLook)
        {
            recordLook = look;
            ToolbarButtons.SetIcon(Record, look.Red ? Glyphs.Stop(ink: RecordingInk) : look.Stop ? Glyphs.Stop() : Glyphs.Record());
        }

        ToolTip.SetTip(Record, notice.Mode switch
        {
            TakeMode.Recording => StopTakeTip,
            TakeMode.Counting => CountingTip,
            TakeMode.Finishing => StillFinishingTip,
            TakeMode.Ready => RecordTip,
            _ => NothingToRecordTip,
        });

        return Task.CompletedTask;
    }

    /// <summary>The Measure button shows what pressing it would do now.</summary>
    public Task On(MeasureModeChanged notice)
    {
        ToolbarButtons.SetIcon(Measure, notice.Mode switch
        {
            MeasureMode.Running => Glyphs.MeasureCancel(),
            MeasureMode.Shown => Glyphs.MeasureHide(),
            _ => Glyphs.Measure(),
        });

        ToolTip.SetTip(Measure, notice.Mode switch
        {
            MeasureMode.Running => "Cancel the measurement  (Ctrl+Shift+M)",
            MeasureMode.Shown => "Hide the measurements  (Ctrl+Shift+M)",
            _ => MeasureTip,
        });

        return Task.CompletedTask;
    }
}
