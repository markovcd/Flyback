using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Flyback.Editor.Gallery;
using Flyback.Engine.Graph;
using Flyback.Engine.Render;
using Flyback.Host;
using Flyback.Plugins.Hosting;
using Shouldly;
using Xunit;

namespace Flyback.Editor.Tests;

/// <summary>
/// The presets somebody saved: a folder of bundles, one a preset, named by its file.
/// </summary>
public class PresetLibraryTests : IDisposable
{
    private readonly string folder = Path.Combine(
        Path.GetTempPath(),
        "flyback-presets-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);

        GC.SuppressFinalize(this);
    }

    private PresetLibrary Library() => new(folder);

    /// <summary>Time into a sine into the Output.</summary>
    private static Patch Tone(float hertz = 220f)
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);

        var time = b.Add("time", 0, 0);
        var osc = b.Add("osc.sine", 300, 0, (1, hertz));
        var sink = b.Add(OutputModule.TypeId, 600, 0);

        b.Wire(time, 0, osc, 0).Wire(osc, 0, sink, OutputModule.LeftPort);

        return b.Patch;
    }

    private static byte[]? Nothing(string path) => null;

    /// <summary>A white picture, as the bytes of the file a patch would name.</summary>
    private static byte[] White()
    {
        var pixels = new byte[4 * 4 * 4];
        Array.Fill(pixels, (byte)255);

        using var file = new MemoryStream();
        PngWriter.WriteBgra(file, pixels, 4, 4, 16);

        return file.ToArray();
    }

    /// <summary>A built preset opens with the files it carries, and a saved folder has no say in them.</summary>
    [Fact]
    public void A_built_preset_opens_with_the_files_it_carries()
    {
        using var clip = new MemoryStream();
        WavWriter.Write(clip, [0.5f, -0.5f, 0.25f], 8_000, 1);

        var files = new Dictionary<string, byte[]> { ["line.wav"] = clip.ToArray() };
        var preset = new PatchPreset("Speaking", _ => Tone()) { Files = () => files };

        var opened = PresetLibrary.Open(preset, Library(), NodeCatalog.BuiltIn);

        opened.Samples.Find("line.wav").ShouldNotBeNull().Samples.Length.ShouldBe(3);
    }

    [Fact]
    public async Task A_library_with_no_folder_keeps_nothing_and_saves_nothing()
    {
        var none = new PresetLibrary((string?)null);

        none.Keeps.ShouldBeFalse();
        none.All.ShouldBeEmpty();
        await Should.ThrowAsync<InvalidOperationException>(() => none.SaveAsync("Tone", Tone(), Nothing, NodeCatalog.BuiltIn));
    }

    /// <summary>
    /// A preset saved with the picture it shows is opened with it, and its tile is
    /// drawn from it.
    /// </summary>
    [Fact]
    public async Task A_saved_preset_is_opened_and_drawn_with_the_files_in_its_bundle()
    {
        var patch = new Patch();
        var shown = NodeInstance.Create(NodeCatalog.BuiltIn.Require(SourceModules.PictureTypeId), 0, 0);
        var sink = NodeInstance.Create(NodeCatalog.BuiltIn.Require(OutputModule.TypeId), 300, 0);

        PictureExtra.Set(shown, "white.png");
        patch.Nodes.Add(shown);
        patch.Nodes.Add(sink);
        patch.Connect(shown.Id, 0, sink.Id, OutputModule.ColorPort);

        var library = Library();
        var saved = await library.SaveAsync("Shown", patch, name => name == "white.png" ? White() : null, NodeCatalog.BuiltIn);

        var opened = PresetLibrary.Open(saved.Preset, library, NodeCatalog.BuiltIn);

        // Packing renames what it carries, so the name is asked of the patch that came back.
        var named = PictureExtra.Of(opened.Patch.Nodes.Single(n => n.TypeId == SourceModules.PictureTypeId));

        opened.Pictures.Find(named).ShouldNotBeNull(opened.Pictures.Explain(named));

        var tile = await new PresetThumbnails(PluginCatalog.Empty, saved: library).Of(saved.Preset, TestContext.Current.CancellationToken);

        tile.Pixels.ShouldNotBeNull();
        tile.Pixels.ShouldContain((byte)255);

        var bare = await new PresetThumbnails(PluginCatalog.Empty).Of(saved.Preset, TestContext.Current.CancellationToken);

        bare.Pixels.ShouldBeNull("without its bundle the picture is a file that cannot be found");
    }

    /// <summary>A thumbnail kept from before is not the one shown for a preset saved over since.</summary>
    [Fact]
    public async Task A_preset_saved_over_is_drawn_again_rather_than_found_on_disk()
    {
        var patch = new Patch();
        var shown = NodeInstance.Create(NodeCatalog.BuiltIn.Require(SourceModules.PictureTypeId), 0, 0);
        var sink = NodeInstance.Create(NodeCatalog.BuiltIn.Require(OutputModule.TypeId), 300, 0);

        PictureExtra.Set(shown, "white.png");
        patch.Nodes.Add(shown);
        patch.Nodes.Add(sink);
        patch.Connect(shown.Id, 0, sink.Id, OutputModule.ColorPort);

        var library = Library();
        var kept = Path.Combine(folder, "thumbnails");
        var first = await library.SaveAsync("Shown", patch, name => name == "white.png" ? White() : null, NodeCatalog.BuiltIn);

        var before = await new PresetThumbnails(PluginCatalog.Empty, folders: new() { ThumbnailFolder = kept }, saved: library).Of(first.Preset, TestContext.Current.CancellationToken);

        before.Pixels.ShouldNotBeNull();

        var second = await library.SaveAsync("Shown", Tone(), Nothing, NodeCatalog.BuiltIn);
        var after = await new PresetThumbnails(PluginCatalog.Empty, folders: new() { ThumbnailFolder = kept }, saved: library).Of(second.Preset, TestContext.Current.CancellationToken);

        after.Pixels.ShouldBeNull("the preset is a tone now, with nothing to see");
    }

    [Fact]
    public async Task A_saved_preset_is_a_bundle_listed_by_its_name()
    {
        var library = Library();

        library.All.ShouldBeEmpty("nothing has been saved yet");

        await library.SaveAsync("Low hum", Tone(), Nothing, NodeCatalog.BuiltIn);

        var saved = library.All.ShouldHaveSingleItem();

        saved.Name.ShouldBe("Low hum");
        saved.Path.ShouldBe(Path.Combine(folder, "Low hum" + PatchBundle.Extension));
        File.Exists(saved.Path).ShouldBeTrue();

        new PresetLibrary(folder).All.ShouldHaveSingleItem().Name.ShouldBe("Low hum", "it is read back off the disk");
    }

    [Fact]
    public async Task A_saved_preset_builds_the_patch_it_was_saved_from()
    {
        var library = Library();
        var patch = Tone(330f);

        await library.SaveAsync("Tone", patch, Nothing, NodeCatalog.BuiltIn);

        var built = library.All.Single().Preset.Build(NodeCatalog.BuiltIn);

        built.Nodes.Select(n => n.TypeId).ShouldBe(patch.Nodes.Select(n => n.TypeId));
        built.Connections.Count.ShouldBe(patch.Connections.Count);
        built.Nodes.Single(n => n.TypeId == "osc.sine").InputValues[1].ShouldBe(330f);
    }

    /// <summary>
    /// Saving under a name already saved replaces it — one entry, the new patch —
    /// and is a new preset, so nothing drawn from the old one is shown for it.
    /// </summary>
    [Fact]
    public async Task Saving_under_a_name_already_saved_replaces_it()
    {
        var library = Library();

        await library.SaveAsync("Tone", Tone(), Nothing, NodeCatalog.BuiltIn);
        var before = library.All.Single().Preset;

        await library.SaveAsync("tone", Tone(440f), Nothing, NodeCatalog.BuiltIn);

        var after = library.All.ShouldHaveSingleItem();

        after.Preset.ShouldNotBeSameAs(before);
        after.Preset.Build(NodeCatalog.BuiltIn).Nodes.Single(n => n.TypeId == "osc.sine").InputValues[1].ShouldBe(440f);
    }

    /// <summary>
    /// A tile drawing a preset reads its file on a thread of its own, so a save
    /// over that preset lands while the file is open — see <see cref="SavedPreset.Open"/>,
    /// which shares it for reading and for deleting.
    /// </summary>
    [Fact]
    public async Task Saving_over_one_that_is_being_read_replaces_it_anyway()
    {
        var library = Library();
        var saved = await library.SaveAsync("Tone", Tone(), Nothing, NodeCatalog.BuiltIn);

        using (new FileStream(saved.Path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            await library.SaveAsync("Tone", Tone(440f), Nothing, NodeCatalog.BuiltIn);

        library.All.ShouldHaveSingleItem().Preset.Build(NodeCatalog.BuiltIn)
            .Nodes.Single(n => n.TypeId == "osc.sine").InputValues[1].ShouldBe(440f);

        Directory.EnumerateFiles(folder).ShouldHaveSingleItem("nothing is left half written");
    }

    [Fact]
    public async Task A_preset_stays_the_same_preset_across_a_save_of_another()
    {
        var library = Library();

        await library.SaveAsync("One", Tone(), Nothing, NodeCatalog.BuiltIn);
        var one = library.All.Single().Preset;

        await library.SaveAsync("Two", Tone(), Nothing, NodeCatalog.BuiltIn);

        library.All.Select(entry => entry.Name).ShouldBe(["One", "Two"]);
        library.Holding(one).ShouldNotBeNull().Name.ShouldBe("One");
    }

    [Fact]
    public async Task Removing_one_deletes_its_file()
    {
        var library = Library();
        var saved = await library.SaveAsync("Gone", Tone(), Nothing, NodeCatalog.BuiltIn);

        library.Remove(saved).ShouldBeTrue();

        library.All.ShouldBeEmpty();
        File.Exists(saved.Path).ShouldBeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("In/Out")]
    [InlineData("a:b")]
    [InlineData("Trailing.")]
    public async Task A_name_that_cannot_be_a_file_name_is_refused(string name)
    {
        PresetLibrary.Refusal(name).ShouldNotBeNull();

        await Should.ThrowAsync<ArgumentException>(() => Library().SaveAsync(name, Tone(), Nothing, NodeCatalog.BuiltIn));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("Mycelium")]
    public void A_startup_preset_not_offered_opens_Plasma(string? chosen)
    {
        var offered = PresetLibrary.Ordered(Presets.All, saved: null);

        offered[PresetLibrary.Opening(offered, chosen)].Name.ShouldBe("Plasma");
    }

    [Fact]
    public void A_startup_preset_offered_opens_itself()
    {
        var offered = PresetLibrary.Ordered(Presets.All, saved: null);

        offered[PresetLibrary.Opening(offered, "Feedback tunnel")].Name.ShouldBe("Feedback tunnel");
    }

    /// <summary>A name as long as a file's may be leaves the plain patch's shorter one fitting and the bundle's not.</summary>
    [Fact]
    public async Task A_save_that_fails_leaves_the_plain_patch_of_the_same_name()
    {
        var name = new string('n', 251);
        var byHand = Path.Combine(folder, $"{name}.{PatchIO.FileExtension}");

        Directory.CreateDirectory(folder);
        File.WriteAllText(byHand, PatchIO.ToJson(Tone()));

        await Should.ThrowAsync<IOException>(() => Library().SaveAsync(name, Tone(440f), Nothing, NodeCatalog.BuiltIn));

        Library().All.ShouldHaveSingleItem().Path.ShouldBe(byHand);
    }

    [Fact]
    public async Task A_plain_patch_saved_over_is_a_bundle_and_the_plain_one_is_gone()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"By hand.{PatchIO.FileExtension}"), PatchIO.ToJson(Tone()));

        await Library().SaveAsync("By hand", Tone(440f), Nothing, NodeCatalog.BuiltIn);

        Directory.GetFiles(folder).ShouldHaveSingleItem().ShouldEndWith($"By hand{PatchBundle.Extension}");
    }

    /// <summary>A patch dropped into the folder by hand is a preset too.</summary>
    [Fact]
    public void A_plain_patch_in_the_folder_is_listed()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"By hand.{PatchIO.FileExtension}"), PatchIO.ToJson(Tone()));

        var saved = Library().All.ShouldHaveSingleItem();

        saved.Name.ShouldBe("By hand");
        saved.Preset.Build(NodeCatalog.BuiltIn).Nodes.Count.ShouldBe(3);
    }
}
