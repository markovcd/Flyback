using System.Text.Json.Nodes;
using Flyback.Core.Graph;
using Shouldly;

namespace Flyback.Core.Tests.Graph;

/// <summary><see cref="Feeds"/>: what feeds what, over the wires and the buses.</summary>
public class FeedsTests
{
    private readonly PatchBuilder b = new(NodeCatalog.BuiltIn);

    private NodeInstance Placed(string typeId, string? bus = null, bool off = false)
    {
        var node = b.Add(typeId, 0, 0);

        if (bus is not null) node.SetState("bus", new JsonObject { ["bus"] = bus });
        node.Off = off;

        return node;
    }

    private Feeds Feeds => new(b.Patch, NodeCatalog.BuiltIn);

    [Fact]
    public void Both_ways_run_along_the_wires_and_take_in_where_they_start()
    {
        var one = Placed("math.add");
        var two = Placed("math.add");
        var three = Placed("math.add");
        var aside = Placed("math.add");
        b.Wire(one, 0, two, 0).Wire(two, 0, three, 0).Wire(aside, 0, three, 1);

        Feeds.Upstream([two.Id]).ShouldBe([two.Id, one.Id], ignoreOrder: true);
        Feeds.Downstream([two.Id]).ShouldBe([two.Id, three.Id], ignoreOrder: true);
        Feeds.Upstream([three.Id]).Count.ShouldBe(4);
    }

    [Fact]
    public void A_bus_carries_on_from_the_send_it_is_heard_from()
    {
        var one = Placed("math.add");
        var send = Placed(BusModules.SendTypeId, "Mix");
        var receive = Placed(BusModules.ReceiveTypeId, "mix");
        var other = Placed(BusModules.ReceiveTypeId, "else");
        var two = Placed("math.add");
        b.Wire(one, 0, send, 0).Wire(receive, 0, two, 0).Wire(other, 0, two, 1);

        Feeds.Upstream([two.Id]).ShouldBe([two.Id, receive.Id, other.Id, send.Id, one.Id], ignoreOrder: true);
        Feeds.Downstream([one.Id]).ShouldBe([one.Id, send.Id, receive.Id, two.Id], ignoreOrder: true);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void A_bus_with_an_end_switched_off_carries_nothing(bool sendOff, bool receiveOff)
    {
        var send = Placed(BusModules.SendTypeId, "mix", sendOff);
        var receive = Placed(BusModules.ReceiveTypeId, "mix", receiveOff);

        Feeds.Upstream([receive.Id]).ShouldNotContain(send.Id);
    }

    [Fact]
    public void Two_sends_on_a_bus_feed_it_from_the_one_that_is_heard()
    {
        var sends = new[] { Placed(BusModules.SendTypeId, "mix"), Placed(BusModules.SendTypeId, "mix") };
        var receive = Placed(BusModules.ReceiveTypeId, "mix");

        Feeds.Upstream([receive.Id]).ShouldBe([receive.Id, sends.Min(send => send.Id)], ignoreOrder: true);
    }

    [Fact]
    public void A_module_switched_off_is_fed_only_by_the_input_it_hands_on()
    {
        var handed = Placed("math.add");
        var dropped = Placed("math.add");
        var off = Placed("math.mul", off: true);
        b.Wire(handed, 0, off, 0).Wire(dropped, 0, off, 1);

        Feeds.Upstream([off.Id]).ShouldBe([off.Id, handed.Id], ignoreOrder: true);
    }

    [Fact]
    public void A_loop_ends()
    {
        var one = Placed("math.add");
        var two = Placed("math.add");
        b.Wire(one, 0, two, 0).Wire(two, 0, one, 0);

        Feeds.Upstream([one.Id]).ShouldBe([one.Id, two.Id], ignoreOrder: true);
    }
}
