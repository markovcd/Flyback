using System.Runtime.CompilerServices;
using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Flyback.Engine.Language;

namespace Flyback.Engine.Packs;

/// <summary>
/// A pack's modules as a catalog holds a plugin's: one module each, with its sockets and
/// card, which a patch places like any other and the compiler sees expanded (ADR-0242).
/// </summary>
internal static class PackModules
{
    private static readonly ConditionalWeakTable<NodeDef, PackStencils> Stencils = new();
    private static readonly ConditionalWeakTable<NodeDef, PackSource> Sources = new();

    /// <summary>What the settings an installed pack's module keeps are filed under on each placed instance.</summary>
    public const string SettingsKey = "pack";

    /// <summary>The longest <c>glyph:</c> a card draws, in characters of path data.</summary>
    public const int MostGlyph = 2000;

    /// <summary>The longest pack read, in bytes of UTF-8; a pack is a page or two of text.</summary>
    public const int MostBytes = 1 << 20;

    /// <summary>The most bodies a pack is built into, one for each way each module's choices combine: every start builds them all.</summary>
    public const int MostBuilds = 256;

    /// <summary>The most modules those bodies are made of between them.</summary>
    public const int MostPlaced = 10_000;

    /// <summary>How many times over a range reaches from its low end before a socket sweeps it in decades.</summary>
    private const float Decades = 100f;

    /// <summary>Whether <paramref name="def"/> is a pack's module, placed by copying what its body is made of.</summary>
    public static bool Offers(NodeDef def) => Stencils.TryGetValue(def, out _);

    /// <summary>What placing <paramref name="node"/>, a <paramref name="def"/>, copies at the settings it holds; null for a module no pack offers.</summary>
    public static PackStencil? StencilOf(NodeDef def, NodeInstance node)
    {
        if (!Stencils.TryGetValue(def, out var stencils)) return null;

        var held = def.Extra<SettingsExtra>() is { } settings
            ? new ExtraState(settings.Fields, node.StateOf(settings.Key))
            : null;

        return stencils.At([.. stencils.Choices.Select(choice => held?.Chosen(choice) ?? "")]);
    }

    /// <summary>The pack <paramref name="def"/> came from, or null for a module no pack offers.</summary>
    public static PackSource? SourceOf(NodeDef def) => Sources.TryGetValue(def, out var source) ? source : null;

    /// <summary>
    /// <paramref name="catalog"/> with the modules the pack in <paramref name="source"/> offers,
    /// each built once to check it, from the engine's modules alone. A pack with any mistake in
    /// it adds nothing.
    /// </summary>
    /// <returns>The catalog, and every mistake, on the pack's own lines.</returns>
    public static (ModuleCatalog Catalog, IReadOnlyList<LanguageIssue> Issues) Into(ModuleCatalog catalog, string source)
    {
        if (System.Text.Encoding.UTF8.GetByteCount(source) > MostBytes)
            return (catalog, [new LanguageIssue(1, 1, IssueCode.PackTooLong, $"it is over {MostBytes / 1024} KB, the longest a pack may be.")]);

        var load = PatchLanguage.Build(source, NodeCatalog.BuiltIn);

        if (!load.Ok) return (catalog, [.. load.Issues.Where(issue => issue.IsError)]);

        if (load.Pack is not { } pack)
            return (catalog, [new LanguageIssue(1, 1, IssueCode.ModuleOutsidePack, "this text is not a pack: it opens with 'pack <id> <version>'.")]);

        if (load.Modules.Count == 0)
            return (catalog, [new LanguageIssue(1, 1, IssueCode.PackWithoutModules, "this pack offers no module: write one with 'module name(in = 0) = …'.")]);

        var issues = new List<LanguageIssue>();
        var defs = new List<NodeDef>();
        var builds = 0;
        var placed = 0;

        foreach (var module in load.Modules)
        {
            if (module.Card.Glyph is { Length: > MostGlyph })
            {
                issues.Add(new LanguageIssue(module.Line, 1, IssueCode.ModuleGlyphTooLong,
                    $"'{module.Name}' has a glyph of {module.Card.Glyph.Length} characters, and it is drawn on every frame of the canvas: at most {MostGlyph}."));
                continue;
            }

            if (module.Card.Only is not (null or ModuleCard.Sound or ModuleCard.Picture))
            {
                issues.Add(new LanguageIssue(module.Line, 1, IssueCode.ModuleBadSink,
                    $"'{module.Name}' is only for '{module.Card.Only}'. A module is for both, or its card says 'only: {ModuleCard.Sound}' or 'only: {ModuleCard.Picture}'."));
                continue;
            }

            var ways = Settings(module.Choices).ToList();

            if ((builds += ways.Count) > MostBuilds)
            {
                issues.Add(new LanguageIssue(module.Line, 1, IssueCode.ModuleTooManyChoices,
                    $"with '{module.Name}' this pack's modules can be set {builds} ways, and each is built whenever Flyback starts: at most {MostBuilds} in a pack. Offer fewer choices."));
                break;
            }

            var built = new Dictionary<string, Lazy<PackStencil>>(StringComparer.Ordinal);
            var said = new List<LanguageIssue>();

            foreach (var chosen in ways)
            {
                var (stencil, wrong, made) = PackStencil.Build(load, module, chosen);

                if ((placed += made) > MostPlaced)
                {
                    return (catalog, [new LanguageIssue(module.Line, 1, IssueCode.PackTooLarge,
                        $"with '{module.Name}' this pack's modules are made of more than {MostPlaced} others, counting each way their choices combine, and all are built whenever Flyback starts.")]);
                }

                if (stencil is null) said.AddRange(wrong);
                else built[PackStencils.Key(chosen)] = new Lazy<PackStencil>(stencil);
            }

            if (said.Count > 0) issues.AddRange(said.DistinctBy(issue => (issue.Line, issue.Column, issue.Code)));
            else defs.Add(Placed(module, SettingsKey, new PackStencils([.. module.Choices.Select(c => c.Name)], [.. module.Choices.Select(c => c.Default)], built)));
        }

        if (issues.Count > 0) return (catalog, issues);

        // The version rides in the name a saved patch keeps, so a patch says which one it was made with.
        var added = catalog.With(new ModuleProvider(pack.Id, $"{pack.Id} {pack.Version}"), defs);

        if (added.Rejected.Count > 0)
            return (catalog, [.. added.Rejected.Select(said => new LanguageIssue(1, 1, IssueCode.ModuleOutsidePack, said))]);

        var read = new PackSource(pack.Id, pack.Version, source);

        foreach (var def in defs) Sources.AddOrUpdate(def, read);

        return (added.Catalog, []);
    }

    /// <summary>
    /// The modules the pack in <paramref name="source"/> offers, for a plugin that ships its
    /// modules as text. They are the plugin's: no patch or bundle names a pack for them.
    /// </summary>
    /// <remarks>
    /// Each body is built when a patch first places it, since a start pays for every module of
    /// every plugin. Its settings are filed under the module's own name, as a C# module's are.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The text is not a pack, or a module in it does not build.</exception>
    public static IReadOnlyList<NodeDef> Shipped(string source, string name)
    {
        var load = PatchLanguage.Build(source, NodeCatalog.BuiltIn);

        if (!load.Ok || load.Pack is null || load.Modules.Count == 0)
            throw new InvalidOperationException($"{name} is not a pack of modules that builds:{Environment.NewLine}{load.Report}");

        return [.. load.Modules.Select(module => Placed(module, module.Name, new PackStencils(
            [.. module.Choices.Select(c => c.Name)],
            [.. module.Choices.Select(c => c.Default)],
            Settings(module.Choices).ToDictionary(PackStencils.Key, chosen => new Lazy<PackStencil>(() => Built(load, name, module, chosen))))))];
    }

    private static PackStencil Built(LanguageLoad pack, string name, PackModule module, IReadOnlyList<string> chosen)
    {
        var (stencil, wrong, _) = PackStencil.Build(pack, module, chosen);

        return stencil ?? throw new InvalidOperationException(
            $"'{module.Name}' in {name} does not build: {string.Join("; ", wrong.Select(issue => $"line {issue.Line}: {issue.Message}"))}");
    }

    private static NodeDef Placed(PackModule module, string settings, PackStencils stencils)
    {
        var def = Def(module, settings);
        Stencils.AddOrUpdate(def, stencils);
        return def;
    }

    /// <summary>Every way the choices combine, each one value per choice, in order.</summary>
    private static IEnumerable<IReadOnlyList<string>> Settings(IReadOnlyList<PackChoice> choices) =>
        choices.Aggregate(
            (IEnumerable<IReadOnlyList<string>>)[[]],
            (ways, choice) => ways.SelectMany(way => choice.Options.Select(option => (IReadOnlyList<string>)[.. way, option])));

    private static NodeDef Def(PackModule module, string settings) => new(
        module.TypeId,
        module.Card.Name is { Length: > 0 } name ? name : Title(module.Name),
        module.Card.Category ?? "Packs",
        [.. module.Sockets.Select(Port)],
        [.. module.Outputs.Select(Out)],
        Never,
        module.Card.Help)
    {
        Words = module.Card.Words,
        Sinks = module.Card.Only switch
        {
            ModuleCard.Sound => ModuleSinks.Audio,
            ModuleCard.Picture => ModuleSinks.Video,
            _ => ModuleSinks.Both,
        },
        Skin = module.Card.Glyph is { } glyph
            ? new ModuleSkin.Palette(CategoryAccents.Of(module.Card.Category ?? "")) { Glyph = glyph }
            : null,
        Extras = module.Choices.Count == 0
            ? []
            : [new SettingsExtra(settings, [.. module.Choices.Select(Field)])],
    };

    /// <remarks>
    /// A range says the socket carries one number, and a socket without one takes a color as it comes.
    /// A range from above nought to a hundred times as far, as hertz and seconds have, is swept in decades;
    /// a note and a length of time are held in steps of a pitch and a size already.
    /// </remarks>
    private static PortSpec Port(PackSocket socket) => socket switch
    {
        { Rests: { } source } => Resting(socket, source),
        { Color: true } => Sockets.Col(Spaced(socket.Name)) with { Help = socket.Help },
        { Min: { } min, Max: { } max } => new(Spaced(socket.Name), socket.Any ? PortKind.Any : PortKind.Scalar, socket.Default, min, max, Display: socket.Display)
        {
            Help = socket.Help,
            Lenient = socket.Open,
            Knee = socket.Knee ?? (socket.Display is PortDisplay.Number or PortDisplay.Integer && min > 0f && max / min >= Decades ? min : 0f),
        },
        _ => new(Spaced(socket.Name), PortKind.Any, socket.Default) { Help = socket.Help },
    };

    /// <remarks>An output with a range gives one number, as an input with one takes one.</remarks>
    private static PortSpec Out(PackOutput output) => output is { Min: { } min, Max: { } max }
        ? new(Spaced(output.Name), PortKind.Scalar, 0f, min, max) { Help = output.Help }
        : new(Spaced(output.Name), PortKind.Any) { Help = output.Help };

    /// <summary>A name as a person reads it: the text writes <c>gate_length</c> for the socket 'gate length' of any module.</summary>
    private static string Spaced(string name) => name.Replace('_', ' ');

    /// <summary>A socket that reads the clock or a coordinate until it is wired. The clock is what its module is read across.</summary>
    private static PortSpec Resting(PackSocket socket, PortNormal source)
    {
        if (source == NodeCatalog.Clock) return Sockets.Domain(Spaced(socket.Name), socket.Help);

        var usual = source == NodeCatalog.Across || source == NodeCatalog.Down ? SocketHelp.Inputs["x"] : "";

        return new PortSpec(Spaced(socket.Name), NormalledTo: source) { Help = socket.Help.Length > 0 ? socket.Help : usual };
    }

    private static ExtraField Field(PackChoice choice) =>
        new ExtraField.Choice(choice.Name, Spaced(choice.Name), [.. choice.Options.Select(o => new ChoiceOption(o, Title(o)))], choice.Default) { Help = choice.Help, Fixed = true };

    /// <summary><c>tape_echo</c> as a card says it: "Tape echo".</summary>
    private static string Title(string name) =>
        Spaced(char.ToUpperInvariant(name[0]) + name[1..]);

    private static Slot[] Never(Emitter emitter, EmitContext node) =>
        throw new InvalidOperationException("A pack's module is expanded before the patch is compiled.");
}
