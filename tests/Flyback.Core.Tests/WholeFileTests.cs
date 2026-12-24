using System.Text;
using Shouldly;

namespace Flyback.Core.Tests;

/// <summary>A file is written whole or not at all, whatever stops the writing.</summary>
public sealed class WholeFileTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flyback-whole");

    private string Target => Path.Combine(folder.FullName, "kept.txt");

    public void Dispose() => folder.Delete(recursive: true);

    [Fact]
    public void A_new_file_is_written()
    {
        WholeFile.Write(Target, "zażółć");

        File.ReadAllBytes(Target).ShouldBe(Encoding.UTF8.GetBytes("zażółć"), "with no byte order mark");
        Left().ShouldBe(["kept.txt"]);
    }

    [Fact]
    public void A_file_already_there_is_replaced()
    {
        File.WriteAllText(Target, "the old one, and longer");

        WholeFile.Write(Target, "new");

        File.ReadAllText(Target).ShouldBe("new");
        Left().ShouldBe(["kept.txt"]);
    }

    /// <summary>What a full disk does: some of the bytes land, and then none.</summary>
    [Fact]
    public void A_write_that_fails_halfway_leaves_the_old_file_and_nothing_beside_it()
    {
        File.WriteAllText(Target, "old");

        Should.Throw<IOException>(() => WholeFile.Write(Target, HalfOfIt));

        File.ReadAllText(Target).ShouldBe("old");
        Left().ShouldBe(["kept.txt"]);
    }

    [Fact]
    public void A_new_file_that_fails_halfway_is_not_there()
    {
        Should.Throw<IOException>(() => WholeFile.Write(Target, HalfOfIt));

        Left().ShouldBeEmpty();
    }

    [Fact]
    public void A_reader_of_the_old_file_reads_it_whole()
    {
        File.WriteAllText(Target, "old");

        using var reading = new StreamReader(
            new FileStream(Target, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));

        WholeFile.Write(Target, "new");

        reading.ReadToEnd().ShouldBe("old");
        File.ReadAllText(Target).ShouldBe("new");
    }

    [Fact]
    public void A_read_only_file_is_refused_and_kept()
    {
        File.WriteAllText(Target, "old");
        File.SetAttributes(Target, FileAttributes.ReadOnly);

        try
        {
            Should.Throw<UnauthorizedAccessException>(() => WholeFile.Write(Target, "new")).Message.ShouldContain("kept.txt");
            File.ReadAllText(Target).ShouldBe("old");
        }
        finally
        {
            File.SetAttributes(Target, FileAttributes.Normal);
        }
    }

    [Fact]
    public void A_folder_that_is_not_there_is_an_error() =>
        Should.Throw<DirectoryNotFoundException>(() => WholeFile.Write(Path.Combine(folder.FullName, "nowhere", "kept.txt"), "new"));

    /// <summary>The name it is written under first is its own, so a name as long as a folder takes still fits.</summary>
    [Fact]
    public void A_name_as_long_as_a_folder_takes_is_written()
    {
        var name = new string('n', 250) + ".fbk";

        WholeFile.Write(Path.Combine(folder.FullName, name), "new");

        Left().ShouldBe([name]);
    }

    [Fact]
    public void A_link_stays_a_link_and_the_file_it_points_at_is_written()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "making a link there takes a privilege");

        var elsewhere = folder.CreateSubdirectory("elsewhere");
        var pointed = Path.Combine(elsewhere.FullName, "real.txt");
        File.WriteAllText(pointed, "old");
        File.CreateSymbolicLink(Target, pointed);

        WholeFile.Write(Target, "new");

        new FileInfo(Target).LinkTarget.ShouldBe(pointed);
        File.ReadAllText(pointed).ShouldBe("new");
    }

    [Fact]
    public void Who_may_read_the_file_stays_as_it_was()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("a Unix mode");
            return;
        }

        const UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        File.WriteAllText(Target, "old");
        File.SetUnixFileMode(Target, mode);

        WholeFile.Write(Target, "new");

        File.GetUnixFileMode(Target).ShouldBe(mode);
    }

    [Fact]
    public void A_folder_that_takes_no_new_file_still_has_its_file_written()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("a Unix mode");
            return;
        }

        Assert.SkipWhen(Environment.IsPrivilegedProcess, "a folder refuses nothing to root");

        var whole = folder.UnixFileMode;
        File.WriteAllText(Target, "the old one, and longer");
        File.SetUnixFileMode(folder.FullName, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        try
        {
            WholeFile.Write(Target, "new");
            File.ReadAllText(Target).ShouldBe("new");
        }
        finally
        {
            File.SetUnixFileMode(folder.FullName, whole);
        }
    }

    [Fact]
    public void A_device_is_written_to_and_never_replaced()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "devices have no path there");

        WholeFile.Write("/dev/null", "new");

        File.Exists("/dev/null").ShouldBeTrue();
        new FileInfo("/dev/null").Length.ShouldBe(0);
        Directory.EnumerateFiles("/dev", "flyback-*").ShouldBeEmpty();
    }

    [Fact]
    public void A_sweep_deletes_only_what_a_crash_left_over_an_hour_ago()
    {
        foreach (var name in new[] { "flyback-old.tmp", "flyback-new.tmp", "flyback-old.fbk", "somebody's.tmp" })
        {
            var path = Path.Combine(folder.FullName, name);
            File.WriteAllText(path, "half of it");
            if (name != "flyback-new.tmp") File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddHours(-2));
        }

        WholeFile.Sweep(folder.FullName);

        Left().Order().ShouldBe(["flyback-new.tmp", "flyback-old.fbk", "somebody's.tmp"], ignoreOrder: true);
    }

    private static void HalfOfIt(Stream stream)
    {
        stream.Write("half of it"u8);
        stream.Flush();

        throw new IOException("There is not enough space on the disk.");
    }

    private IEnumerable<string> Left() => folder.EnumerateFiles().Select(file => file.Name);
}
