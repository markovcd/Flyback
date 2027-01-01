using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Flyback.Core.Graph;

namespace Flyback.Engine.Graph;

/// <summary>Reads and writes patches as JSON.</summary>
public static class PatchIO
{
    public const string FileExtension = "fbk";

    /// <summary>
    /// The layout this build writes, and the highest it can read.
    /// </summary>
    /// <remarks>
    /// Raised only when the shape of the file changes in a way an older reader
    /// would get wrong: a field renamed, a number counting from somewhere else, a
    /// list meaning something new. Adding a module is not such a change — that is
    /// answered by <see cref="PatchLoad.UnknownModules"/>, and raising the version
    /// for it would refuse whole patches over one block. Every raise owes a step
    /// in <c>Upgrade</c>: a file that was legal once stays legal.
    /// </remarks>
    public const int FormatVersion = 1;

    /// <summary>
    /// What a file with no stamp on it is: every patch written before there was a
    /// stamp to write. Deliberately a named constant rather than a bare 1 —
    /// <see cref="FormatVersion"/> will move and this one never can.
    /// </summary>
    public const int FirstVersion = 1;

    private const char ByteOrderMark = (char)0xFEFF;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Writes the patch, stamping the layout and which plugins it depends on. Both
    /// stamps go on the patch rather than only into the text, so the object and
    /// the file agree about what it is and what it requires.
    /// </summary>
    public static string ToJson(Patch patch, ModuleCatalog? against = null)
    {
        patch.Version = FormatVersion;
        patch.Requires = RequirementsOf(patch, against ?? NodeCatalog.Current);

        return JsonSerializer.Serialize(patch, Options);
    }

    /// <summary>
    /// Reads a patch and checks it against the catalog. Both halves matter: the
    /// stamp names plugins that are missing entirely, and the module ids catch a
    /// file hand-edited or saved before its plugin was renamed.
    /// </summary>
    public static PatchLoad Read(string json, ModuleCatalog? against = null)
    {
        var catalog = against ?? NodeCatalog.Current;
        if (json.StartsWith(ByteOrderMark)) json = json[1..];

        var version = VersionOf(json);

        // Read out of the raw text and answered first, because a layout this build
        // does not know is the one problem that makes the rest of the file
        // unreadable rather than incomplete. Deserialising first would throw where
        // there is a perfectly good sentence to say instead.
        if (version > FormatVersion)
        {
            var empty = new Patch();
            empty.EnsureOutput(catalog);

            return new PatchLoad(empty, [], [], version);
        }

        var patch = Upgrade(
            Whole(JsonSerializer.Deserialize<Patch>(json, Options) ?? new Patch()),
            version);

        Mend(patch, catalog);

        if (Realias(patch)) patch.Requires = RequirementsOf(patch, catalog);

        var missing = (patch.Requires ?? [])
            .Where(r => !catalog.HasProvider(r.Id))
            .ToList();

        var unknown = patch.Nodes
            .Select(n => n.TypeId)
            .Distinct(StringComparer.Ordinal)
            .Where(t => catalog.Get(t) is null)
            .Order(StringComparer.Ordinal)
            .ToList();

        // A file is the one way a patch can arrive without one — hand-edited,
        // or written by a build that had a different idea of the sink. Given
        // back rather than refused: a patch short of its Output is a patch with
        // an Output added, and everything else in the file still means what it
        // said.
        if (unknown.Count == 0) patch.EnsureOutput(catalog);

        return new PatchLoad(patch, missing, unknown, version);
    }

    /// <summary>
    /// The layout a file declares, taken from the raw text rather than from a
    /// deserialised patch — the point being to learn this about files that cannot
    /// be deserialised into one.
    /// </summary>
    /// <remarks>
    /// Anything unreadable as a version is <see cref="FirstVersion"/>. For a file
    /// with no stamp that is the truth; for one whose stamp is nonsense it keeps
    /// this quiet and lets the deserialiser complain in the ordinary way.
    /// </remarks>
    private static int VersionOf(string json)
    {
        using var document = JsonDocument.Parse(json);

        // The kind is checked before the value because TryGetInt32 throws rather
        // than answering false when the element is not a number at all — the one
        // case a stamp somebody typed by hand is most likely to be.
        return document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty(nameof(Patch.Version), out var stamp)
            && stamp.ValueKind == JsonValueKind.Number
            && stamp.TryGetInt32(out var version)
                ? version
                : FirstVersion;
    }

    /// <summary>
    /// Brings a patch read from an older layout up to what this build expects.
    /// </summary>
    /// <remarks>
    /// Empty, because version 1 is the only layout there has ever been. Called
    /// anyway, so the first change to the format has one obvious place to go.
    /// Steps belong here in order and each must stand alone: a file at version 1
    /// opened by a build at version 4 runs 1→2, 2→3 and 3→4 in turn.
    /// </remarks>
    /// <param name="patch"></param>
    /// <param name="from">The layout the file was written in, never above <see cref="FormatVersion"/>.</param>
    private static Patch Upgrade(Patch patch, int from)
    {
        _ = from;
        return patch;
    }

    /// <summary>
    /// A patch with no null where a file said <c>null</c>: a <see cref="JsonException"/> for a
    /// list, an item or a module's type, and no stored knobs for a module's knob values.
    /// </summary>
    private static Patch Whole(Patch patch)
    {
        if (patch.Nodes is null || patch.Connections is null
            || patch.Nodes.Any(n => n?.TypeId is null) || patch.Connections.Contains(null!)
            || patch.Groups?.Any(g => g is null || g.Members is null || g.Exposed is null) == true
            || patch.Controls?.Contains(null!) == true
            || patch.Requires?.Contains(null!) == true)
            throw new JsonException("The file has a null where a module, a wire, a group or a knob belongs.");

        foreach (var node in patch.Nodes) node.InputValues ??= [];

        return patch;
    }

    /// <summary>
    /// Takes out what nothing that reads a patch expects, and what this build never writes: a second
    /// module under one id, a knob past what a float holds, and settings that are not a list of fields.
    /// </summary>
    private static void Mend(Patch patch, ModuleCatalog catalog)
    {
        var ids = new HashSet<Guid>();
        patch.Nodes.RemoveAll(node => !ids.Add(node.Id));

        foreach (var node in patch.Nodes)
        {
            var def = catalog.Get(node.TypeId);

            for (var port = 0; port < node.InputValues.Length; port++)
                if (!float.IsFinite(node.InputValues[port]))
                    node.InputValues[port] = def is not null && port < def.Inputs.Count ? def.Inputs[port].Default : 0f;

            if (node.State is null) continue;

            foreach (var (key, held) in node.State.ToList())
                if (held is null || (held is not JsonObject && Fielded(key)))
                    node.SetState(key, null);

            bool Fielded(string key) =>
                key == ControlMap.StateKey || def?.Extras.Any(extra => extra.Key == key && extra.Fields.Count > 0) == true;
        }
    }

    /// <summary>
    /// Rewrites every node using one of <see cref="LegacyTypeIds.Renamed"/> to
    /// its new id, so a patch saved under the old one is saved under the new one
    /// the next time it is written. Answers whether anything changed, which is what
    /// tells the caller <c>Requires</c> is now stale and has to be worked out again.
    /// </summary>
    private static bool Realias(Patch patch)
    {
        var changed = false;

        for (var i = 0; i < patch.Nodes.Count; i++)
        {
            var node = patch.Nodes[i];

            if (!LegacyTypeIds.Renamed.TryGetValue(node.TypeId, out var renamed)) continue;

            patch.Nodes[i] = new NodeInstance
            {
                Id = node.Id,
                TypeId = renamed,
                X = node.X,
                Y = node.Y,
                Name = node.Name,
                Off = node.Off,
                InputValues = node.InputValues,
                State = node.State,
            };

            changed = true;
        }

        return changed;
    }

    /// <summary>
    /// Every provider the patch's modules come from, except the engine's own —
    /// listing that would be noise on every file ever saved. Null when there is
    /// nothing to say.
    /// </summary>
    internal static List<ModuleProvider>? RequirementsOf(Patch patch, ModuleCatalog catalog)
    {
        var providers = patch.Nodes
            .Select(n => catalog.ProviderOf(n.TypeId))
            .OfType<ModuleProvider>()
            .Where(p => p.Id != NodeCatalog.BuiltInProvider.Id)
            .DistinctBy(p => p.Id)
            .OrderBy(p => p.Id, StringComparer.Ordinal)
            .ToList();

        return providers.Count == 0 ? null : providers;
    }
}
