using System.Text.RegularExpressions;
using System.Xml.Linq;
using Flyback.Engine.Language;
using Flyback.Tests;
using Shouldly;
using Xunit;

namespace Flyback.Editor.Tests.Controls;

/// <summary>The website's highlighter colors the words the text view does, though a page cannot read its rules.</summary>
public class SiteHighlightingTests
{
    private static readonly string Site = File.ReadAllText(Path.Combine(Repository.Root, "site", "static", "assets", "highlight.js"));

    [Fact]
    public void It_colors_the_text_views_keywords()
    {
        var list = Regex.Match(Site, @"keywords = new RegExp\(\[(.*?)\]\.join", RegexOptions.Singleline).Groups[1].Value;

        Words(list).ShouldBe(Words(string.Join('\n', Rules("Keyword"))));
    }

    [Fact]
    public void Both_color_every_word_that_reads_the_clock_or_a_coordinate()
    {
        var expected = SourceWords.All.Select(source => source.Word).Order();

        Named(Rules("Domain").ShouldHaveSingleItem()).ShouldBe(expected);
        Named(Regex.Match(Site, @"""t-dom"", (.*)").Groups[1].Value).ShouldBe(expected);
    }

    [Fact]
    public void Both_and_the_language_guide_know_every_way_a_range_is_read()
    {
        var guide = File.ReadAllText(Path.Combine(Repository.Root, "docs", "language.md")).ReplaceLineEndings("\n");
        var rule = Rules("Keyword").Single(pattern => pattern.StartsWith(@"\bas", StringComparison.Ordinal));
        var way = Regex.Match(guide, @"^way +=(.*);$", RegexOptions.Multiline).Groups[1].Value;

        foreach (var (word, _, _) in PackSockets.Ways)
        {
            Regex.Match($"1..16 as {word},", rule).Value.ShouldBe($"as {word}");
            way.ShouldContain($"\"{word}\"");
            guide.ShouldContain($" as {word}");
        }
    }

    private static IReadOnlyList<string> Rules(string color) =>
        [.. XDocument.Load(Path.Combine(Repository.Root, "src", "Flyback.Editor", "Hubs", "Flyback.xshd")).Descendants()
            .Where(e => e.Name.LocalName == "Rule" && (string?)e.Attribute("color") == color)
            .Select(e => e.Value)];

    /// <summary>The words a list of patterns spells out, without their escapes.</summary>
    private static IEnumerable<string> Words(string patterns) =>
        Regex.Matches(Regex.Replace(patterns, @"\\+[a-z]", " "), "[a-z]{2,}").Select(m => m.Value).Distinct().Order();

    /// <summary>What a pattern offers between its first <c>(?:</c> and the bracket that ends it.</summary>
    private static IEnumerable<string> Named(string pattern) =>
        Regex.Match(pattern, @"\(\?:([^)]*)\)").Groups[1].Value.Split('|').Order();
}
