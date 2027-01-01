using Avalonia.Threading;
using Flyback.Core.Graph;
using Flyback.Editor.Canvas;
using Flyback.Editor.Hubs;
using Flyback.Editor.Midi;
using Flyback.Editor.Notices;
using Flyback.Editor.Statistics;
using Flyback.Engine.Language;
using Flyback.Host;
using Flyback.Ui.Audio;
using Flyback.Ui.Controls;
using Flyback.Ui.Midi;

namespace Flyback.Editor.Knobs;

/// <summary>
/// The panel knobs: adding and turning them, linking sockets to them on the canvas,
/// and learning the MIDI controller one follows (ADR-0086, ADR-0148).
/// </summary>
/// <remarks>
/// The knob panel is shown and hidden by the window, which owns the row it stands
/// in; this asks for it with <see cref="KnobsWanted"/> when a knob needs to be seen.
/// </remarks>
internal sealed class PanelKnobs : IKnobRequests, IReactTo<PatchCompiled>, IReactTo<DocumentArrived>, IReactTo<KnobChosen>, IReactTo<ViewChanged>, IReactTo<OwnershipChanged>
{
    private readonly NodeEditor editor;
    private readonly TextWriteBack writeBack;
    private readonly PreviewHost preview;
    private readonly IAudioEngine audio;
    private readonly MidiHub midi;
    private readonly ReportLine report;

    /// <summary>Knob positions heard from hardware and not yet shown, keyed by knob.</summary>
    private readonly Dictionary<Guid, float> heard = [];

    private readonly Lock heardGate = new();

    private bool heardPosted;

    private readonly MidiLearn learning;

    /// <summary>How many knobs the panel last showed, so a patch arriving with some opens it.</summary>
    private int knobsShown;

    /// <summary>Whether the open patch has been told its panel holds more than it may.</summary>
    private bool overSaid;

    /// <summary>The knob panel itself.</summary>
    public ControlsPanel View { get; } = new() { IsVisible = false };

    /// <summary>The knobs over the picture while it has the window.</summary>
    public StageKnobs Stage { get; } = new() { IsVisible = false };

    /// <summary>The knobs over the picture on another monitor, while it is there.</summary>
    public StageKnobs? Away
    {
        get => away;
        set
        {
            away = value;
            if (away is not null) away.KnobGrid = knobGrid;
        }
    }

    private StageKnobs? away;

    /// <summary>The fixed grid every set of knobs stands in, or null where they wrap.</summary>
    public KnobGrid? KnobGrid
    {
        get => knobGrid;
        set
        {
            knobGrid = value;
            View.KnobGrid = value;
            foreach (var stage in Stages) stage.KnobGrid = value;
        }
    }

    private KnobGrid? knobGrid;

    /// <summary>What turns the program's live values, from the panel and from hardware.</summary>
    private readonly ControlHub hub;

    /// <summary>The instruments Flyback knows by name, shipped and the user's own.</summary>
    private readonly InstrumentLibrary instruments;

    /// <summary>Whether the picture has the window, where the knobs over it are shown.</summary>
    public bool OverPicture { get; set; }

    private readonly Reactions reactions;
    private readonly Usage usage;

    public PanelKnobs(
        NodeEditor editor,
        TextWriteBack writeBack,
        ReportLine report,
        PreviewHost preview,
        IAudioEngine audio,
        MidiHub midi,
        ControlHub hub,
        InstrumentLibrary instruments,
        Reactions reactions,
        Usage usage)
    {
        this.reactions = reactions;
        this.usage = usage;
        this.hub = hub;
        this.instruments = instruments;
        this.editor = editor;
        this.writeBack = writeBack;
        this.preview = preview;
        this.audio = audio;
        this.midi = midi;
        learning = new MidiLearn(midi, report);
        this.report = report;

        hub.Turned += (id, value) =>
        {
            preview.Refresh();

            lock (heardGate)
            {
                heard[id] = value;
                if (heardPosted) return;
                heardPosted = true;
            }

            Dispatcher.UIThread.Post(ShowHeard);
        };

        View.Reading = (id, value) => StageKnobs.Reading(editor.History.Patch, id, value);

        View.Label = binding => instruments.Label(binding, Source(binding.Device));
        View.Explain = binding => instruments.Describe(binding, Source(binding.Device));

        View.Instruments = () => PanelInstrument.PluggedIn(midi, instruments);

        View.Describe = id =>
        {
            var names = ControlMap.Following(editor.History.Patch, id)
                .Select(f => NodeCatalog.Get(f.Node.TypeId) is { } def && f.Port < def.Inputs.Count
                    ? $"{f.Node.Title(def)} › {def.Inputs[f.Port].Name}"
                    : null)
                .OfType<string>()
                .ToList();

            return names.Count == 0 ? "Follows nothing yet. Click its name, then sockets, to link them." : string.Join(", ", names);
        };

        View.Turning += Turn;
        Stage.Turning += Turn;
        View.TurnEnded += writeBack.LetGoOfKnob;
        Stage.TurnEnded += writeBack.LetGoOfKnob;

        View.Logarithmic = id =>
        {
            var links = ControlMap.Following(editor.History.Patch, id).ToList();

            return links.Count == 0 ? null : links.All(f => f.Link.Knee > 0f);
        };

        editor.Linking.SocketPicked += (_, pick) => PickSocket(pick);
        editor.Linking.Changed += () => View.Linking = editor.Linking.Control;

        // Another patch, or another step of this one, is not the one the linking began on.
        editor.History.Replaced += (_, how) =>
        {
            if (how is Replacement.Opened or Replacement.Restored) Link(null);
        };

        View.Requests = this;
    }

    void IKnobRequests.ToggleLink(Guid id) => Link(editor.Linking.Control == id ? null : id);

    void IKnobRequests.Learn(Guid id, bool onward) => _ = LearnAsync(id, onward);

    void IKnobRequests.Bind(Guid id, MidiBinding binding)
    {
        if (editor.History.Patch.Control(id) is not { } control) return;

        learning.Cancel();
        control.Midi = binding;
        editor.History.Record();
        writeBack.PanelEdited();
        report.Say($"'{control.Name}' follows {instruments.Describe(binding, Source(binding.Device))}.");
    }

    void IKnobRequests.Add()
    {
        if (editor.History.Patch.ControlsFull) return;

        usage.Count(Used.Knob);

        var added = editor.History.Patch.AddControl();

        editor.History.Record();
        writeBack.PanelEdited();
        Link(added.Id);
    }

    void IKnobRequests.Forget(Guid id)
    {
        if (editor.History.Patch.Control(id) is not { } control) return;

        control.Midi = null;
        editor.History.Record();
        writeBack.PanelEdited();
    }

    void IKnobRequests.Rename(Guid id, string name)
    {
        if (editor.History.Patch.Control(id) is not { } control) return;

        control.Name = name;
        editor.History.Record();
        writeBack.PanelEdited();
    }

    void IKnobRequests.SweepInDecades(Guid id, bool inDecades)
    {
        if (editor.History.Patch.Control(id) is not { } knob) return;

        var following = ControlMap.Following(editor.History.Patch, id).ToList();

        foreach (var (node, port, link) in following)
        {
            if (NodeCatalog.Get(node.TypeId) is not { } def || port >= def.Inputs.Count) continue;

            var swept = link.Swept(inDecades, def.Inputs[port]);
            ControlMap.Link(node, port, swept);
            writeBack.Turned(node.Id, port);

            // One socket keeps reading what it read, so the switch is not heard.
            if (following.Count == 1)
            {
                knob.Value = swept.Inverse(link.At(knob.Value));
                hub.Set(id, knob.Value);
            }
        }

        editor.History.Record();
        writeBack.LetGoOfKnob(id);
    }

    void IKnobRequests.PlayAs(Guid id, ControlKind kind)
    {
        if (editor.History.Patch.Control(id) is not { } control || control.Kind == kind) return;

        control.Kind = kind;

        // A button is on only while held, so it starts off whatever the knob was at.
        if (kind == ControlKind.Button) control.Value = 0;

        // A knob is turned by a controller, never struck by a pad.
        if (kind == ControlKind.Knob && control.Midi is { Note: true }) control.Midi = null;

        hub.Set(id, control.Value);
        editor.History.Record();
        writeBack.PanelEdited();
        report.Say($"'{control.Name}' is played as a {PanelDeclaration.Word(kind)}.");
    }

    void IKnobRequests.Hold(Guid id, bool held)
    {
        if (editor.History.Patch.Control(id) is not { } control) return;

        control.Held = held;
        editor.History.Record();
        writeBack.PanelEdited();
        report.Say(held ? $"'{control.Name}' stays where it is when the panel is randomized." : $"'{control.Name}' is randomized with the rest.");
    }

    void IKnobRequests.Move(Guid id, int index)
    {
        if (!editor.History.Patch.MoveControl(id, index)) return;

        editor.History.Record();
        writeBack.PanelEdited();
    }

    void IKnobRequests.Swap(Guid first, Guid second)
    {
        if (!editor.History.Patch.SwapControls(first, second)) return;

        editor.History.Record();
        writeBack.PanelEdited();
    }

    void IKnobRequests.Remove(Guid id)
    {
        if (editor.Linking.Control == id) Link(null);
        if (View.Learning == id) learning.Cancel();

        var followed = ControlMap.Following(editor.History.Patch, id).Select(f => (f.Node.Id, f.Port)).ToList();

        if (!editor.History.Patch.RemoveControl(id)) return;

        editor.History.Record();

        foreach (var (node, port) in followed) writeBack.Turned(node, port);
        writeBack.HandCameOff();
        writeBack.PanelEdited();
    }

    /// <summary>A knob turned by hand, on the panel or over the picture.</summary>
    public void Turn(Guid id, float value)
    {
        if (editor.History.Patch.Control(id) is not { } control) return;

        control.Value = value;
        hub.Set(id, control.Value);
        View.Move(id, control.Value, heard: false);
        foreach (var stage in Stages) stage.Move(id, control.Value);
        editor.InvalidateVisual();
        preview.Refresh();
    }

    /// <summary>Every set of knobs over a picture: the window's own, and the other monitor's while it has one.</summary>
    private IEnumerable<StageKnobs> Stages => Away is { } other ? [Stage, other] : [Stage];

    /// <summary>
    /// Puts the knobs over the picture where it is full screen, they are wanted and
    /// the patch has any.
    /// </summary>
    public void SyncStages()
    {
        Stage.IsVisible = OverPicture && Stage.Any;

        if (Away is { } other) other.IsVisible = other.Any;
    }

    public Task On(PatchCompiled notice)
    {
        Refresh();
        return Task.CompletedTask;
    }

    /// <summary>A knob follows a controller of the patch that was open, so a new one starts with none.</summary>
    public Task On(DocumentArrived notice)
    {
        hub.Forget();
        overSaid = false;
        return Task.CompletedTask;
    }

    /// <summary>Redraws the panel from the patch. Called after every recompile.</summary>
    public void Refresh()
    {
        var knobs = editor.History.Patch.Controls ?? [];

        hub.Follow(editor.History.Patch, preview.Live, audio.Live);
        View.Show(knobs);
        foreach (var stage in Stages) stage.Show(editor.History.Patch);
        SyncStages();

        if (knobs.Count > 0 && knobsShown == 0) reactions.Raise(new KnobsWanted());
        knobsShown = knobs.Count;

        if (knobs.Count <= Patch.MostControls) overSaid = false;
        else if (!overSaid)
        {
            overSaid = true;
            report.Say($"This patch's panel has {knobs.Count} controls, past the {Patch.MostControls} a panel holds. All are kept, but no more can be added until some are removed.");
        }

        if (editor.Linking.Control is { } linking && editor.History.Patch.Control(linking) is null) Link(null);
    }

    /// <summary>The text is showing, so the canvas the sockets are clicked on is not.</summary>
    public Task On(ViewChanged notice)
    {
        if (notice.ShowingCode) Link(null);
        return Task.CompletedTask;
    }

    /// <summary>The text owns the patch, which a link made on the canvas would not reach.</summary>
    public Task On(OwnershipChanged notice)
    {
        if (notice.Owned) Link(null);
        return Task.CompletedTask;
    }

    /// <summary>Starts linking sockets to a knob, or stops with null.</summary>
    public void Link(Guid? control)
    {
        if (control is not null && editor.History.Locked)
        {
            report.Say(TextOwns);
            control = null;
        }

        editor.Linking.Control = control;

        if (control is { } id && editor.History.Patch.Control(id) is { } knob)
        {
            reactions.Raise(new KnobsWanted());
            report.Say($"Click sockets on the canvas to link them to '{knob.Name}', or a linked one to let it go. Esc when done.");
        }
    }

    private const string TextOwns = "The text owns this patch, so its sockets cannot be linked to a knob on the canvas.";

    /// <summary>Links a clicked socket to the knob being linked, or lets it go if it already follows it.</summary>
    private void PickSocket(SocketPick pick)
    {
        if (editor.Linking.Control is not { } id || editor.History.Patch.Control(id) is not { } knob) return;

        if (editor.History.Locked)
        {
            report.Say(TextOwns);
            Link(null);
            return;
        }

        if (ControlMap.KnobOn(editor.History.Patch, editor.History.Patch.Find(pick.Node)!, pick.Port)?.Knob == knob)
            LetGo(pick, knob);
        else if (Follow(pick, knob) is { } said)
            report.Say($"{said} Esc when done.");
    }

    /// <summary>A knob picked from the list that drops from a socket on the canvas.</summary>
    public Task On(KnobChosen notice)
    {
        var patch = editor.History.Patch;

        if (editor.History.Locked)
        {
            report.Say(TextOwns);
            return Task.CompletedTask;
        }

        if (patch.Find(notice.Pick.Node) is not { } node) return Task.CompletedTask;

        if (notice.Unlink)
        {
            if (notice.Control is { } id && patch.Control(id) is { } linked && ControlMap.Of(node, notice.Pick.Port) is not null)
                LetGo(notice.Pick, linked);

            return Task.CompletedTask;
        }

        // The knob it already follows was picked, which changes nothing.
        if (notice.Control is { } same && ControlMap.Of(node, notice.Pick.Port)?.Control == same) return Task.CompletedTask;

        var added = notice.Control is null;

        if (added && patch.ControlsFull) return Task.CompletedTask;

        var knob = notice.Control is { } chosen ? patch.Control(chosen) : patch.AddControl();

        if (knob is null) return Task.CompletedTask;

        if (added) usage.Count(Used.Knob);

        if (Follow(notice.Pick, knob) is { } said)
        {
            report.Say(said);
            reactions.Raise(new KnobsWanted());
            if (added) writeBack.PanelEdited();
        }
        else if (added)
        {
            patch.RemoveControl(knob.Id);
        }

        return Task.CompletedTask;
    }

    /// <summary>Links a socket to a knob as one step to undo, and says so; null where it cannot follow one.</summary>
    private string? Follow(SocketPick pick, PatchControl knob)
    {
        if (editor.History.Patch.Find(pick.Node) is not { } node || NodeCatalog.Get(node.TypeId) is not { } def) return null;
        if (pick.Port >= def.Inputs.Count) return null;

        var spec = def.Inputs[pick.Port];
        var socket = $"{node.Title(def)} › {spec.Name}";

        if (editor.History.Patch.IncomingTo(node.Id, pick.Port) is not null || !NodeCatalog.Turns(def, pick.Port))
        {
            report.Say($"'{socket}' cannot follow a knob: only a socket resting on its own knob can.");
            return null;
        }

        var resting = node.Number(pick.Port, spec);
        var link = knob.Kind == ControlKind.Knob ? ControlLink.For(knob.Id, spec, resting) : ControlLink.Flipping(knob.Id, spec, resting);

        // A knob linked for the first time is turned to where the socket already is,
        // so linking changes nothing that is heard or seen.
        if (!ControlMap.Following(editor.History.Patch, knob.Id).Any())
        {
            knob.Value = link.Inverse(resting);
            hub.Set(knob.Id, knob.Value);
        }

        ControlMap.Link(node, pick.Port, link);
        editor.History.Record();
        usage.Count(Used.Linked);
        return $"'{socket}' follows '{knob.Name}' from {spec.Format(link.Min)} to {spec.Format(link.Max)}.";
    }

    /// <summary>Lets a socket go of its knob, leaving it at the value the knob gave it.</summary>
    private void LetGo(SocketPick pick, PatchControl knob)
    {
        if (editor.History.Patch.Find(pick.Node) is not { } node || NodeCatalog.Get(node.TypeId) is not { } def) return;

        ControlMap.LetGo(node, pick.Port, knob);
        editor.History.Record();

        var name = pick.Port < def.Inputs.Count ? def.Inputs[pick.Port].Name : "?";
        report.Say($"'{node.Title(def)} › {name}' no longer follows '{knob.Name}'.");
    }

    /// <summary>
    /// Waits for a controller to move and binds the knob to it, and
    /// <paramref name="onward"/> goes on to the next knob and the next until the
    /// panel ends or Escape stops it. The controller just learned is not taken
    /// again for the knob after, since the hand that turned it is still on it.
    /// </summary>
    private async Task LearnAsync(Guid id, bool onward = false)
    {
        if (editor.History.Patch.Control(id) is null) return;

        Link(null);

        if (learning.Start("No MIDI device is plugged in, so there is no controller to learn.") is not { } cancel) return;

        var knobs = editor.History.Patch.Controls ?? [];
        var from = knobs.FindIndex(knob => knob.Id == id);
        var run = onward ? knobs.Skip(from).Select(knob => knob.Id).ToList() : [id];

        var showing = id;

        reactions.Raise(new KnobsWanted());

        try
        {
            MidiBinding? last = null;

            for (var i = 0; i < run.Count; i++)
            {
                if (editor.History.Patch.Control(run[i]) is not { } knob) continue;

                showing = knob.Id;
                View.Learning = knob.Id;
                var ask = knob.Kind == ControlKind.Knob ? "Move a knob or fader" : "Press a button or a pad";

                report.Say(run.Count == 1
                    ? $"{ask} on your controller for '{knob.Name}'. Esc to stop."
                    : $"{ask} on your controller for '{knob.Name}' ({i + 1} of {run.Count}). Esc to stop.");

                var moved = await hub.LearnAsync(cancel.Devices, cancel.Token, last, kind: knob.Kind);

                if (moved is null || editor.History.Patch.Control(knob.Id) is not { } still) return;

                var source = Source(moved.Device);
                var binding = Settled(moved, source);

                still.Midi = binding;
                editor.History.Record();
                usage.Count(Used.Learned);
                writeBack.PanelEdited();
                last = moved;

                var latching = binding.Latching ? " It holds itself down, so the switch follows it rather than flipping at each press." : string.Empty;

                report.Say(instruments.For(source ?? default) is not null
                    ? $"'{still.Name}' follows {instruments.Describe(binding, source)}.{latching}"
                    : $"'{still.Name}' follows {binding.Label} on {source?.Name ?? binding.Device}.{latching}");
            }
        }
        finally
        {
            // Only where this is still the learn under way. One that gave way to
            // another ends after the other has begun, and the other may be for
            // this same knob — whose "move a controller" it would be wiping.
            if (cancel.End() && View.Learning == showing) View.Learning = null;
        }
    }

    /// <summary>
    /// The binding a learn stores: on the channel the controller moved on where
    /// the instrument keeps a track per channel, since the same knob on every
    /// track sends the same number, and on any channel otherwise, so a
    /// controller moved to another channel goes on turning the knob.
    /// </summary>
    private MidiBinding Settled(MidiBinding moved, MidiSource? source) =>
        instruments.For(source ?? default) is { Tracks.Count: > 0 } ? moved : moved with { Channel = 0 };

    /// <summary>The instrument with this id as it is plugged in now, or null while it is not.</summary>
    private MidiSource? Source(string id) =>
        midi.Sources.FirstOrDefault(s => s.Id == id) is { Id: not null } source ? source : null;

    /// <summary>Escape stopped linking and learning, for a learn this does not own.</summary>
    public event Action? ModesStopped;

    /// <summary>Stops linking and learning, and says whether there was either to stop.</summary>
    public bool StopModes()
    {
        var stopped = editor.Linking.Control is not null || learning.Active || hub.Learning;

        learning.Cancel();
        Link(null);
        ModesStopped?.Invoke();

        return stopped;
    }

    /// <summary>Shows what hardware has done to the knobs since this last ran. On the UI thread.</summary>
    private void ShowHeard()
    {
        Dictionary<Guid, float> moved;

        lock (heardGate)
        {
            moved = new(heard);
            heard.Clear();
            heardPosted = false;
        }

        foreach (var (id, value) in moved)
        {
            if (editor.History.Patch.Control(id) is not { } control) continue;

            control.Value = value;
            View.Move(id, value, heard: true);
            foreach (var stage in Stages) stage.Move(id, value);
        }

        editor.InvalidateVisual();
    }
}
