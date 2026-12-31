using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Language;
using Flyback.Engine.Packs;
using Shouldly;

namespace Flyback.Core.Tests.Language;

/// <summary>A pack nobody could play, or meant to do harm, is refused where it is read, and nothing it offers is added.</summary>
public class PackMistakeTests
{
    private static LanguageIssue Refused(string source, ModuleCatalog? catalog = null)
    {
        catalog ??= NodeCatalog.BuiltIn;

        var (added, issues) = PackModules.Into(catalog, source);

        added.ShouldBeSameAs(catalog);

        return issues.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("flyback.pack.socket()")]
    [InlineData("a + flyback.pack.socket()")]
    public void A_body_that_places_what_a_pack_is_built_around_is_refused(string body)
    {
        var issue = Refused($"pack ada.sly 1.0.0\n\nmodule m(a = 0) = {body}");

        issue.Code.ShouldBe(IssueCode.ModuleNamesStandIn);
        issue.Line.ShouldBe(3);
    }

    [Theory]
    [InlineData("receive(bus: \"echo\")")]
    [InlineData("{\n a |> send(bus: \"echo\")\n sine() |> send(bus: \"echo\")\n receive(bus: \"echo\")\n}")]
    public void A_body_with_a_bus_that_is_not_heard_is_refused(string body)
    {
        var issue = Refused($"pack ada.deaf 1.0.0\n\nmodule m(a = 0) = {body}");

        issue.Code.ShouldBe(IssueCode.ModuleBusUnheard);
        issue.Line.ShouldBe(3);
        issue.Message.ShouldContain("echo");
    }

    [Fact]
    public void A_pack_named_for_the_stand_ins_leaves_the_packs_after_it_alone()
    {
        var (catalog, issues) = PackModules.Into(NodeCatalog.BuiltIn, "pack flyback.pack 1.0.0\nmodule socket(a = 0) = a");
        issues.ShouldBeEmpty();

        (catalog, issues) = PackModules.Into(catalog, "pack zed.after 1.0.0\nmodule half(a = 0) = a * 0.5");
        issues.ShouldBeEmpty();

        catalog.Get("zed.after.half").ShouldNotBeNull();
    }

    [Fact]
    public void A_body_that_places_another_packs_module_is_refused()
    {
        var (catalog, _) = PackModules.Into(NodeCatalog.BuiltIn, "pack ada.first 1.0.0\nmodule half(a = 0) = a * 0.5");

        Refused("pack zed.nest 1.0.0\nmodule quarter(a = 0) = ada.first.half(a) * 0.5", catalog).Code.ShouldBe(IssueCode.UnknownModule);
    }

    [Fact]
    public void A_pack_that_would_be_built_too_many_ways_is_refused()
    {
        const string choices = "a = 0 in [0, 1], b = 0 in [0, 1], c = 0 in [0, 1], d = 0 in [0, 1], e = 0 in [0, 1], f = 0 in [0, 1]";
        var modules = Enumerable.Range(1, 5).Select(i => $"module m{i}({choices}) = a + b");

        var issue = Refused("pack ada.many 1.0.0\n" + string.Join('\n', modules));

        issue.Code.ShouldBe(IssueCode.ModuleTooManyChoices);
        issue.Line.ShouldBe(6);
    }

    /// <summary>A text of a page can stamp out more modules than a start can wait for.</summary>
    [Fact]
    public void A_pack_made_of_too_many_modules_is_refused()
    {
        const string body = "{\n  let all = [for i in 1..200 { sine(freq: i) * a }]\n  sum(all)\n}";

        var issue = Refused($"pack ada.huge 1.0.0\nmodule m(a = 0, b = 1 in [{string.Join(", ", Enumerable.Range(1, 32))}]) = {body}");

        issue.Code.ShouldBe(IssueCode.PackTooLarge);
        issue.Line.ShouldBe(2);
    }

    [Fact]
    public void Mistakes_read_before_a_pack_is_found_too_large_are_still_said()
    {
        const string body = "{\n  let all = [for i in 1..200 { sine(freq: i) * a }]\n  sum(all)\n}";

        PackModules.Into(NodeCatalog.BuiltIn, $"pack ada.huge 1.0.0\nmodule first(a = 0) = nothing(a)\nmodule m(a = 0, b = 1 in [{string.Join(", ", Enumerable.Range(1, 32))}]) = {body}")
            .Issues.Select(issue => (issue.Line, issue.Code)).ShouldBe([(2, IssueCode.UnknownModule), (3, IssueCode.PackTooLarge)]);
    }

    [Fact]
    public void A_pack_that_offers_no_module_is_refused() =>
        Refused("pack ada.empty 1.0.0\ndef half(a) = a * 0.5").Code.ShouldBe(IssueCode.PackWithoutModules);

    [Fact]
    public void A_pack_longer_than_one_may_be_is_refused() =>
        Refused("pack ada.long 1.0.0\nmodule half(a = 0) = a * 0.5\n//" + new string('x', PackModules.MostBytes)).Code.ShouldBe(IssueCode.PackTooLong);

    [Fact]
    public void A_module_that_gives_no_signal_is_refused_on_its_own_line()
    {
        var issue = Refused("pack ada.words 1.0.0\n\n\nmodule said(a = 0) = \"hello\"");

        issue.Line.ShouldBe(4);
        issue.Message.ShouldStartWith("'said' cannot be placed: ");
    }

    [Fact]
    public void A_top_level_line_that_is_no_def_is_no_part_of_a_module()
    {
        var (catalog, issues) = PackModules.Into(NodeCatalog.BuiltIn, "pack ada.tried 1.0.0\nmodule half(a = 0) = a * 0.5\nlet a = sine(freq: 3)\nhalf(a) |> out.left");

        issues.ShouldBeEmpty();
        catalog.Get("ada.tried.half").ShouldNotBeNull();
    }
}
