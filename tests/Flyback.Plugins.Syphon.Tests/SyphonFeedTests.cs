using Flyback.Plugins.Settings;
using Flyback.Plugins.Video;
using Shouldly;
using Xunit;

namespace Flyback.Plugins.Syphon.Tests;

/// <summary>The picture shared over Syphon's own protocol, checked against a client playing Syphon's part.</summary>
/// <remarks>That a source is announced needs a main run loop to hear, so it is checked against a real Syphon client by hand.</remarks>
public sealed class SyphonFeedTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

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
    public void A_client_is_told_the_surface_and_each_frame_and_reads_the_picture_bottom_row_first()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Syphon is macOS's.");

        const int width = 20, height = 12, stride = width * 4 + 16;
        var drawn = Gradient(width, height, stride);

        using var client = new SyphonClient();
        using var surface = new SharedSurface(width, height);
        using var server = new SyphonServer("Test");

        client.Join(server.Uuid);
        surface.Write(drawn, stride);
        server.Publish(surface.Id);

        var told = Next(client);
        told.Notice.ShouldBe(2);
        Next(client).Notice.ShouldBe(1);

        var (w, h, read) = SurfaceReader.Read(told.Surface.ShouldNotBeNull());
        (w, h).ShouldBe((width, height));

        for (var y = 0; y < height; y++)
            read.AsSpan((height - 1 - y) * width * 4, width * 4).ToArray().ShouldBe(drawn.AsSpan(y * stride, width * 4).ToArray(), $"row {y}");
    }

    [Fact]
    public void A_client_is_told_when_the_source_stops()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Syphon is macOS's.");

        using var client = new SyphonClient();
        var server = new SyphonServer("Test");

        client.Join(server.Uuid);
        server.Publish(1);
        Next(client).Notice.ShouldBe(2);
        Next(client).Notice.ShouldBe(1);

        server.Dispose();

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

    private static (int Notice, uint? Surface) Next(SyphonClient client) =>
        client.Told.TryTake(out var told, Patience) ? told : throw new ShouldAssertException($"The server said nothing within {Patience.TotalSeconds} s.");
}
