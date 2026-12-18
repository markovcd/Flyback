using Flyback.Editor.Canvas;
using Shouldly;
using Xunit;

namespace Flyback.Editor.Tests.Canvas;

/// <summary>What the canvas keeps between frames, and when it lets it go.</summary>
public class RememberedTests
{
    [Fact]
    public void The_same_key_gives_back_what_was_made()
    {
        using var kept = new Remembered<int, object>(8);

        var first = kept.Get(1, static _ => new object());

        kept.Get(1, static _ => new object()).ShouldBeSameAs(first);
    }

    [Fact]
    public void A_new_era_makes_everything_again()
    {
        var era = new object();
        using var kept = new Remembered<int, object>(8, () => era);

        var first = kept.Get(1, static _ => new object());
        era = new object();

        kept.Get(1, static _ => new object()).ShouldNotBeSameAs(first);
    }

    [Fact]
    public void The_same_era_keeps_what_was_made()
    {
        var era = new object();
        using var kept = new Remembered<int, object>(8, () => era);

        var first = kept.Get(1, static _ => new object());

        kept.Get(1, static _ => new object()).ShouldBeSameAs(first);
    }
}
