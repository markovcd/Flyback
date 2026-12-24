using Flyback.Engine.Language;
using Flyback.Engine.Mix;
using Shouldly;
using Xunit;
using static Flyback.Plugins.Tests.Mastering.MasteringBench;

namespace Flyback.Plugins.Tests.Mastering;

/// <summary>The mix check finds the Limiter wherever it stands on the way to the Output.</summary>
public class MasterChainTests
{
    [Theory]
    [InlineData("limiter(left: tone).left |> out.left")]
    [InlineData("limiter(left: tone).left |> send(bus: \"master\")\nreceive(bus: \"master\") |> out.left")]
    [InlineData("tone |> send(bus: \"mix\")\nlimiter(left: receive(bus: \"mix\")).left |> send(bus: \"master\")\nreceive(bus: \"master\") |> out.left")]
    public void A_limiter_on_the_way_is_a_master_chain(string chain) =>
        Findings(chain).ShouldNotContain(MixProblem.NoMasterChain);

    [Theory]
    [InlineData("tone |> out.left")]
    [InlineData("limiter(left: tone).left |> send(bus: \"elsewhere\")\ntone |> out.left")]
    [InlineData("let held = limiter(left: tone)\nlet faded = mul(tone, held.left)\noff faded\nfaded |> out.left")]
    public void One_that_is_not_heard_is_none(string chain) =>
        Findings(chain).ShouldContain(MixProblem.NoMasterChain);

    private static IEnumerable<MixProblem> Findings(string chain)
    {
        var load = PatchLanguage.Build($"let tone = sine(freq: 220, amp: 0.3)\n{chain}\nout.volume = 1", Catalog);

        load.Issues.ShouldBeEmpty(load.Report);

        return MixCheck.Take(load.Patch, new MixOptions(1d), Catalog).Findings.Select(finding => finding.Problem);
    }
}
