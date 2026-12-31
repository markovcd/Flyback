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

        SenderNames.Write(buffer, Bytes("Resolume", "Flyback", "Arena"));

        Encoding.UTF8.GetString(buffer, 0, 5).ShouldBe("Arena");
        buffer[5].ShouldBe((byte)0);
        Encoding.UTF8.GetString(buffer, SenderNames.Slot, 7).ShouldBe("Flyback");
        buffer[3 * SenderNames.Slot].ShouldBe((byte)0);
        Text(SenderNames.Read(buffer)).ShouldBe(["Arena", "Flyback", "Resolume"]);
    }

    [Fact]
    public void More_names_than_the_list_holds_are_refused_rather_than_one_dropped()
    {
        var buffer = new byte[2 * SenderNames.Slot];

        Should.Throw<ArgumentException>(() => SenderNames.Write(buffer, Bytes("c", "a", "b")));
        SenderNames.Room(buffer).ShouldBe(2);
    }

    [Fact]
    public void Another_program_s_name_is_written_back_byte_for_byte()
    {
        var buffer = new byte[2 * SenderNames.Slot];
        byte[] latin1 = [0x43, 0x61, 0x66, 0xE9];

        SenderNames.Write(buffer, [latin1]);
        SenderNames.Write(buffer, [.. SenderNames.Read(buffer), "Flyback"u8.ToArray()]);

        SenderNames.Read(buffer).ShouldContain(n => n.SequenceEqual(latin1));
    }

    [Fact]
    public void A_name_somebody_has_gets_the_next_free_number()
    {
        SenderNames.Free("Flyback", Bytes("Arena")).ShouldBe("Flyback");
        SenderNames.Free("Flyback", Bytes("Flyback", "Flyback_1")).ShouldBe("Flyback_2");
    }

    [Fact]
    public void A_long_name_is_cut_at_a_whole_character_with_room_for_a_number()
    {
        var cut = SenderNames.Fit(new string('é', 300), "Flyback");

        Encoding.UTF8.GetByteCount(cut).ShouldBeLessThanOrEqualTo(SenderNames.Slot - 16);
        cut.ShouldAllBe(c => c == 'é');
    }

    [Theory]
    [InlineData("Stage\\Left", "StageLeft")]
    [InlineData("SpoutSenderNames", "Flyback")]
    [InlineData("activesendername", "Flyback")]
    [InlineData(" \t ", "Flyback")]
    public void A_name_Windows_or_Spout_cannot_take_is_made_one_it_can(string wanted, string taken)
    {
        SenderNames.Fit(wanted, "Flyback").ShouldBe(taken);
    }

    [Fact]
    public unsafe void A_sender_s_details_take_the_280_bytes_Spout_reads()
    {
        sizeof(SharedTextureInfo).ShouldBe(280);
    }

    private static byte[][] Bytes(params string[] names) => [.. names.Select(Encoding.UTF8.GetBytes)];

    private static List<string> Text(List<byte[]> names) => [.. names.Select(Encoding.UTF8.GetString)];
}
