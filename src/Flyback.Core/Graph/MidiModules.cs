using Flyback.Core.Compile;
using Flyback.Core.Graph.Extras;
using static Flyback.Core.Graph.Sockets;

namespace Flyback.Core.Graph;

/// <summary>The modules that read MIDI: a keyboard, a file and a clock.</summary>
internal static class MidiModules
{
    /// <summary>
    /// The module that is played rather than programmed. Named here because the
    /// shell has to ask whether a patch holds one — a keyboard nothing is
    /// listening to should not be swallowing keystrokes.
    /// </summary>
    internal const string MidiTypeId = "midi.in";

    /// <summary>
    /// The module that plays a MIDI file. Named here because the editor, the
    /// compiler and the assistant all have to ask whether a given node is it — see
    /// <see cref="MidiFileExtra"/>.
    /// </summary>
    internal const string MidiFileTypeId = "midi.file";

    /// <summary>The module that keeps a patch to an instrument's clock.</summary>
    internal const string ClockTypeId = "midi.clock";

    /// <summary>
    /// How long a Clock In takes to smooth out a tick that landed early or late:
    /// the slip it absorbed is let go over about this many seconds.
    /// </summary>
    private const float ClockSettle = 0.25f;

    private static readonly MidiExtra Played = new();

    internal static IEnumerable<NodeDef> Defs()
    {
        yield return new NodeDef(
            MidiTypeId, "MIDI In", ModuleCategories.Sources,
            [],
            [
                new PortSpec("pitch", PortKind.Scalar, 60f, 0f, 127f, -1, PortDisplay.Note) { Help = "The current note." },
                Num("gate", 0f, 0f, 1f) with
                {
                    Help = "High while a key is held. Drops for an instant as each new note lands, so "
                        + "legato notes still retrigger an envelope.",
                },
                Num("velocity", 0f, 0f, 1f) with { Help = "Follows note strength." },
                Num("trigger", 0f, 0f, 1f) with { Help = "Fires on each note start." },
            ],
            EmitMidi,
            "Keyboard or MIDI input. The index selects a polyphonic voice; 'channel' hears one of "
            + "an instrument's channels, or every one at 0; 'voices' above 1 plays that many notes at "
            + "once down polyphonic wires.")
        {
            Words = "keyboard, MIDI notes",
            Extras = [Played],
            StartsVoices = Played.Voices,
        };

        yield return new NodeDef(
            MidiFileTypeId, "MIDI File", ModuleCategories.Sources,
            [Domain("in", "The playback position, in seconds. Time without a wire, so it plays from the start.")],
            [
                new PortSpec("pitch", PortKind.Scalar, 60f, 0f, 127f, -1, PortDisplay.Note) { Help = "The current note." },
                Num("gate", 0f, 0f, 1f) with
                {
                    Help = "High while a note is held. Drops for an instant as each new note lands, so "
                        + "legato notes still retrigger an envelope.",
                },
                Num("velocity", 0f, 0f, 1f) with { Help = "Follows note strength." },
                Num("trigger", 0f, 0f, 1f) with { Help = "Fires on each note start." },
                Num("length") with { Help = "The file's length in seconds, for loop timing or scrubbing." },
            ],
            EmitMidiFile,
            "Plays a .mid file as a MIDI In would play a keyboard. 'voice' takes one of the notes held "
            + "at once, so several of these on one file play a chord; 'channel' hears one of the file's "
            + "channels. The file path is stored with the patch, so moving or renaming it will break playback.")
        {
            Words = "play a MIDI file",
            Extras = [new MidiFileExtra(), new MidiLineExtra()],
        };

        yield return new NodeDef(
            ClockTypeId, "Clock In", ModuleCategories.Timing,
            [
                Domain("in", "The clock the beat is carried forward on between ticks: Time without a wire."),
                Num("nudge", 0f, -100f, 100f) with
                {
                    Help = "Milliseconds to run ahead of what it follows, or behind it below nought, on top of "
                        + "the sound device's own latency. Turn it until the two kicks land as one.",
                },
            ],
            [
                Num("beats") with
                {
                    Help = "The beats since the machine pressed Start, held while it is stopped, or since the "
                        + "beat was found in music. Patch it into the 'in' of a sequencer for one step per beat.",
                },
                Num("bpm", 120f, 20f, 300f) with { Help = "The tempo it follows." },
                Num("running", 0f, 0f, 1f) with { Help = "High between Start and Stop, or once a beat is found." },
                Num("reset", 0f, 0f, 1f) with { Help = "Fires on Start, or when a beat is found." },
            ],
            EmitClock,
            "The clock of a drum machine or sequencer, followed, or the beat in the music the Line In hears, "
            + "kick or none. Music takes a few seconds to find and may be heard at half or double its "
            + "tempo; where the bar starts is not known. Wear headphones, or it follows its own sound.")
        {
            Words = "follow an external clock",
            Extras = [new MidiClockExtra()],
        };
    }

    /// <summary>
    /// An instrument's clock, read as a line through its latest tick.
    /// </summary>
    /// <remarks>
    /// The shell publishes the beat as of the latest tick, which moves in steps
    /// of a twenty-fourth, and the rate it is moving at. Neither is enough on its
    /// own at 192,000 evaluations a second, so the program keeps the moment the
    /// beat last changed in a cell and runs the line <c>beat + rate × (in − at)</c>
    /// from there, against its own clock.
    /// <para>
    /// A sample is evaluated a lead before it is heard: the device's latency,
    /// which the player writes under <see cref="MidiSignal.LeadKey"/>, plus
    /// 'nudge'. So a tick is anchored that much earlier than it was seen, and the
    /// beat heard is the beat the instrument is on. A changed lead lands on the
    /// next tick and is eased like any other jump.
    /// </para>
    /// <para>
    /// A tick lands early or late by the jitter of the cable and by wherever the
    /// speakers' buffer happened to be, so the line jumps a little each time it
    /// is re-anchored, and again when the tempo moves or a Stop takes the rate
    /// away. The jump is absorbed into a slip cell and let go over
    /// <see cref="ClockSettle"/>, which keeps 'beats' continuous; a jump of half
    /// a beat or more is the transport, not jitter, and is let straight through,
    /// as is a Start. Without a memory (ADR-0041) the beat is read as published.
    /// </para>
    /// </remarks>
    private static Slot[] EmitClock(Emitter em, EmitContext node)
    {
        var state = node.Extra<ExtraState>(MidiClockExtra.StateKey);
        var device = state?.Chosen(MidiClockExtra.DeviceField);

        if (string.IsNullOrWhiteSpace(device)) device = MidiSources.Keyboard;

        var beat = em.Live(MidiSignal.ClockKey(device, MidiSignal.Beat));
        var rate = em.Live(MidiSignal.ClockKey(device, MidiSignal.Rate));
        var bpm = em.Live(MidiSignal.ClockKey(device, MidiSignal.Bpm));
        var running = em.Live(MidiSignal.ClockKey(device, MidiSignal.Running));
        var starts = em.Live(MidiSignal.ClockKey(device, MidiSignal.Starts));

        var now = node[0];
        var lead = em.Add(em.Live(MidiSignal.LeadKey), em.Mul(node[1], 0.001f));
        var memory = em.HasMemory();

        var beatCell = em.AllocateUnitSlot();
        var atCell = em.AllocateUnitSlot();
        var rateCell = em.AllocateUnitSlot();
        var slipCell = em.AllocateUnitSlot();

        var wasBeat = em.UnitRead(beatCell);
        var wasAt = em.UnitRead(atCell);
        var wasRate = em.UnitRead(rateCell);
        var wasSlip = em.UnitRead(slipCell);

        // Half a tick, because the beat moves by whole ones.
        var ticked = em.Binary(OpCode.Step, em.Constant(0.5f / MidiSignal.TicksPerBeat), em.Unary(OpCode.Abs, em.Sub(beat, wasBeat)));

        // A Continue: the rate comes back before the next tick does, and the
        // line has to run from now rather than from the tick before the Stop.
        var wasStill = em.Sub(em.Constant(1f), em.Binary(OpCode.Step, em.Constant(1e-6f), em.Unary(OpCode.Abs, wasRate)));
        var woke = em.Mul(wasStill, em.Binary(OpCode.Step, em.Constant(1e-6f), em.Unary(OpCode.Abs, rate)));

        var arrived = em.Binary(OpCode.Max, ticked, woke);
        var at = em.Add(wasAt, em.Mul(arrived, em.Sub(em.Sub(now, lead), wasAt)));
        var expected = em.Add(beat, em.Mul(memory, em.Mul(rate, em.Sub(now, at))));

        // Where the line as it was says the beat is now, against where the line
        // as it is now says: the difference is a tick landing off the line, a
        // tempo moving or a Stop, and none of them is time passing.
        var predicted = em.Add(wasBeat, em.Mul(wasRate, em.Sub(now, wasAt)));
        var carried = em.Mul(em.Sub(wasSlip, em.Sub(expected, predicted)), memory);

        var restarted = Pulse(em, starts);
        var moved = em.Binary(OpCode.Step, em.Constant(0.5f), em.Unary(OpCode.Abs, carried));
        var snap = em.Binary(OpCode.Max, moved, restarted);
        var settle = em.Binary(OpCode.Min, em.Constant(1f), em.Mul(em.Interval(), 1f / ClockSettle));
        var slip = em.Mul(carried, em.Sub(em.Constant(1f), em.Binary(OpCode.Max, snap, settle)));

        em.ClockWrite(beatCell, beat);
        em.ClockWrite(atCell, at);
        em.ClockWrite(rateCell, rate);
        em.ClockWrite(slipCell, slip);

        var beats = em.Add(expected, slip);

        return [beats, bpm, running, restarted];
    }

    /// <summary>
    /// One voice of a file, read at a position.
    /// </summary>
    /// <remarks>
    /// Four table reads at the same moment, so nothing here counts or remembers: the
    /// gate's dip and the trigger's pulse were written into the tables when the file
    /// was loaded. No file is silence on the key a MIDI In rests on, for the three
    /// reasons <see cref="SourceModules.EmitSample"/> gives.
    /// </remarks>
    private static Slot[] EmitMidiFile(Emitter em, EmitContext node)
    {
        if (node.Midi is not { } line)
            return [em.Constant(60f), em.Constant(0f), em.Constant(0f), em.Constant(0f), em.Constant(0f)];

        var position = node[0];

        return
        [
            em.Table(position, line.Pitch),
            em.Table(position, line.Gate),
            em.Table(position, line.Velocity),
            em.Table(position, line.Trigger),
            em.Constant(line.Seconds),
        ];
    }

    /// <summary>
    /// A count that only goes up, differenced into an edge.
    /// </summary>
    /// <remarks>
    /// Nothing outside a program can hand it a pulse, since whoever fills the
    /// block in knows neither how long an evaluation is nor when one happens —
    /// the ear takes 192,000 a second and the eye sixty, off the same block. So
    /// what arrives is a count, and each path differences it against a cell to
    /// find its own edge at its own rate.
    /// <para>
    /// The count is kept in a clock cell rather than a signal one, which is clamped
    /// to the rails: the sixteenth note of a session would pin a tally, and the
    /// edge would stick high for good. Same reasoning as
    /// <see cref="OpCode.ClockWrite"/>.
    /// </para>
    /// <para>
    /// Multiplied by <see cref="Emitter.HasMemory"/> (ADR-0041), which is
    /// load-bearing: with no memory the cell reads nought at every pixel, so the
    /// count itself would look like a change.
    /// </para>
    /// </remarks>
    private static Slot Pulse(Emitter em, Slot count)
    {
        var cell = em.AllocateUnitSlot();
        var moved = em.Unary(OpCode.Abs, em.Sub(count, em.UnitRead(cell)));

        em.ClockWrite(cell, count);

        // Half a step, because the count moves by whole ones. Anything smaller
        // would be a threshold on a number that has no fractions in it.
        return em.Mul(em.Binary(OpCode.Step, em.Constant(0.5f), moved), em.HasMemory());
    }

    /// <summary>
    /// Four live inputs read straight out, and one of them differenced into an edge.
    /// </summary>
    /// <remarks>
    /// Nearly the whole module is <see cref="Emitter.Live"/>. What is not free is
    /// 'trigger', which is a count of notes struck turned into a pulse by
    /// <see cref="Pulse"/>. The gap it cuts in the gate is nought without a
    /// memory for the same reason the pulse is, or the gate would be held shut
    /// across the whole screen.
    /// </remarks>
    private static Slot[] EmitMidi(Emitter em, EmitContext node)
    {
        var state = node.Extra<ExtraState>(MidiExtra.StateKey);
        var device = state?.Chosen(MidiExtra.DeviceField);
        var index = (int)(state?.Number(MidiExtra.IndexField) ?? 0f);
        var channel = (int)(state?.Number(MidiExtra.ChannelField) ?? 0f);

        // A patch edited by hand is the one way an empty device arrives, and the
        // keyboard is the honest thing to fall back to: it is what a fresh module
        // listens to, and it is always there.
        if (string.IsNullOrWhiteSpace(device)) device = MidiSources.Keyboard;

        // The computer's keys have no channel, so a module asking for one there
        // hears the keys anyway rather than nothing.
        if (device != MidiSources.Keyboard) device = MidiSignal.Channeled(device, channel);

        // A polyphonic one reads a voice per voice of its wire, counting up from
        // its own, and shares none out: the hub hands a note to the first free.
        var voices = (int)(state?.Number(MidiExtra.VoicesField) ?? 1f);

        if (voices > 1) index = Math.Max(1, index) + node.Voice;

        Func<string, string> key = index == 0
            ? (signal => MidiSignal.AutoKey(device, node.Node, signal))
            : (signal => MidiSignal.Key(device, index, signal));
        var pitch = em.Live(key(MidiSignal.Pitch));
        var gate = em.Live(key(MidiSignal.Gate));
        var velocity = em.Live(key(MidiSignal.Velocity));
        var strikes = em.Live(key(MidiSignal.Strikes));

        var struck = Pulse(em, strikes);

        // The gate closed for the evaluation a new note lands on, which is what
        // makes a run of legato notes articulate: an ADSR reads the gap as the key
        // having been let go and taken again, and rises from wherever its level
        // had got to rather than from silence.
        var articulated = em.Mul(gate, em.Sub(em.Constant(1f), struck));

        return [pitch, articulated, velocity, struck];
    }
}

