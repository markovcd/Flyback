using System.IO.Compression;
using Flyback.Core.Graph;
using Flyback.Engine.Packs;

namespace Flyback.Engine.Graph;

/// <summary>
/// A patch and everything it names, in one file.
/// </summary>
/// <remarks>
/// A patch names its sounds and pictures rather than carrying them (ADR-0052,
/// ADR-0059), which leaves a <c>.fbk</c> full of paths that mean nothing on
/// somebody else's machine. A bundle is the other file: the document as it always
/// was, with the things it points at traveling beside it.
/// <para>
/// A zip, and deliberately nothing cleverer: the format is in the framework
/// (ADR-0019), every operating system opens one, and the zip's own directory is
/// the manifest. Inside is <c>patch.fbk</c> at the root and the files under
/// <c>files/</c>, with every path in the patch rewritten to name the copy in the
/// archive — which works because a relative path is measured from wherever the
/// patch is.
/// </para>
/// <para>
/// Nothing here opens a file: what to pack is asked for by path and answered by
/// the caller. What is carried is asked of the modules through
/// <see cref="NodeExtra.Files"/>, so this mentions neither WAV nor PNG.
/// </para>
/// </remarks>
public static class PatchBundle
{
    /// <summary>What a bundle is called. A patch is <c>.fbk</c>; this is that, packed.</summary>
    public const string Extension = ".fbkb";

    /// <summary>The patch, at the root of the archive.</summary>
    public const string PatchEntry = "patch.fbk";

    /// <summary>
    /// Where everything else goes. A folder rather than the root so that a file
    /// called <c>patch.fbk</c> cannot be mistaken for the patch, and so that an
    /// unpacked bundle reads as a document with its things beside it.
    /// </summary>
    public const string FilesFolder = "files/";

    /// <summary>
    /// The conversation an assistant had about this patch, at the root beside it,
    /// where one was saved with it (ADR-0072). Carried as text and never read
    /// here: what is in it is the shell's.
    /// </summary>
    public const string ConversationEntry = "conversation.json";

    /// <summary>Where the packs the patch's modules come from go, each as <c>&lt;id&gt;.fbks</c> (ADR-0241).</summary>
    public const string PacksFolder = "packs/";

    /// <summary>The most a bundle may unpack to, counted as it inflates, so a zip bomb is refused before it fills memory.</summary>
    public const long UnpackedLimit = 1L << 30;

    /// <summary>
    /// Writes <paramref name="patch"/> and everything it names into
    /// <paramref name="archive"/>.
    /// </summary>
    /// <param name="patch"></param>
    /// <param name="conversation">
    /// What goes in as <see cref="ConversationEntry"/>, or null to write none.
    /// </param>
    /// <param name="open">
    /// Hands back the bytes of a file the patch names, or null where there are
    /// none to be had. Called once per distinct path, so a patch showing one
    /// picture four times reads it once and carries it once.
    /// </param>
    /// <param name="against">
    /// Which catalog the type ids mean, for the copy this makes of the patch —
    /// it is written and read back through <see cref="PatchIO"/>, so a module
    /// from a plugin has to be nameable.
    /// </param>
    /// <param name="archive"></param>
    public static BundleReport Write(
        Stream archive,
        Patch patch,
        Func<string, byte[]?> open,
        ModuleCatalog? against = null,
        string? conversation = null)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(patch);
        ArgumentNullException.ThrowIfNull(open);

        var catalog = against ?? NodeCatalog.Current;

        // A copy, because packing rewrites every path and the document on screen
        // must not change under somebody who only asked to save a copy of it.
        // Through the file format rather than by hand, which is what already
        // guarantees a deep copy of everything a node carries.
        var packed = PatchIO.Read(PatchIO.ToJson(patch, catalog), catalog).Patch;

        var carried = new List<string>();
        var missing = new List<string>();
        var renamed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        using var zip = new ZipArchive(archive, ZipArchiveMode.Create, leaveOpen: true);

        foreach (var (node, extra) in Carriers(packed, catalog))
            foreach (var path in extra.Files(node))
            {
                if (string.IsNullOrWhiteSpace(path) || renamed.ContainsKey(path)) continue;

                if (open(path) is not { } bytes)
                {
                    missing.Add(path);
                    continue;
                }

                var entry = FilesFolder + Unique(path, taken);

                using (var writing = zip.CreateEntry(entry).Open()) writing.Write(bytes);

                renamed[path] = entry;
                carried.Add(path);
            }

        // Told after every name has been decided, so that two nodes naming one
        // file are pointed at one copy of it.
        foreach (var (node, extra) in Carriers(packed, catalog))
            extra.Rebase(node, path => renamed.GetValueOrDefault(path, path));

        using (var writing = new StreamWriter(zip.CreateEntry(PatchEntry).Open()))
            writing.Write(PatchIO.ToJson(packed, catalog));

        var packs = Packs(packed, catalog);

        foreach (var pack in packs)
        {
            using var writing = new StreamWriter(zip.CreateEntry(PathOf(pack)).Open());

            writing.Write(pack.Text);
        }

        if (conversation is not null)
        {
            using var writing = new StreamWriter(zip.CreateEntry(ConversationEntry).Open());

            writing.Write(conversation);
        }

        return new BundleReport(carried, missing, [.. packs.Select(pack => pack.Id)]);
    }

    /// <summary>
    /// Reads a bundle: the patch as it was packed, and the files it names, keyed
    /// by the names it names them.
    /// </summary>
    /// <remarks>
    /// Nothing is written anywhere. A caller that only wants to draw the patch
    /// serves the files from memory and never touches the disk.
    /// </remarks>
    /// <exception cref="InvalidDataException">
    /// The archive is not one, holds no patch, or unpacks to more than
    /// <paramref name="limit"/> bytes. Thrown rather than answered, because unlike
    /// a missing sound file there is nothing to go on with.
    /// </exception>
    public static LoadedBundle Read(Stream archive, ModuleCatalog? against = null, long limit = UnpackedLimit)
    {
        ArgumentNullException.ThrowIfNull(archive);

        using var zip = new ZipArchive(archive, ZipArchiveMode.Read, leaveOpen: true);

        var patch = zip.GetEntry(PatchEntry)
            ?? throw new InvalidDataException($"There is no {PatchEntry} in this bundle.");

        var left = limit;

        var json = Text(patch, ref left);

        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in zip.Entries)
        {
            if (!entry.FullName.StartsWith(FilesFolder, StringComparison.OrdinalIgnoreCase)) continue;
            if (entry.FullName.EndsWith('/')) continue;
            if (!Flat(entry.FullName[FilesFolder.Length..])) continue;

            files[entry.FullName] = Unpacked(entry, ref left);
        }

        var conversation = zip.GetEntry(ConversationEntry) is { } kept ? Text(kept, ref left) : null;

        var carried = new List<(string Path, string Text)>();

        foreach (var entry in zip.Entries)
        {
            if (entry.FullName.StartsWith(PacksFolder, StringComparison.Ordinal) && Flat(entry.FullName[PacksFolder.Length..]))
                carried.Add((entry.FullName, Text(entry, ref left)));
        }

        var (modules, packs) = WithCarriedPacks(against ?? NodeCatalog.Current, carried);

        var load = PatchIO.Read(json, modules);

        return new LoadedBundle(load.Patch, files, conversation, load, packs, packs.Count > 0 ? modules : null);
    }

    /// <summary>
    /// <paramref name="modules"/> with each pack in <paramref name="files"/> that sits flat under
    /// <see cref="PacksFolder"/>, in path order, and which packs those were.
    /// </summary>
    public static (ModuleCatalog Modules, IReadOnlyList<PackSource> Packs) WithCarriedPacks(
        ModuleCatalog modules, IEnumerable<(string Path, string Text)> files)
    {
        var packs = new List<PackSource>();

        foreach (var (path, text) in files.OrderBy(file => file.Path, StringComparer.Ordinal))
        {
            if (!path.StartsWith(PacksFolder, StringComparison.Ordinal) || !Flat(path[PacksFolder.Length..])) continue;

            var (added, issues) = PackModules.Into(modules, text);

            // Where the pack is installed already, the installed one stands and this adds nothing.
            if (issues.Count > 0) continue;

            if (PackModules.SourceOf(added.All[^1]) is { } source) packs.Add(source);

            modules = added;
        }

        return (modules, packs);
    }

    /// <summary>
    /// The packs <paramref name="patch"/> uses, each at the path a bundle carries it under:
    /// whatever reads the patch elsewhere is handed these, and reads them with <see cref="WithCarriedPacks"/>.
    /// </summary>
    public static IReadOnlyList<(string Path, string Text)> PackFiles(Patch patch, ModuleCatalog? against = null) =>
        [.. Packs(patch, against).Select(pack => (PathOf(pack), pack.Text))];

    private static string PathOf(PackSource pack) => PacksFolder + pack.Id + ".fbks";

    /// <summary>The packs the modules in <paramref name="patch"/> come from, once each, by id.</summary>
    public static IReadOnlyList<PackSource> Packs(Patch patch, ModuleCatalog? against = null)
    {
        ArgumentNullException.ThrowIfNull(patch);

        var catalog = against ?? NodeCatalog.Current;

        return [.. patch.Nodes
            .Select(node => catalog.Get(node.TypeId) is { } def ? PackModules.SourceOf(def) : null)
            .OfType<PackSource>()
            .DistinctBy(pack => pack.Id)
            .OrderBy(pack => pack.Id, StringComparer.Ordinal)];
    }

    private static string Text(ZipArchiveEntry entry, ref long left)
    {
        using var reading = new StreamReader(new MemoryStream(Unpacked(entry, ref left), writable: false));

        return reading.ReadToEnd();
    }

    /// <summary>An entry's bytes, taken from <paramref name="left"/> as they inflate rather than as the entry claims.</summary>
    private static byte[] Unpacked(ZipArchiveEntry entry, ref long left)
    {
        if (entry.Length > left) throw TooLarge();

        using var reading = entry.Open();
        using var bytes = new MemoryStream();

        var buffer = new byte[81920];

        for (int read; (read = reading.Read(buffer)) > 0;)
        {
            left -= read;

            if (left < 0) throw TooLarge();

            bytes.Write(buffer, 0, read);
        }

        return bytes.ToArray();
    }

    private static InvalidDataException TooLarge() => new("This bundle unpacks to more than a bundle may hold.");

    /// <summary>
    /// Every file a patch names, once each and in the order it names them. What
    /// <see cref="Write"/> is about to ask for, offered on its own because a patch
    /// backed by a bundle and saved loose has to put exactly these on the disk.
    /// </summary>
    public static IReadOnlyList<string> Files(Patch patch, ModuleCatalog? against = null)
    {
        ArgumentNullException.ThrowIfNull(patch);

        var named = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (node, extra) in Carriers(patch, against ?? NodeCatalog.Current))
            foreach (var path in extra.Files(node))
                if (!string.IsNullOrWhiteSpace(path) && seen.Add(path))
                    named.Add(path);

        return named;
    }

    /// <summary>
    /// Every extra of every node that might name a file, paired with the node it
    /// belongs to.
    /// </summary>
    /// <remarks>
    /// A module this build does not have is passed over rather than complained
    /// about: its paths are still written back out unchanged, so a bundle made
    /// without a plugin carries everything but that plugin's files.
    /// </remarks>
    private static IEnumerable<(NodeInstance Node, NodeExtra Extra)> Carriers(
        Patch patch, ModuleCatalog catalog)
    {
        foreach (var node in patch.Nodes)
        {
            if (catalog.Get(node.TypeId) is not { } def) continue;

            foreach (var extra in def.Extras) yield return (node, extra);
        }
    }

    /// <summary>The path a file called <paramref name="name"/> has inside a bundle, as a patch names it.</summary>
    public static string Entry(string name) => FilesFolder + Safe(name);

    /// <summary>
    /// What to call a file inside the archive: its own name, and its own name with
    /// a number after it where that is taken already.
    /// </summary>
    /// <remarks>
    /// Numbered rather than hashed, because a bundle is a zip somebody may open in
    /// anything and <c>drums (2).wav</c> is a name they still recognise. Anything
    /// a zip entry may not hold is then dropped, so a path from another operating
    /// system still lands somewhere sensible instead of escaping the folder.
    /// </remarks>
    private static string Unique(string path, HashSet<string> taken)
    {
        var name = Safe(path);

        var stem = Path.GetFileNameWithoutExtension(name);
        var suffix = Path.GetExtension(name);

        var tried = name;

        for (var n = 2; !taken.Add(tried); n++) tried = $"{stem} ({n}){suffix}";

        return tried;
    }

    /// <summary>
    /// Whether a name under <see cref="FilesFolder"/> is one <see cref="Write"/>
    /// could have made: a plain file name, with no folder to climb out through.
    /// </summary>
    private static bool Flat(string name) =>
        name.Length > 0
        && name.IndexOfAny(['/', '\\', ':']) < 0
        && name != "." && name != ".."
        && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    /// <summary>The last part of a path, whichever kind of separator it used, and never empty.</summary>
    private static string Safe(string path)
    {
        var cut = path.Trim().LastIndexOfAny(['/', '\\', ':']);
        var name = cut >= 0 ? path.Trim()[(cut + 1)..] : path.Trim();

        foreach (var bad in Path.GetInvalidFileNameChars()) name = name.Replace(bad, '_');

        return string.IsNullOrWhiteSpace(name) ? "file" : name;
    }
}
