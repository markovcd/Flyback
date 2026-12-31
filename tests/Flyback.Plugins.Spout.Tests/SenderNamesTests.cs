using System.Text;
using Shouldly;
using Xunit;

namespace Flyback.Plugins.Spout.Tests;

/// <summary>Spout's list of senders, read and written in the layout its own programs share.</summary>
public sealed class SenderNamesTests
{
    [Fact]
    public void Names_are_written_sorted_in_slots_and_the_list_ends_at_the_first_empty_one()
    {
        var buffer = new byte[4 * SenderNames.Slot];
        buffer.AsSpan().Fill(0xAA);

        SenderNames.Write(buffer, ["Resolume", "Flyback", "Arena"]);

        Encoding.UTF8.GetString(buffer, 0, 5).ShouldBe("Arena");
        buffer[5].ShouldBe((byte)0);
        Encoding.UTF8.GetString(buffer, SenderNames.Slot, 7).ShouldBe("Flyback");
        buffer[3 * SenderNames.Slot].ShouldBe((byte)0);
        SenderNames.Read(buffer).ShouldBe(["Arena", "Flyback", "Resolume"]);
    }

    [Fact]
    public void A_full_list_keeps_as_many_as_fit()
    {
        var buffer = new byte[2 * SenderNames.Slot];

        SenderNames.Write(buffer, ["c", "a", "b"]);

        SenderNames.Read(buffer).ShouldBe(["a", "b"]);
    }

    [Fact]
    public void A_name_somebody_has_gets_the_next_free_number()
    {
        SenderNames.Free("Flyback", ["Arena"]).ShouldBe("Flyback");
        SenderNames.Free("Flyback", ["Flyback", "Flyback_1"]).ShouldBe("Flyback_2");
    }

    [Fact]
    public void A_long_name_is_cut_at_a_whole_character_with_room_for_a_number()
    {
        var cut = SenderNames.Fit(new string('é', 300));

        Encoding.UTF8.GetByteCount(cut).ShouldBeLessThanOrEqualTo(SenderNames.Slot - 16);
        cut.ShouldAllBe(c => c == 'é');
    }

    [Fact]
    public unsafe void A_sender_s_details_take_the_280_bytes_Spout_reads()
    {
        sizeof(SharedTextureInfo).ShouldBe(280);
    }
}
