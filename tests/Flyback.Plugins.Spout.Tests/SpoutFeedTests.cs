using System.Runtime.InteropServices;
using Flyback.Plugins.Settings;
using Flyback.Plugins.Video;
using Shouldly;
using Xunit;

namespace Flyback.Plugins.Spout.Tests;

/// <summary>The picture shared as a Spout sender, read back the way a Spout receiver finds and opens it.</summary>
public sealed unsafe class SpoutFeedTests
{
    private static readonly Guid Texture2D = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    private static SettingValues Named(string name) => new(new Dictionary<string, string> { [SpoutVideoOutput.NameKey] = name });

    [Fact]
    public void Away_from_windows_the_output_says_it_cannot_send_and_what_can()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Spout runs on this machine.");

        var output = new SpoutVideoOutput();

        output.IsSupported.ShouldBeFalse();
        Should.Throw<PlatformNotSupportedException>(() => output.Create(new VideoFormat(64, 36, 30), SettingValues.None))
            .Message.ShouldContain("NDI");
    }

    [Fact]
    public void The_sender_is_listed_described_and_gone_from_the_list_once_closed()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Spout is Windows'.");

        var name = $"Test {Guid.NewGuid():N}";
        var feed = (SpoutFeed)new SpoutVideoOutput().Create(new VideoFormat(32, 18, 30), Named(name));

        try
        {
            feed.Name.ShouldBe(name);
            Listed().ShouldContain(name);

            var info = Details(name);
            (info.Width, info.Height, info.Format).ShouldBe((32u, 18u, SharedTextureInfo.Bgra));
            info.ShareHandle.ShouldNotBe(0u);
        }
        finally
        {
            feed.Dispose();
        }

        Listed().ShouldNotContain(name);
    }

    [Fact]
    public void A_second_sender_of_the_same_name_gets_a_number()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Spout is Windows'.");

        var name = $"Test {Guid.NewGuid():N}";

        using var first = (SpoutFeed)new SpoutVideoOutput().Create(new VideoFormat(8, 8, 30), Named(name));
        using var second = (SpoutFeed)new SpoutVideoOutput().Create(new VideoFormat(8, 8, 30), Named(name));

        second.Name.ShouldBe($"{name}_1");
    }

    [Fact]
    public void A_receiver_opening_the_shared_texture_reads_the_picture_as_it_was_drawn()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Spout is Windows'.");

        const int width = 20, height = 12, stride = width * 4 + 16;
        var drawn = new byte[stride * height];

        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var at = y * stride + x * 4;
                (drawn[at], drawn[at + 1], drawn[at + 2], drawn[at + 3]) = ((byte)x, (byte)y, 200, 255);
            }

        var name = $"Test {Guid.NewGuid():N}";
        using var feed = (SpoutFeed)new SpoutVideoOutput().Create(new VideoFormat(width, height, 30), Named(name));

        feed.Send(new VideoFrame(drawn, stride, TimeSpan.Zero));

        var read = Receive(Details(name));

        for (var y = 0; y < height; y++)
            read.AsSpan(y * width * 4, width * 4).ToArray().ShouldBe(drawn.AsSpan(y * stride, width * 4).ToArray(), $"row {y}");
    }

    private static List<string> Listed()
    {
        using var list = new SharedMemory(SpoutFeed.ListName, 64 * SenderNames.Slot);
        return list.Locked((at, length) => SenderNames.Read(new ReadOnlySpan<byte>((void*)at, length)));
    }

    private static SharedTextureInfo Details(string name)
    {
        using var info = new SharedMemory(name, sizeof(SharedTextureInfo));
        return info.Locked((at, _) => *(SharedTextureInfo*)at);
    }

    /// <summary>The shared texture's pixels, opened on a device of the receiver's own and copied where the processor can read them.</summary>
    private static byte[] Receive(SharedTextureInfo info)
    {
        IntPtr device, context;

        if (SharedTexture.D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, null, 0, 7, &device, null, &context) < 0)
            SharedTexture.Check(SharedTexture.D3D11CreateDevice(IntPtr.Zero, 5, IntPtr.Zero, 0x20, null, 0, 7, &device, null, &context), "make a device");

        IntPtr shared = IntPtr.Zero, staging = IntPtr.Zero;

        try
        {
            var iid = Texture2D;
            SharedTexture.Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, Guid*, IntPtr*, int>)SharedTexture.Slot(device, 28))(device, (IntPtr)info.ShareHandle, &iid, &shared), "open the shared texture");

            var description = new SharedTexture.TextureDescription
            {
                Width = info.Width,
                Height = info.Height,
                MipLevels = 1,
                ArraySize = 1,
                Format = info.Format,
                SampleCount = 1,
                Usage = 3,
                CpuAccessFlags = 0x20000,
            };

            SharedTexture.Check(((delegate* unmanaged[Stdcall]<IntPtr, SharedTexture.TextureDescription*, IntPtr, IntPtr*, int>)SharedTexture.Slot(device, 5))(device, &description, IntPtr.Zero, &staging), "make a texture to read");

            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, void>)SharedTexture.Slot(context, 47))(context, staging, shared);

            Mapped mapped;
            SharedTexture.Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, int, uint, Mapped*, int>)SharedTexture.Slot(context, 14))(context, staging, 0, 1, 0, &mapped), "read the texture");

            try
            {
                var width = (int)info.Width;
                var pixels = new byte[width * (int)info.Height * 4];

                for (var y = 0; y < info.Height; y++)
                    new ReadOnlySpan<byte>((byte*)mapped.Data + (long)y * mapped.RowPitch, width * 4).CopyTo(pixels.AsSpan(y * width * 4));

                return pixels;
            }
            finally
            {
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, void>)SharedTexture.Slot(context, 15))(context, staging, 0);
            }
        }
        finally
        {
            SharedTexture.Release(staging);
            SharedTexture.Release(shared);
            SharedTexture.Release(context);
            SharedTexture.Release(device);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Mapped
    {
        public IntPtr Data;
        public uint RowPitch;
        public uint DepthPitch;
    }
}
