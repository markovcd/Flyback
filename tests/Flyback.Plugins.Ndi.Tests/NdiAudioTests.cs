using System.Runtime.InteropServices;
using Flyback.Plugins.Audio;
using Shouldly;
using Xunit;

namespace Flyback.Plugins.Ndi.Tests;

/// <summary>How the sound is cut into blocks, paced and handed to NDI.</summary>
public class NdiAudioTests
{
    [Fact]
    public void A_block_of_sound_is_laid_out_as_NDI_s_header_has_it()
    {
        Marshal.SizeOf<NdiAudioFrame>().ShouldBe(56);
        Marshal.OffsetOf<NdiAudioFrame>(nameof(NdiAudioFrame.Timecode)).ShouldBe(16);
        Marshal.OffsetOf<NdiAudioFrame>(nameof(NdiAudioFrame.Data)).ShouldBe(24);
        Marshal.OffsetOf<NdiAudioFrame>(nameof(NdiAudioFrame.ChannelStride)).ShouldBe(32);
        Marshal.OffsetOf<NdiAudioFrame>(nameof(NdiAudioFrame.Metadata)).ShouldBe(40);
        Marshal.OffsetOf<NdiAudioFrame>(nameof(NdiAudioFrame.Timestamp)).ShouldBe(48);
    }

    [Fact]
    public void Interleaved_stereo_goes_out_one_channel_after_the_other()
    {
        var planar = new float[6];

        NdiAudioDevice.Planar([1, -1, 2, -2, 3, -3], planar, 2);

        planar.ShouldBe([1f, 2, 3, -1, -2, -3]);
    }

    [Theory]
    [InlineData(48000, 30, 1440)]
    [InlineData(48000, 1, 240)]
    [InlineData(44100, 10, 441)]
    public void A_block_holds_the_latency_asked_for_and_no_less_than_five_milliseconds(int rate, int milliseconds, int frames) =>
        NdiAudioDevice.BlockFrames(new AudioFormat(rate, 2, milliseconds)).ShouldBe(frames);

    [Fact]
    public void One_block_goes_ahead_of_the_clock_and_the_rest_at_its_pace()
    {
        var block = TimeSpan.FromMilliseconds(10);

        NdiAudioDevice.Due(0, block).ShouldBe(TimeSpan.Zero);
        NdiAudioDevice.Due(1, block).ShouldBe(TimeSpan.Zero);
        NdiAudioDevice.Due(2, block).ShouldBe(block);
        NdiAudioDevice.Due(100, block).ShouldBe(block * 99);
    }

    /// <summary>The picture and the sound sent under one name are one source, taken off the network when both are done.</summary>
    [Fact]
    public void The_picture_and_the_sound_under_one_name_share_one_source()
    {
        var name = $"Flyback {Guid.NewGuid():N}";
        var made = 0;
        var destroyed = new List<IntPtr>();

        var picture = NdiSender.Acquire(name, _ => ++made, destroyed.Add);
        var sound = NdiSender.Acquire(name, _ => ++made, destroyed.Add);

        made.ShouldBe(1);
        sound.Handle.ShouldBe(picture.Handle);

        picture.Dispose();
        picture.Dispose();
        destroyed.ShouldBeEmpty();

        sound.Dispose();
        destroyed.ShouldBe([(IntPtr)1]);

        using var next = NdiSender.Acquire(name, _ => ++made, destroyed.Add);
        next.Handle.ShouldBe((IntPtr)2, "a source taken off the network is made again");
    }

    [Fact]
    public void A_source_NDI_refuses_is_said_and_not_held()
    {
        var name = $"Flyback {Guid.NewGuid():N}";

        Should.Throw<InvalidOperationException>(() => NdiSender.Acquire(name, _ => IntPtr.Zero, _ => { }))
            .Message.ShouldContain(name);

        using var next = NdiSender.Acquire(name, _ => 1, _ => { });
        next.Handle.ShouldBe((IntPtr)1, "a refusal leaves nothing behind for the next to share");
    }

    [Fact]
    public void The_sound_is_offered_only_below_every_backend_that_plays()
    {
        var output = new NdiAudioOutput();

        output.Id.ShouldBe("ndi");
        output.Priority.ShouldBeLessThan(0);
        output.Form(Flyback.Plugins.Settings.SettingValues.None).Single().Key.ShouldBe(NdiVideoOutput.NameKey);
    }
}
