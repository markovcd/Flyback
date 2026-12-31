using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Flyback.Core.Graph.Extras;

namespace Flyback.Core.Graph;

/// <summary>
/// One editable value of a plugin's extra, described rather than drawn.
/// </summary>
/// <remarks>
/// The whole of the declarative route (ADR-0055): a plugin says what it carries
/// and the App draws it, so no plugin ships a control and no plugin binary is
/// pinned to the Avalonia a given build shipped.
/// <para>
/// The vocabulary is deliberately short — every shape here is public API that
/// cannot be taken back — and what it cannot express is a control of its own: a
/// keyboard, a waveform, a list you reorder. The engine's own kinds each needed
/// one, and none of them goes through here.
/// </para>
/// </remarks>
/// <param name="Key">
/// What this value is filed under, inside the object the extra owns. Stable: it
/// is in every saved patch that holds the module.
/// </param>
/// <param name="Label">What the inspector writes beside it.</param>
public abstract record ExtraField(string Key, string Label)
{
    /// <summary>
    /// The stored value held to what this field can mean, and the field's own
    /// default where it means nothing at all.
    /// </summary>
    /// <remarks>
    /// Every read goes through here rather than trusting the file: a patch is text
    /// somebody may have edited. It is also what a fresh instance is seeded with,
    /// since "no value yet" is the same question as "a value that means nothing".
    /// </remarks>
    public abstract JsonNode Sane(JsonNode? stored);

    /// <summary>
    /// What this value is for, in words that stand on their own: the inspector
    /// shows them as the tip on its row, and a lookup reads them after its key.
    /// Every shipped field has it.
    /// </summary>
    public string Help
    {
        get => field ?? string.Empty;
        init;
    }

    /// <summary>
    /// A number, with everything a knob has: a range, a display and whether it
    /// rests between whole numbers.
    /// </summary>
    /// <remarks>
    /// A <see cref="PortSpec"/> rather than a range of its own, so the App draws
    /// it and <see cref="PortDisplay"/> writes 57 as "A3" — a plugin's field reads
    /// the same as a knob two rows above because it is the same code.
    /// </remarks>
    public sealed record Number(string Key, string Label, PortSpec Spec) : ExtraField(Key, Label)
    {
        /// <inheritdoc/>
        public override JsonNode Sane(JsonNode? stored) => JsonValue.Create(Value(stored));

        /// <summary>
        /// The key of the choice naming the instrument this is a MIDI channel of, so
        /// the inspector can list that instrument's tracks instead of numbers.
        /// </summary>
        internal string? ChannelOf { get; init; }

        /// <summary>This field's value as the number it is, always inside the range.</summary>
        internal float Value(JsonNode? stored)
        {
            var value = Stated(stored) ?? Spec.Default;

            return float.IsFinite(value) ? Math.Clamp(value, Spec.Min, Spec.Max) : Spec.Default;
        }

        // A value made in code holds the type it was made with, and TryGetValue
        // takes only that one; a value read from a file takes any.
        private static float? Stated(JsonNode? stored)
        {
            if (stored?.GetValueKind() != JsonValueKind.Number) return null;

            var number = stored.AsValue();

            if (number.TryGetValue<float>(out var single)) return single;
            if (number.TryGetValue<double>(out var wide)) return (float)wide;
            if (number.TryGetValue<int>(out var whole)) return whole;
            if (number.TryGetValue<long>(out var big)) return big;
            if (number.TryGetValue<decimal>(out var exact)) return (float)exact;

            return null;
        }
    }

    /// <summary>
    /// One of a list of named things — an instrument to listen to, a port to open,
    /// a mode to run in.
    /// </summary>
    /// <remarks>
    /// What makes it different from a number or a switch is that the options are
    /// not fixed: a list of instruments is a fact about the room and changes while
    /// the program runs, so <see cref="Options"/> is read each time the panel is
    /// drawn — see <see cref="NodeExtra.Fields"/>, which a kind may compute rather
    /// than hold.
    /// </remarks>
    /// <param name="Options">
    /// What there is to choose from right now. May be empty, which is a real
    /// answer: nothing is plugged in.
    /// </param>
    /// <param name="Fallback">
    /// What a fresh instance carries, and what a stored value that is not a string
    /// falls back to. Not required to be in <see cref="Options"/>.
    /// </param>
    public sealed record Choice(
        string Key,
        string Label,
        IReadOnlyList<ChoiceOption> Options,
        string Fallback = "") : ExtraField(Key, Label)
    {
        /// <inheritdoc/>
        public override JsonNode Sane(JsonNode? stored) => JsonValue.Create(Value(stored));

        /// <summary>Whether the panel's other rows depend on it, so it is redrawn when this changes.</summary>
        internal bool Reshapes { get; init; }

        /// <summary>
        /// Whether <see cref="Options"/> are the module's own and never change, so a value that is
        /// none of them is a mistake rather than a device that is switched off.
        /// </summary>
        internal bool Fixed { get; init; }

        /// <summary>
        /// What is chosen, which is whatever was stored.
        /// </summary>
        /// <remarks>
        /// Where the options are <see cref="Fixed"/>, always one of them: the nearest for a number, and the default for anything else.
        /// A number where the options are numbers is the nearest of them: a patch may have been
        /// saved while this was a <see cref="Number"/>. Otherwise deliberately not held to
        /// <see cref="Options"/>: an id that is not in the list is a device switched off rather than a broken value, and falling
        /// back to the default would quietly rewrite the patch the first time it
        /// was opened on a machine where the thing was unplugged. See
        /// <see cref="SampleExtra"/>, which reports rather than forgets.
        /// </remarks>
        internal string Value(JsonNode? stored) => stored?.GetValueKind() switch
        {
            JsonValueKind.String when stored.AsValue().TryGetValue<string>(out var chosen) && !string.IsNullOrWhiteSpace(chosen) =>
                !Fixed || Options.Any(option => option.Id == chosen) ? chosen : Nearest(chosen) ?? Fallback,
            JsonValueKind.Number => Nearest(stored.ToJsonString()) ?? Fallback,
            _ => Fallback,
        };

        private string? Nearest(string written)
        {
            if (!double.TryParse(written, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) return null;

            return Options
                .Select(option => (option.Id, Is: double.TryParse(option.Id, NumberStyles.Float, CultureInfo.InvariantCulture, out var value), Value: value))
                .Where(option => option.Is)
                .OrderBy(option => Math.Abs(option.Value - number))
                .Select(option => option.Id)
                .FirstOrDefault();
        }

        /// <summary>
        /// What to call <paramref name="id"/>, and the id itself where nothing in
        /// the list answers to it — so a device that has gone reads as its own
        /// name rather than as a blank.
        /// </summary>
        internal string Name(string id)
        {
            foreach (var option in Options)
                if (option.Id == id)
                    return option.Name;

            return string.IsNullOrEmpty(id) ? "nothing" : $"{id} (not here)";
        }
    }

    /// <summary>
    /// Text somebody types — what a module reads rather than a name it picks
    /// from a list: a formula on one line, or a caption's lines on several.
    /// </summary>
    /// <remarks>
    /// Kept as typed: what it means is the module's to say, and a module that
    /// cannot read it says so where it compiles rather than having it corrected
    /// here. Only held to a length, so a file cannot hand the panel a novel. The
    /// one thing changed is how lines break where the field takes several: a
    /// break is one character whoever typed it, so a patch saved on Windows and
    /// one saved anywhere else hold the same text.
    /// </remarks>
    /// <param name="Fallback">What a fresh instance carries, and what anything but a string falls back to.</param>
    /// <param name="Multiline">
    /// Whether a line break is part of the value, which is what the inspector
    /// draws a box of several lines for.
    /// </param>
    public sealed record Text(
        string Key,
        string Label,
        string Fallback = "",
        bool Multiline = false) : ExtraField(Key, Label)
    {
        /// <summary>The most a value may hold, in characters.</summary>
        internal const int Limit = 4096;

        /// <summary>What stops the typed text being read, or null where nothing does, for text that is a language.</summary>
        internal Func<string, string?>? Problem { get; init; }

        /// <summary>Whether the text is a Send's bus, so the Receives on it move with an edit.</summary>
        internal bool LeadsBus { get; init; }

        /// <inheritdoc/>
        public override JsonNode Sane(JsonNode? stored) => JsonValue.Create(Value(stored));

        /// <summary>What was typed, or the fallback where nothing was.</summary>
        internal string Value(JsonNode? stored)
        {
            var typed = stored?.GetValueKind() == JsonValueKind.String
                && stored.AsValue().TryGetValue<string>(out var held)
                    ? held
                    : Fallback;

            if (Multiline) typed = typed.Replace("\r\n", "\n");

            return TextLimit.Clip(typed, Limit);
        }
    }

    /// <summary>Something that is either on or off.</summary>
    /// <param name="On">What a fresh instance carries.</param>
    public sealed record Toggle(string Key, string Label, bool On = false) : ExtraField(Key, Label)
    {
        /// <inheritdoc/>
        public override JsonNode Sane(JsonNode? stored) => JsonValue.Create(Value(stored));

        /// <summary>This field's value as the switch it is.</summary>
        public bool Value(JsonNode? stored) => stored?.GetValueKind() switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => On,
        };
    }
}
