using Flyback.Plugins.Settings;
using Flyback.Plugins.Video;
using Shouldly;
using Xunit;

namespace Flyback.Plugins.Syphon.Tests;

/// <summary>The picture shared over Syphon's own protocol, checked against a client playing Syphon's part.</summary>
public sealed class SyphonFeedTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private static SettingValues Named(string name) => new(new Dictionary<string, string> { [SyphonVideoOutput.NameKey] = name });

    /// <summary>A frame whose every pixel says where it is, so a flipped or shifted copy shows.</summary>
    private static byte[] Gradient(int width, int height, int stride)
    {
        var pixels = new byte[stride * height];

        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var at = y * stride + x * 4;
            pixels[at] = (byte)x;
            pixels[at + 1] = (byte)y;
            pixels[at + 2] = 200;
            pixels[at + 3] = 255;
        }

        return pixels;
    }

    [Fact]
    public void Away_from_a_mac_the_output_says_it_cannot_send_and_what_can()
    {
        Assert.SkipWhen(OperatingSystem.IsMacOS(), "Syphon runs on this machine.");

        var output = new SyphonVideoOutput();

        output.IsSupported.ShouldBeFalse();
        Should.Throw<PlatformNotSupportedException>(() => output.Create(new VideoFormat(64, 36, 30), SettingValues.None))
            .Message.ShouldContain("NDI");
    }

    [Fact]
    public void The_source_is_announced_by_the_name_it_was_given_and_answers_when_asked_again()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Syphon is macOS's.");

        using var client = new SyphonClient();
        var name = Unique();
        using var feed = new SyphonVideoOutput().Create(new VideoFormat(16, 9, 30), Named(name));

        var heard = Heard(client, name);
        heard.App.ShouldBe("Flyback");
        heard.Uuid.ShouldStartWith("info.v002.Syphon.");

        SyphonClient.AskForServers();

        Heard(client, name).Uuid.ShouldBe(heard.Uuid);
    }

    [Fact]
    public void A_client_is_told_the_surface_and_each_frame_and_reads_the_picture_as_it_was_drawn()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Syphon is macOS's.");

        const int width = 20, height = 12, stride = width * 4 + 16;
        var drawn = Gradient(width, height, stride);

        using var client = new SyphonClient();
        var name = Unique();
        using var feed = new SyphonVideoOutput().Create(new VideoFormat(width, height, 30), Named(name));

        client.Join(Heard(client, name).Uuid);
        feed.Send(new VideoFrame(drawn, stride, TimeSpan.Zero));

        var told = Next(client);
        told.Notice.ShouldBe(2);
        Next(client).Notice.ShouldBe(1);

        var (w, h, read) = SurfaceReader.Read(told.Surface.ShouldNotBeNull());
        (w, h).ShouldBe((width, height));

        for (var y = 0; y < height; y++)
            read.AsSpan(y * width * 4, width * 4).ToArray().ShouldBe(drawn.AsSpan(y * stride, width * 4).ToArray(), $"row {y}");
    }

    [Fact]
    public void A_client_is_told_when_the_source_stops()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Syphon is macOS's.");

        using var client = new SyphonClient();
        var name = Unique();
        var feed = new SyphonVideoOutput().Create(new VideoFormat(8, 8, 30), Named(name));

        client.Join(Heard(client, name).Uuid);
        feed.Send(new VideoFrame(new byte[8 * 8 * 4], 8 * 4, TimeSpan.Zero));
        Next(client).Notice.ShouldBe(2);
        Next(client).Notice.ShouldBe(1);

        feed.Dispose();

        Next(client).Notice.ShouldBe(3);
    }

    [Fact]
    public void A_message_that_is_not_a_client_id_is_ignored()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Syphon is macOS's.");

        var number = KeyedArchive.Number(7);
        var data = KeyedArchive.Archive(number);

        try
        {
            SyphonServer.ClientId(data).ShouldBeNull();
        }
        finally
        {
            CoreFoundation.CFRelease(data);
            CoreFoundation.CFRelease(number);
        }

        var tooLong = CoreFoundation.String(new string('x', SyphonServer.LongestClientId + 1));
        var archived = KeyedArchive.Archive(tooLong);

        try
        {
            SyphonServer.ClientId(archived).ShouldBeNull();
        }
        finally
        {
            CoreFoundation.CFRelease(archived);
            CoreFoundation.CFRelease(tooLong);
        }
    }

    /// <summary>A name no other run's source has, since every Syphon client on the machine hears every announcement.</summary>
    private static string Unique() => $"Test {Guid.NewGuid():N}";

    private static (string Uuid, string? Name, string? App) Heard(SyphonClient client, string name)
    {
        while (client.Announced.TryTake(out var heard, Patience))
            if (heard.Name == name) return heard;

        throw new ShouldAssertException($"No source called {name} was announced within {Patience.TotalSeconds} s.");
    }

    private static (int Notice, uint? Surface) Next(SyphonClient client) =>
        client.Told.TryTake(out var told, Patience) ? told : throw new ShouldAssertException($"The server said nothing within {Patience.TotalSeconds} s.");
}
