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
    /// <remarks>By what a module is emitted with, which is its own and stays through a <c>with</c>: a plugin dresses its written modules in art.</remarks>
    private static readonly ConditionalWeakTable<EmitFn, PackStencils> Stencils = new();
    private static readonly ConditionalWeakTable<NodeDef, PackSource> Sources = new();

    /// <summary>What the settings an installed pack's module keeps are filed under on each placed instance.</summary>
    public const string SettingsKey = "pack";

    /// <summary>The longest pack read, in bytes of UTF-8; a pack is a page or two of text.</summary>
    public const int MostBytes = 1 << 20;

    /// <summary>The most ways an installed pack's module can be set, since each is built when the pack loads.</summary>
    public const int MostSettings = 64;

    /// <summary>The most bodies a pack is built into, one for each way each module's choices combine: every start builds them all.</summary>
    public const int MostBuilds = 256;

    /// <summary>The most modules those bodies are made of between them.</summary>
    public const int MostPlaced = 10_000;

    /// <summary>Whether <paramref name="def"/> is a pack's module, placed by copying what its body is made of.</summary>
    public static bool Offers(NodeDef def) => Stencils.TryGetValue(def.Emit, out _);

    /// <summary>What placing <paramref name="node"/>, a <paramref name="def"/>, copies at the settings it holds; null for a module no pack offers.</summary>
    public static PackStencil? StencilOf(NodeDef def, NodeInstance node)
    {
        if (!Stencils.TryGetValue(def.Emit, out var stencils)) return null;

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
            if (module.Card.Mistake(module.Name, module.Line) is { } mistake)
            {
                issues.Add(mistake);
                continue;
            }

            // Counted no further than is needed to refuse it: a page of choices combines more ways than a number holds.
            if (module.Choices.Aggregate(1L, (settings, choice) => settings > MostSettings ? settings : settings * choice.Options.Count) > MostSettings)
            {
                issues.Add(new LanguageIssue(module.Line, 1, IssueCode.ModuleTooManyChoices,
                    $"'{module.Name}' can be set more than {MostSettings} ways, and each is built whenever Flyback starts. Offer fewer choices."));
                continue;
            }

            var ways = Settings(module.Choices).ToList();

            if ((builds += ways.Count) > MostBuilds)
            {
                issues.Add(new LanguageIssue(module.Line, 1, IssueCode.ModuleTooManyChoices,
                    $"with '{module.Name}' this pack's modules can be set {builds} ways, and each is built whenever Flyback starts: at most {MostBuilds} in a pack. Offer fewer choices."));
                break;
            }

            var built = new Dictionary<string, PackStencil>(StringComparer.Ordinal);
            var said = new List<LanguageIssue>();

            foreach (var chosen in ways)
            {
                var (stencil, wrong, made) = PackStencil.Build(load, module, chosen);

                if ((placed += made) > MostPlaced)
                {
                    return (catalog, [.. issues, new LanguageIssue(module.Line, 1, IssueCode.PackTooLarge,
                        $"with '{module.Name}' this pack's modules are made of more than {MostPlaced} others, counting each way their choices combine, and all are built whenever Flyback starts.")]);
                }

                if (stencil is null) said.AddRange(wrong);
                else built[PackStencils.Key(chosen)] = stencil;
            }

            if (said.Count > 0) issues.AddRange(said.DistinctBy(issue => (issue.Line, issue.Column, issue.Code)));
            else defs.Add(Placed(module, SettingsKey, new PackStencils([.. module.Choices.Select(c => c.Name)], chosen => built[PackStencils.Key(chosen)])));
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
    /// every plugin, so a module's choices may combine any number of ways. Its settings are
    /// filed under the module's own name, as a C# module's are.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The text is not a pack, or a module in it does not build.</exception>
    public static IReadOnlyList<NodeDef> Shipped(string source, string name)
    {
        var load = PatchLanguage.Build(source, NodeCatalog.BuiltIn);

        if (!load.Ok || load.Pack is null || load.Modules.Count == 0)
            throw new InvalidOperationException($"{name} is not a pack of modules that builds:{Environment.NewLine}{load.Report}");

        if (load.Modules.Select(module => module.Card.Mistake(module.Name, module.Line)).OfType<LanguageIssue>().ToList() is { Count: > 0 } mistakes)
            throw new InvalidOperationException($"{name} does not build: {Said(mistakes)}");

        return [.. load.Modules.Select(module => Placed(module, module.Name, new PackStencils(
            [.. module.Choices.Select(c => c.Name)], chosen => Built(load, name, module, chosen))))];
    }

    private static PackStencil Built(LanguageLoad pack, string name, PackModule module, IReadOnlyList<string> chosen)
    {
        var (stencil, wrong, _) = PackStencil.Build(pack, module, chosen);

        return stencil ?? throw new InvalidOperationException(
            $"'{module.Name}' in {name} does not build: {Said(wrong)}");
    }

    private static string Said(IEnumerable<LanguageIssue> issues) => string.Join("; ", issues.Select(issue => $"line {issue.Line}: {issue.Message}"));

    private static NodeDef Placed(PackModule module, string settings, PackStencils stencils)
    {
        var def = Def(module, settings);
        Stencils.AddOrUpdate(def.Emit, stencils);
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
        (_, _) => throw new InvalidOperationException($"'{module.TypeId}' is expanded before the patch is compiled."),
        module.Card.Help)
    {
        Words = module.Card.Words,
        Sinks = module.Card.Sinks ?? ModuleSinks.Both,
        Skin = module.Card.Glyph is { } glyph
            ? new ModuleSkin.Palette(CategoryAccents.Of(module.Card.Category ?? "")) { Glyph = glyph }
            : null,
        Extras = module.Choices.Count == 0
            ? []
            : [new SettingsExtra(settings, [.. module.Choices.Select(Field)])],
    };

    /// <remarks>A range says the socket carries one number, and a socket without one takes a color as it comes.</remarks>
    private static PortSpec Port(PackSocket socket) => socket switch
    {
        { Rests: { } source } => Resting(socket, source),
        { Color: true } => Sockets.Col(PackSockets.Spaced(socket.Name)) with { Help = socket.Help },
        { Min: { } min, Max: { } max } => new(PackSockets.Spaced(socket.Name), socket.Any ? PortKind.Any : PortKind.Scalar, socket.Default, min, max, Display: socket.Display)
        {
            Help = socket.Help,
            Lenient = socket.Open,
            Knee = socket.Knee,
        },
        _ => new(PackSockets.Spaced(socket.Name), PortKind.Any, socket.Default) { Help = socket.Help },
    };

    /// <remarks>An output with a range gives one number, as an input with one takes one.</remarks>
    private static PortSpec Out(PackOutput output) => output switch
    {
        { Color: true } => new(PackSockets.Spaced(output.Name), PortKind.Color) { Help = output.Help },
        { Min: { } min, Max: { } max } => new(PackSockets.Spaced(output.Name), PortKind.Scalar, 0f, min, max) { Help = output.Help },
        _ => new(PackSockets.Spaced(output.Name), PortKind.Any) { Help = output.Help },
    };

    /// <summary>A socket that reads the clock or a coordinate until it is wired. The clock is what its module is read across.</summary>
    private static PortSpec Resting(PackSocket socket, PortNormal source)
    {
        if (source == NodeCatalog.Clock) return Sockets.Domain(PackSockets.Spaced(socket.Name), socket.Help);

        var usual = source == NodeCatalog.Across || source == NodeCatalog.Down ? SocketHelp.Inputs["x"] : "";

        return new PortSpec(PackSockets.Spaced(socket.Name), NormalledTo: source) { Help = socket.Help.Length > 0 ? socket.Help : usual };
    }

    private static ExtraField Field(PackChoice choice)
    {
        var titles = choice.Options.Select(Title).ToList();

        // Two that would read the same keep the spelling that tells them apart.
        var labels = titles.Distinct(StringComparer.Ordinal).Count() == titles.Count ? titles : choice.Options;

        return new ExtraField.Choice(choice.Name, PackSockets.Spaced(choice.Name), [.. choice.Options.Zip(labels, (option, label) => new ChoiceOption(option, label))], choice.Default) { Help = choice.Help, Fixed = true };
    }

    /// <summary><c>tape_echo</c> as a card says it: "Tape echo".</summary>
    private static string Title(string name) => name.Length == 0 ? "" : PackSockets.Spaced(char.ToUpperInvariant(name[0]) + name[1..]);
}
