using System.Text;
using Avalonia.Platform.Storage;
using Flyback.Assist;
using Flyback.Core;
using Flyback.Core.Compile;
using Flyback.Editor.Canvas;
using Flyback.Editor.Notices;
using Flyback.Editor.Shell;
using Flyback.Editor.Statistics;
using Flyback.Engine.Graph;
using Flyback.Engine.Language;
using Flyback.Engine.Render;
using Flyback.Plugins.Hosting;
using Flyback.Ui;

namespace Flyback.Editor.Hubs;

/// <summary>
/// Which file the patch is: what it is called, whether it is a bundle, what it
/// carries and where the files it names are looked for — and opening and saving
/// patches, bundles and text (ADR-0148).
/// </summary>
/// <remarks>
/// The engine does the work in every case; these are the file pickers around it.
/// Whether what is open may be replaced is the window's question, asked before
/// anything here is called. A deterministic render of a frozen patch is
/// <c>flyback-cli render</c>'s job — ADR-0078.
/// </remarks>
internal sealed class PatchFiles
{
    private readonly IFilePickers pickers;
    private readonly NodeEditor editor;
    private readonly Document document;
    private readonly PluginCatalog plugins;
    private readonly Packs.PackShelf packs;
    private readonly ReportLine report;
    private readonly Usage usage;
    private readonly IPatchConversation conversation;
    private readonly Playback playback;

    /// <summary>
    /// Whether this document is a bundle. What it decides is small and worth
    /// having: which kind the save dialog offers first, so that a bundle saved
    /// again stays one without anybody typing an extension.
    /// </summary>
    private bool bundled;

    /// <summary>The conversations kept for patch files — a bundle keeps its own inside it (ADR-0072).</summary>
    private readonly ConversationStore conversations = new();

    private readonly Reactions reactions;

    /// <param name="playback">Puts a patch that has just been read on the canvas, from its beginning.</param>
    public PatchFiles(
        NodeEditor editor,
        Document document,
        PluginCatalog plugins,
        ReportLine report,
        Usage usage,
        IPatchConversation conversation,
        Playback playback,
        IFilePickers pickers,
        Reactions reactions,
        Packs.PackShelf packs)
    {
        this.packs = packs;
        this.pickers = pickers;
        this.reactions = reactions;
        this.editor = editor;
        this.document = document;
        this.plugins = plugins;
        this.report = report;
        this.usage = usage;
        this.conversation = conversation;
        this.playback = playback;
    }

    /// <summary>
    /// What the document is called: the file it was opened from or last written
    /// to, or the preset it was built from.
    /// </summary>
    /// <remarks>
    /// Kept rather than worked out, because after a Save As there is no other record
    /// of which file on the disk is the one on screen. Without the extension,
    /// because a preset has none — and a picker adds one itself.
    /// </remarks>
    public string? Name { get; private set; }

    /// <summary>
    /// The sound files the patch names, read once each and kept, measured from
    /// where the patch was opened.
    /// </summary>
    public SampleLibrary SoundFolder { get; } = new();

    /// <summary>The pictures a patch shows, cached the way its sounds are.</summary>
    public ImageLibrary PictureFolder { get; } = new();

    /// <summary>
    /// The files a bundle carries, while one is open, and null while the document
    /// is a loose patch backed by a folder.
    /// </summary>
    /// <remarks>
    /// Held rather than unpacked, which is what makes a bundle a document here
    /// rather than an archive to spill onto a disk first: nothing is written
    /// anywhere until they save. It costs one copy of the compressed bytes and
    /// costs the undo history nothing — the history is snapshots of the patch, and
    /// the patch is paths (ADR-0052).
    /// </remarks>
    public BundleFiles? Carried { get; private set; }

    /// <summary>
    /// Where a sound is looked for: the bundle first while one is open, and the
    /// folder behind it — because a module pointed at a file on this machine
    /// while a bundle is open means the file on this machine.
    /// </summary>
    public ISampleLibrary Sounds => Carried ?? (ISampleLibrary)SoundFolder;

    /// <inheritdoc cref="Sounds"/>
    public IImageLibrary Pictures => Carried ?? (IImageLibrary)PictureFolder;

    /// <summary>
    /// A different document from here on: what it is called, where the files it
    /// names are measured from, and the bundle it arrived in if it arrived in one.
    /// </summary>
    /// <remarks>
    /// Five routes reach a new patch and every one has to say all of this rather
    /// than the part it cares about: what a patch names is looked up in
    /// <see cref="Carried"/> first, so a preset picked while a bundle was open went
    /// on reading that bundle's sounds. Call it before handing the patch to the
    /// canvas, since setting the patch is what redraws the title.
    /// </remarks>
    /// <param name="name">What the title bar says, and null for a document with no name.</param>
    /// <param name="beside">
    /// The folder a relative sample or picture path is measured from. Null where
    /// there is none, which is what a preset has.
    /// </param>
    /// <param name="files">What a bundle brought with it, and null for everything else.</param>
    /// <param name="reopen">What a restart opens to bring this document back, and null where nothing names it.</param>
    public void Became(string? name, string? beside, BundleFiles? files = null, Reopen? reopen = null)
    {
        Name = name;
        Reopen = reopen;

        Carried = files;
        bundled = files is not null;

        SoundFolder.Beside = beside;
        PictureFolder.Beside = beside;

        reactions.Raise(new DocumentArrived(Sounds, Pictures));
    }

    /// <summary>What a restart opens to bring back <paramref name="file"/>, or null where it is not on this machine's disk.</summary>
    private static Reopen? Opened(IStorageFile file) => file.TryGetLocalPath() is { } path ? new Reopen(Path: path) : null;

    /// <summary>Looks in <paramref name="library"/> for what is not beside the patch, and reads the patch's files again.</summary>
    /// <param name="reread">False before any patch has arrived, when there is nothing to read again.</param>
    public void UseLibrary(string? library, bool reread = true)
    {
        library = string.IsNullOrWhiteSpace(library) ? null : library;

        if (string.Equals(SoundFolder.Library, library, StringComparison.OrdinalIgnoreCase)) return;

        SoundFolder.Library = library;
        PictureFolder.Library = library;

        if (reread) reactions.Raise(new FilesMoved(Sounds, Pictures));
    }

    /// <summary>What a restart opens to bring the document back, or null where nothing names it: a file on disk or a preset the site shared.</summary>
    public Reopen? Reopen { get; private set; }

    /// <summary>Whether the document is a bundle, which is what the next save offers first; tests read it back.</summary>
    public bool IsBundle => bundled;

    /// <summary>
    /// What was open has just been written, and the file it was written to is the
    /// document now.
    /// </summary>
    /// <remarks>
    /// Deliberately smaller than <see cref="Became(string?, string?, BundleFiles?, Reopen?)"/>: a save changes what the
    /// patch is called and which kind of file it is and nothing else — what it
    /// carries is still the only copy of those files.
    /// </remarks>
    /// <param name="asBundle">Which kind of file it went to, which is what the next save offers.</param>
    private void SavedAs(IStorageFile file, bool asBundle)
    {
        Name = Path.GetFileNameWithoutExtension(file.Name);
        Reopen = Opened(file);
        bundled = asBundle;

        // Whatever preset the list still showed, the patch just took on a file
        // of its own — the preset is where it started, not what it is now.
        reactions.Raise(new DocumentSaved());

        editor.History.MarkSaved();

        usage.Count(Used.Saved);
    }

    /// <summary>
    /// The conversation kept for a patch file that has just been read as
    /// <paramref name="text"/>, or null — including for a file with no path on this
    /// machine, which has nothing to be found by.
    /// </summary>
    private string? ConversationFor(string? path, string text) =>
        path is null ? null : conversations.Find(path, text);

    /// <summary>
    /// Puts the conversation about this patch beside the file it has just been
    /// written to as <paramref name="written"/>, or forgets whatever was kept for
    /// that file before.
    /// </summary>
    /// <remarks>
    /// The conversation counts as saved whatever happens here. The patch is on disk,
    /// and saving it again would meet the same refusal — so what is said instead is
    /// that the conversation did not go with it.
    /// </remarks>
    private void KeepConversation(IStorageFile file, string written)
    {
        var savedConversation = conversation.ConversationToSave();
        var path = file.TryGetLocalPath();

        var kept = path is null ? savedConversation is null : conversations.Keep(path, written, savedConversation);

        conversation.ConversationSaved();

        if (!kept) report.Say($"Saved {file.Name}, but the conversation about it could not be kept with it.");
    }

    /// <summary>Asks for a patch to open, or null where the picker was canceled.</summary>
    public async Task<IStorageFile?> PickOpenAsync()
    {
        var all = new FilePickerFileType(GlobalConstants.ApplicationName)
        {
            Patterns = [.. PatchFileKinds.OpenKinds().SelectMany(o => o.Patterns ?? [])]
        };

        var files = await pickers.Open(new FilePickerOpenOptions
        {
            Title = "Open patch",
            AllowMultiple = false,
            FileTypeFilter = [all, .. PatchFileKinds.OpenKinds()],
        });

        return files.Count == 0 ? null : files[0];
    }

    /// <summary>
    /// Opens a patch, a bundle or text, by the extension, however the file arrived.
    /// A plugin package is the window's to install before this is asked.
    /// </summary>
    public async Task OpenFileAsync(IStorageFile file)
    {
        if (PatchFileKinds.Sourced(file.Name))
        {
            await OpenSourceAsync(file);
            return;
        }

        var bundle = PatchFileKinds.Bundled(file.Name);

        try
        {
            using var bytes = new MemoryStream();

            await using (var stream = await file.OpenReadAsync()) await stream.CopyToAsync(bytes);

            var opened = await OpenAsync(new PatchBytes(
                Path.GetFileNameWithoutExtension(file.Name),
                file.Name,
                bytes.ToArray(),
                file.TryGetLocalPath(),
                Opened(file)));

            if (bundle && opened is { } held) report.Say(Carrying(file.Name, held));
        }
        catch (Exception ex)
        {
            report.Say($"Could not open {(bundle ? "bundle" : "patch")}: {ex.Message}");
        }
    }

    /// <summary>What opening the bundle <paramref name="file"/> says it brought.</summary>
    private static string Carrying(string file, LoadedBundle bundle)
    {
        var packs = bundle.Packs is [_, ..] carried
            ? $" Using {string.Join(", ", carried.Select(p => $"{p.Id} {p.Version}"))} from the bundle, not installed here."
            : "";

        return (bundle.Files.Count == 0
            ? $"Opened {file}."
            : $"Opened {file}, carrying {bundle.Files.Count} file(s).") + packs;
    }

    /// <summary>
    /// Opens a patch or a bundle already read, whichever its file name says, as the
    /// document: a file from this machine and one the preset site shared alike.
    /// </summary>
    /// <remarks>
    /// Refused whole where it is short of a module, before anything says this is the
    /// document: opened with holes in it, the next save would write those over the real
    /// one. What is missing is said, and offered. Throws where the bytes do not read,
    /// since what to call the file is the caller's to word.
    /// <para>
    /// A bundle's files are held as they came and written nowhere until a save, see
    /// <see cref="Carried"/>.
    /// </para>
    /// </remarks>
    /// <param name="intoText">Whether a patch opened from the text view is read into text there, as <see cref="Arrive"/> says.</param>
    /// <returns>What was opened, or null where it was refused.</returns>
    public async Task<LoadedBundle?> OpenAsync(PatchBytes file, bool intoText = false)
    {
        // A pack added since the module list was built is one the file may use.
        packs.Refresh();

        var bundled = PatchFileKinds.Bundled(file.FileName);
        var text = bundled ? null : file.Text();
        LoadedBundle read;

        if (text is null)
        {
            read = PatchBundle.Read(new MemoryStream(file.Bytes, writable: false), plugins.Modules);
        }
        else
        {
            var load = PatchIO.Read(text, plugins.Modules);
            read = new LoadedBundle(load.Patch, new Dictionary<string, byte[]>(), Load: load);
        }

        if (read.Load is { IsComplete: false } lacking)
        {
            report.Say($"Not opened. {lacking.Summary}", lacking.Detail);
            await reactions.RaiseAsync(new PluginsMissing(lacking, file.Reopen ?? new Reopen()));
            return null;
        }

        // Packs the bundle carries that are not installed join the module list for this run.
        if (read.Modules is { } carried) plugins.Take(carried);

        usage.Count(Used.Opened);

        Arrive(
            new ArrivingPatch(
                read.Patch,
                file.Name,
                Path.GetDirectoryName(file.Path),
                bundled ? read.Files : null,
                file.Reopen,
                // A bundle carries its conversation inside it; a patch file's was kept
                // beside it, if the file is still what it was saved as (ADR-0072).
                text is null ? read.Conversation : ConversationFor(file.Path, text)),
            intoText);

        return read;
    }

    /// <summary>
    /// Puts a patch that has just been read or built on the canvas from its beginning, as
    /// the document: its name and files, then the patch, then what was said about it.
    /// </summary>
    /// <remarks>It arrives as a graph and no text describes it, so the canvas owns it (ADR-0068).</remarks>
    /// <param name="intoText">
    /// Whether it is read into text there and then where the text view is showing: which view a
    /// preset is picked from says which of the two somebody means to work in.
    /// </param>
    public void Arrive(ArrivingPatch arriving, bool intoText = false)
    {
        Became(arriving);
        playback.Show(arriving.Patch);
        document.DropSource();
        conversation.Open(arriving.Conversation);

        if (intoText && document.ShowingCode) document.ReadIntoText();
    }

    /// <summary>
    /// The document is <paramref name="arriving"/> from here on, for whoever puts its patch on
    /// the canvas themselves. A bundle answers for its own files first and falls through to the
    /// folder it was opened from.
    /// </summary>
    public void Became(ArrivingPatch arriving) => Became(
        arriving.Name,
        arriving.Beside,
        arriving.Files is { } files ? new BundleFiles(files, SoundFolder, PictureFolder) : null,
        arriving.Reopen);

    /// <summary>
    /// Writes the patch and everything it names into one file, which is a save like
    /// any other.
    /// </summary>
    /// <remarks>
    /// A bundle is a document rather than a copy of one: it marks the patch saved
    /// and takes the name in the title bar. A bundle already open is written out of
    /// what it is carrying rather than off the disk, so a photograph is not
    /// re-encoded on its way through.
    /// </remarks>
    private async Task<bool> SaveBundleAsync(IStorageFile file)
    {
        try
        {
            BundleReport packing;

            // Into memory first: a zip is written by seeking back over its own
            // directory, and what a picker hands back cannot always be seeked.
            using var packed = new MemoryStream();

            // The conversation goes inside, since a bundle is the whole of the
            // document wherever it is taken — ADR-0072.
            var pack = Packing();

            packing = await Task.Run(() =>
            {
                using (StallTrace.Step("Bundle save")) return pack(packed);
            });

            await PickedFile.WriteAsync(file, packed.ToArray());

            SavedAs(file, asBundle: true);
            conversation.ConversationSaved();

            // Saved as a bundle, so a bundle is the document now and the graph
            // owns it — ADR-0068.
            document.DropSource();

            report.Say(packing.Whole
                ? $"Saved {file.Name}, carrying {packing.Carried.Count + packing.Packs.Count} file(s)."
                : $"Saved {file.Name}, without {packing.Missing.Count} file(s) that could not be read.",
                packing.Whole ? null : string.Join(Environment.NewLine, packing.Missing));

            return true;
        }
        catch (Exception ex)
        {
            report.Say($"Could not write bundle: {ex.Message}");
            return false;
        }
    }

    /// <summary>Writes the patch as it stands, with everything it names, into <paramref name="archive"/> as a bundle.</summary>
    public BundleReport Pack(Stream archive) => Packing()(archive);

    /// <summary><see cref="Pack"/> with the patch and its conversation taken now, to write on a worker.</summary>
    private Func<Stream, BundleReport> Packing()
    {
        var (patch, bytes, modules, kept) = (editor.History.Patch, Bytes(), plugins.Modules, this.conversation.ConversationToSave());

        return archive => PatchBundle.Write(archive, patch, bytes, modules, kept);
    }

    /// <summary>
    /// Writes what an open bundle is carrying into <paramref name="folder"/>, under
    /// the names the patch already calls them by, and stops being a bundle.
    /// </summary>
    /// <remarks>
    /// The exact inverse of packing: the paths in the patch are the archive's own
    /// names and are relative, so writing them beside the patch is all it takes.
    /// Only what the patch still names, since spilling a deleted module's picture
    /// onto somebody's disk is litter. Nothing is overwritten — a file already
    /// there is one somebody put there.
    /// </remarks>
    /// <returns>How many files were written.</returns>
    private int Scatter(string folder)
    {
        if (Carried is not { } held) return 0;

        var written = 0;

        foreach (var path in PatchBundle.Files(editor.History.Patch, plugins.Modules))
        {
            if (!held.Bytes.TryGetValue(path, out var bytes)) continue;
            if (PatchPaths.Inside(folder, path) is not { } into || File.Exists(into)) continue;

            Directory.CreateDirectory(Path.GetDirectoryName(into)!);
            WholeFile.Write(into, bytes);

            written++;
        }

        // A document backed by a folder from here on. What it names is on the
        // disk now, and the copies in memory would only be a second answer to
        // the same question.
        Carried = null;
        bundled = false;

        return written;
    }

    /// <summary>
    /// How many files the patch names are still only in memory once it was saved on its own,
    /// as on a phone, where a file is saved with no folder to put them in.
    /// </summary>
    private int Left() => Carried is { } held
        ? PatchBundle.Files(editor.History.Patch, plugins.Modules).Count(held.Bytes.ContainsKey)
        : 0;

    private static string WithoutFiles(IStorageFile file, int left) =>
        $"Saved {file.Name} without {left} file(s) it uses. Save it as a bundle to keep them with it.";

    /// <summary>
    /// The bytes of a file the patch names: out of the bundle that is open where it
    /// holds one, and off the disk where it does not. The same order the libraries
    /// look in, so a bundle cannot come out holding a file nothing was reading.
    /// </summary>
    /// <remarks>Taken as things stand now, so it can be read on a worker while the document moves on.</remarks>
    public Func<string, byte[]?> Bytes()
    {
        var held = Carried;
        var (beside, library) = (SoundFolder.Beside, SoundFolder.Library);

        return path => held is not null && held.Bytes.TryGetValue(path, out var bytes)
            ? bytes
            : PatchPaths.Carriable(path, beside, library);
    }

    /// <summary>The largest file <see cref="CarryAsync"/> takes in, in bytes.</summary>
    public const int MostCarriedBytes = 256 * 1024 * 1024;

    /// <summary>
    /// Takes a picked file with no path on this machine, as a page's picker hands
    /// over, into the files the document carries, and answers the path the patch
    /// names it by, or null where it could not be read.
    /// </summary>
    public async Task<string?> CarryAsync(IStorageFile file)
    {
        try
        {
            await using var stream = await file.OpenReadAsync();
            using var bytes = new MemoryStream();

            var buffer = new byte[81920];

            for (int read; (read = await stream.ReadAsync(buffer)) > 0;)
            {
                if (bytes.Length + read > MostCarriedBytes)
                {
                    report.Say($"Not taken. {file.Name} is larger than {MostCarriedBytes / (1024 * 1024)} MB.");
                    return null;
                }

                bytes.Write(buffer, 0, read);
            }

            return Carry(file.Name, bytes.ToArray());
        }
        catch (Exception ex)
        {
            report.Say($"Could not read {file.Name}: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Carries <paramref name="bytes"/> under <paramref name="name"/> as a bundle
    /// would, and answers the path the patch names it by.
    /// </summary>
    /// <remarks>
    /// The document is a bundle from here on, since nothing else holds the file.
    /// A carried path never changes what it holds, since another module or an undo
    /// may name it: a different file of a taken name is numbered, as a bundle numbers it.
    /// </remarks>
    public string Carry(string name, byte[] bytes)
    {
        Dictionary<string, byte[]> held = new(StringComparer.OrdinalIgnoreCase);

        if (Carried is { } carried)
            foreach (var (kept, keptBytes) in carried.Bytes) held[kept] = keptBytes;

        var path = PatchBundle.Entry(name);
        var (stem, suffix) = (Path.GetFileNameWithoutExtension(path), Path.GetExtension(path));

        for (var n = 2; held.TryGetValue(path, out var had) && !had.AsSpan().SequenceEqual(bytes); n++)
            path = PatchBundle.Entry($"{stem} ({n}){suffix}");

        held[path] = bytes;

        Carried = new BundleFiles(held, SoundFolder, PictureFolder);
        bundled = true;

        reactions.Raise(new FilesMoved(Sounds, Pictures));

        return path;
    }

    /// <summary>
    /// Writes the patch as text, in the language.
    /// </summary>
    /// <remarks>
    /// Two saves in one method, and which it is depends on who owns the patch
    /// (ADR-0068). Where the text is the document this writes the text itself and
    /// is a save like any other. Where the graph is, it prints one instead — which
    /// is lossy, dropping the groups and laying the canvas out again (ADR-0065) —
    /// so it is a copy for reading, sending and diffing. What a printing does keep
    /// is the instrument exactly: the text builds back to the same program.
    /// </remarks>
    public async Task<bool> SaveSourceAsync(IStorageFile file)
    {
        var written = document.Owned ? document.Text : PatchPrinter.Print(editor.History.Patch);

        try
        {
            await PickedFile.WriteAsync(file, Encoding.UTF8.GetBytes(written));

            if (document.Owned)
            {
                // What a bundle was carrying goes beside the text, and the text
                // measures its files from there now — both for the reason a save
                // as a patch file does them (ADR-0060): what has just been written
                // names those files, and they were nowhere but in memory.
                var folder = Path.GetDirectoryName(file.TryGetLocalPath());
                var spilled = folder is { Length: > 0 } ? Scatter(folder) : 0;

                SavedAs(file, asBundle: false);
                document.MarkSourceSaved();

                // The text is the document, so the conversation is kept beside
                // it as it would be beside a patch file. A printing is a copy,
                // and a copy takes nothing with it — ADR-0072.
                KeepConversation(file, written);

                SoundFolder.Beside = folder;
                PictureFolder.Beside = folder;
                reactions.Raise(new FilesMoved(Sounds, Pictures));

                report.Say(Left() is var left and > 0 ? WithoutFiles(file, left)
                    : spilled > 0 ? $"Saved {file.Name}, and {spilled} file(s) beside it."
                    : $"Saved {file.Name}.");

                return true;
            }

            report.Say($"Wrote {file.Name}. It is a copy: what is open is still {Name ?? "the patch"}.");

            // A copy saves nothing, which the caller weighs: going ahead on the
            // strength of a printing would shut the only whole patch there is.
            return true;
        }
        catch (Exception ex)
        {
            report.Say($"Could not write the text: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Opens a patch written as text, which is a patch like any other once it has
    /// been read. Refused whole where it does not read, with every complaint and
    /// the line each is on: half a patch is worse than none.
    /// </summary>
    private async Task OpenSourceAsync(IStorageFile file)
    {
        try
        {
            await using var stream = await file.OpenReadAsync();
            using var reader = new StreamReader(stream);

            var text = await reader.ReadToEndAsync();

            // A pack added since the module list was built is one the text may use.
            packs.Refresh();

            var load = PatchLanguage.Build(text);

            // A pack is installed rather than opened: it holds modules, not a patch.
            if (load.Pack is not null)
            {
                packs.Install(text);
                return;
            }

            if (!load.Ok)
            {
                report.Say(
                    [
                        $"Not opened. {file.Name} does not read.",
                        .. load.Issues.Select(issue => $"{file.Name}:{issue}"),
                    ],
                    load.Report);
                return;
            }

            Became(
                Path.GetFileNameWithoutExtension(file.Name),
                Path.GetDirectoryName(file.TryGetLocalPath()),
                reopen: Opened(file));

            usage.Count(Used.Opened);

            // Whatever preset the list still showed is not this patch.
            playback.Show(load.Patch);

            // The text is the document now, and the canvas is a view of it —
            // ADR-0068. Said by opening on it, because somebody who opened a
            // source file came to read or write source.
            document.TakeSource(text);

            // Kept beside the file, as for a patch file — ADR-0072.
            conversation.Open(ConversationFor(file.TryGetLocalPath(), text));

            report.Say($"Opened {file.Name}. The text is the document; the canvas shows what it builds.");
        }
        catch (Exception ex)
        {
            report.Say($"Could not open the text: {ex.Message}");
        }
    }

    /// <summary>Asks where to save, or null where the picker was canceled.</summary>
    public async Task<IStorageFile?> PickSaveAsync() =>
        await pickers.Save(new FilePickerSaveOptions
        {
            Title = "Save patch",
            // What it is called now, or "patch" for one nobody has named — the
            // dialog is where a name is chosen, so it is where the one already
            // chosen belongs.
            SuggestedFileName = Name ?? "patch",

            // Whichever kind this document already is — see PatchFileKinds.SaveKinds.
            DefaultExtension = PatchFileKinds.SaveExtension(bundled, document.Owned),
            FileTypeChoices = PatchFileKinds.SaveKinds(bundled, document.Owned),
        });

    /// <summary>Writes the document as a bundle or a patch file, as its name says.</summary>
    /// <returns>Whether it was written.</returns>
    public async Task<bool> SavePatchFileAsync(IStorageFile file)
    {
        if (PatchFileKinds.Bundled(file.Name)) return await SaveBundleAsync(file);

        try
        {
            var written = PatchIO.ToJson(editor.History.Patch);

            await PickedFile.WriteAsync(file, Encoding.UTF8.GetBytes(written));

            // A patch saved somewhere new measures its samples from there now,
            // which is what lets one be written beside the sounds it names.
            var folder = Path.GetDirectoryName(file.TryGetLocalPath());

            // And a bundle saved as a loose patch has to put what it was
            // carrying where the patch now says it is, or what has just been
            // written names files that exist nowhere. The inverse of packing,
            // and the one place saving writes more than the file it was given.
            var spilled = folder is { Length: > 0 } ? Scatter(folder) : 0;

            // Only once it is actually on disk. A patch that failed to write is
            // still a patch with everything to lose.
            SavedAs(file, asBundle: false);

            // And what was said about it, beside it — ADR-0072.
            KeepConversation(file, written);

            // Saved as a patch file, so that is the document now — ADR-0068.
            document.DropSource();

            SoundFolder.Beside = folder;
            PictureFolder.Beside = folder;
            reactions.Raise(new FilesMoved(Sounds, Pictures));

            if (Left() is var left and > 0) report.Say(WithoutFiles(file, left));
            else if (spilled > 0) report.Say($"Saved {file.Name}, and {spilled} file(s) beside it.");

            return true;
        }
        catch (Exception ex)
        {
            report.Say($"Could not save patch: {ex.Message}");
            return false;
        }
    }
}
