using Shouldly;
using Xunit;

namespace Flyback.Assist.Tests;

public class MediaNotesTests
{
    /// <summary>Names what is there and no more, and says it is Flyback speaking.</summary>
    [Theory]
    [InlineData(1, 0, true, false)]
    [InlineData(0, 2, false, true)]
    [InlineData(3, 1, true, true)]
    public void A_caption_names_what_rides_with_the_answers(int pictures, int sounds, bool frames, bool clip)
    {
        var said = MediaNotes.Caption(pictures, sounds).ShouldNotBeNull();

        said.ShouldStartWith("[From Flyback, not the person:");
        said.Contains("frames", StringComparison.Ordinal).ShouldBe(frames);
        said.Contains("clip", StringComparison.Ordinal).ShouldBe(clip);
    }

    [Fact]
    public void Nothing_shown_or_played_has_no_caption() => MediaNotes.Caption(0, 0).ShouldBeNull();
}
