namespace Flyback.Core.Graph;

/// <summary>
/// The set of modules that exist. Immutable: adding a provider produces a new
/// catalog rather than mutating this one, so what a patch was compiled against
/// cannot change underneath it.
/// </summary>
/// <remarks>
/// A plugin's module type ids must begin with its provider id and a dot, which does
/// three jobs: shadowing a built-in is impossible, collisions between two plugins are
/// impossible, and the provider of a module can be read off a saved file without
/// having the plugin.
/// </remarks>
public sealed class ModuleCatalog
{
    private readonly Dictionary<string, NodeDef> index;
    private readonly Dictionary<string, ModuleProvider> owners;

    private ModuleCatalog(
        IReadOnlyList<NodeDef> all,
        IReadOnlyList<ModuleProvider> providers,
        Dictionary<string, ModuleProvider> owners)
    {
        All = all;
        Providers = providers;
        this.owners = owners;
        index = all.ToDictionary(d => d.TypeId);
    }

    internal static ModuleCatalog Of(ModuleProvider provider, IReadOnlyList<NodeDef> modules) =>
        new(modules, [provider], modules.ToDictionary(m => m.TypeId, _ => provider));

    /// <summary>Every module in the catalog.</summary>
    internal IReadOnlyList<NodeDef> All { get; }

    /// <summary>Who supplied the modules: the engine and each plugin.</summary>
    internal IReadOnlyList<ModuleProvider> Providers { get; }

    /// <summary>
    /// Which sections this catalog has, in the order they should be shown.
    /// </summary>
    /// <remarks>
    /// Ordered here rather than left in registration order, so installing a plugin
    /// cannot move the engine's own sections about — see
    /// <see cref="ModuleCategories.Order"/>. A category the engine does not name sorts
    /// last, with ties broken by the name.
    /// </remarks>
    internal IEnumerable<string> Categories => All
        .Select(d => d.Category)
        .Distinct()
        .OrderBy(ModuleCategories.Order)
        .ThenBy(name => name, StringComparer.Ordinal);

    /// <remarks>
    /// Falls back to <see cref="LegacyTypeIds.Renamed"/> where the exact id is
    /// not one this catalog has, so an id a module answered to before it moved
    /// still resolves — from a file <c>PatchIO</c> has not yet rewritten, from the
    /// text language written out in full, or from an assistant's tool call.
    /// </remarks>
    internal NodeDef? Get(string typeId) =>
        index.GetValueOrDefault(typeId)
        ?? (LegacyTypeIds.Renamed.TryGetValue(typeId, out var renamed) ? index.GetValueOrDefault(renamed) : null);

    /// <summary>
    /// The module with <paramref name="typeId"/>; throws <see cref="KeyNotFoundException"/>
    /// where there is none.
    /// </summary>
    internal NodeDef Require(string typeId) =>
        Get(typeId) ?? throw new KeyNotFoundException($"Unknown node type '{typeId}'.");

    /// <summary>Which provider defines a module, or null if nothing here does.</summary>
    internal ModuleProvider? ProviderOf(string typeId) => owners.GetValueOrDefault(typeId);

    /// <summary>
    /// What is driving a socket nothing is patched into, named as it should be written
    /// out, or null where the socket is on its own knob.
    /// </summary>
    /// <remarks>
    /// One place, because the node on the canvas, the row in the inspector and the
    /// line an assistant reads have to agree. Asked of a catalog rather than the
    /// running one, because a socket normalled to a plugin's module is on its knob
    /// wherever that plugin is not loaded.
    /// </remarks>
    internal string? Normalled(PortSpec spec)
    {
        if (spec.NormalledTo is not { } bus || Get(bus.TypeId) is not { } def) return null;
        if (bus.Port < 0 || bus.Port >= def.Outputs.Count) return null;

        // The module alone where it has one output and there is nothing to pick
        // between, both where it has several: "Time" says all there is to say,
        // and "Coordinates" on its own would not tell x from radius.
        return def.Outputs.Count == 1 ? def.Name : $"{def.Name} {def.Outputs[bus.Port].Name}";
    }

    /// <summary>
    /// What <paramref name="input"/> of <paramref name="def"/> reads with nothing patched into it: an earlier input
    /// or the module it is normalled to, by name. Null where it reads its own number, and only there is that number read.
    /// </summary>
    internal string? Driver(NodeDef def, int input) =>
        def.Carries(input) is >= 0 and var from ? def.Inputs[from].Name : Normalled(def.Inputs[input]);

    /// <summary>
    /// Whether <paramref name="input"/> of <paramref name="def"/> has a knob to turn or to link to the panel: it
    /// reads its own number, and one worth choosing.
    /// </summary>
    internal bool Turns(NodeDef def, int input) => !def.Inputs[input].NeedsAWire && Driver(def, input) is null;

    /// <summary>What <paramref name="input"/> of <paramref name="def"/> sits at unwired, in words.</summary>
    internal string Unwired(NodeDef def, int input) =>
        Driver(def, input) is { } driver ? $"reads {driver}" : def.Inputs[input].Unwired;

    /// <summary>Whether the provider with <paramref name="providerId"/> supplied any of the modules.</summary>
    internal bool HasProvider(string providerId) => Providers.Any(p => p.Id == providerId);

    /// <summary>
    /// Folds a provider's modules in. The provider appears only if at least one
    /// of its modules was accepted, so a patch can never come to require a
    /// plugin that contributed nothing.
    /// </summary>
    internal ModuleAddition With(ModuleProvider provider, IReadOnlyList<NodeDef> modules)
    {
        if (Refuse(provider) is { } refusal) return new ModuleAddition(this, [refusal]);

        var prefix = provider.Id + ".";
        var accepted = new List<NodeDef>();
        var rejected = new List<string>();

        foreach (var module in modules)
        {
            if (!module.TypeId.StartsWith(prefix, StringComparison.Ordinal))
            {
                rejected.Add($"'{module.TypeId}' is not named '{prefix}…' and was ignored.");
                continue;
            }

            if (index.ContainsKey(module.TypeId) || accepted.Any(m => m.TypeId == module.TypeId))
            {
                rejected.Add($"'{module.TypeId}' is defined twice and the later one was ignored.");
                continue;
            }

            if (SocketHelp.Missing(module).ToList() is [_, ..] missing)
            {
                rejected.AddRange(missing.Select(said => $"{said} It was ignored."));
                continue;
            }

            accepted.Add(module);
        }

        if (accepted.Count == 0) return new ModuleAddition(this, rejected);

        var owned = new Dictionary<string, ModuleProvider>(owners);
        foreach (var module in accepted) owned[module.TypeId] = provider;

        return new ModuleAddition(
            new ModuleCatalog([.. All, .. accepted], [.. Providers, provider], owned),
            rejected);
    }

    /// <summary>
    /// Why a provider cannot be added at all, or null if it can. Claiming a
    /// prefix that is already in use is the dangerous one: it would let a plugin
    /// answer for module ids that saved patches already mean something else by.
    /// </summary>
    private string? Refuse(ModuleProvider provider)
    {
        if (string.IsNullOrWhiteSpace(provider.Id))
            return "a provider with no id was ignored.";

        if (provider.Id == NodeCatalog.BuiltInProvider.Id)
            return $"'{provider.Id}' is reserved for the modules that ship with the engine.";

        if (HasProvider(provider.Id))
            return $"'{provider.Id}' is already loaded and the second one was ignored.";

        return All.Any(d => d.TypeId.StartsWith(provider.Id + ".", StringComparison.Ordinal))
            ? $"'{provider.Id}' would claim module ids that already exist."
            : null;
    }
}
