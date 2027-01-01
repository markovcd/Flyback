using System.Xml.Linq;
using Flyback.Core.Graph;
using Flyback.Engine.Language;
using Flyback.Engine.Tutorials;
using Flyback.Plugins.Hosting;
using Flyback.Tests;
using Shouldly;
using Xunit;

namespace Flyback.Plugins.Tests.Tutorials;

/// <summary>The tutorials as shipped, checked against the in-box plugins, so a step may use a plugin's modules or open on its preset.</summary>
public class ShippedTutorialTests
{
    private static readonly PluginCatalog Loaded = ShippedPlugins.Loaded;

    public static TheoryData<string> Ids => [.. ShippedTutorials.Order];

    [Fact]
    public void Every_tutorial_file_is_in_the_order_and_every_one_in_the_order_is_a_file() =>
        ShippedTutorials.Carried.Order().ShouldBe(ShippedTutorials.Order.Order());

    [Theory]
    [MemberData(nameof(Ids))]
    public void A_tutorial_opens_on_a_shipped_preset(string id) =>
        Loaded.Presets.Select(p => p.Name).ShouldContain(ShippedTutorials.Find(id)!.From);

    /// <summary>A step's goal is a patch somebody could have built, so it meets itself.</summary>
    [Theory]
    [MemberData(nameof(Ids))]
    public void Every_goal_builds_and_meets_itself(string id)
    {
        foreach (var step in ShippedTutorials.Find(id)!.Steps.Where(s => s.Goal is not null))
        {
            var load = PatchLanguage.Build(step.Goal!, Loaded.Modules);
            load.Issues.ShouldBeEmpty($"{id}, '{step.Title}': {load.Report}");

            StepCheck.Against(load.Patch, load.Patch, Loaded.Modules).ShouldBe(StepVerdict.Met, $"{id}, '{step.Title}'");
        }
    }

    /// <summary>Nothing is checked off before it is done: each goal is unmet by the patch the step before left.</summary>
    [Theory]
    [MemberData(nameof(Ids))]
    public void No_step_is_met_by_the_one_before_it(string id)
    {
        var tutorial = ShippedTutorials.Find(id)!;
        var before = Loaded.Presets.Single(p => p.Name == tutorial.From).Build(Loaded.Modules);

        foreach (var step in tutorial.Steps.Where(s => s.Goal is not null))
        {
            StepCheck.Against(before, step.Goal!, Loaded.Modules).Done.ShouldBeFalse($"{id}, '{step.Title}'");
            before = PatchLanguage.Build(step.Goal!, Loaded.Modules).Patch;
        }
    }

    /// <summary>The plugins an editor arrives with: the ones its project lists for every build, not the ones the preset site offers.</summary>
    private static readonly HashSet<string> InTheBox =
    [
        .. XDocument.Load(Repository.Path("src", "Flyback.Editor.Desktop", "Flyback.Editor.Desktop.csproj")).Root!.Elements("ItemGroup")
            .Where(group => group.Attribute("Condition") is null)
            .Elements("PluginProject")
            .Select(plugin => $"flyback.{plugin.Attribute("FolderName")!.Value.ToLowerInvariant()}"),
        "flyback",
    ];

    [Theory]
    [MemberData(nameof(Ids))]
    public void A_tutorial_uses_only_modules_an_editor_arrives_with(string id)
    {
        foreach (var step in ShippedTutorials.Find(id)!.Steps.Where(s => s.Goal is not null))
            foreach (var node in PatchLanguage.Build(step.Goal!, Loaded.Modules).Patch.Nodes)
                InTheBox.ShouldContain(Loaded.Modules.ProviderOf(node.TypeId)!.Id, $"{id}, '{step.Title}': {node.TypeId}");
    }

    /// <summary>A module the step before did not have is one the person is told to add, by the name the canvas gives it.</summary>
    [Theory]
    [MemberData(nameof(Ids))]
    public void A_step_names_every_module_it_adds(string id)
    {
        var tutorial = ShippedTutorials.Find(id)!;
        var had = Count(Loaded.Presets.Single(p => p.Name == tutorial.From).Build(Loaded.Modules));

        foreach (var step in tutorial.Steps.Where(s => s.Goal is not null))
        {
            var now = Count(PatchLanguage.Build(step.Goal!, Loaded.Modules).Patch);

            // What is typed into the text is named by the code the step gives.
            if (!step.Text.Contains("pply it", StringComparison.Ordinal))
                foreach (var (type, count) in now.Where(n => n.Value > had.GetValueOrDefault(n.Key)))
                    $"{step.Title}. {step.Text}".ShouldContain(Loaded.Modules.Get(type)!.Name, Case.Sensitive, $"{id}, '{step.Title}' adds {count} {type}");

            // A goal says only what its step is about, so what an earlier one added is still there.
            foreach (var (type, count) in now) had[type] = Math.Max(count, had.GetValueOrDefault(type));
        }

        static Dictionary<string, int> Count(Patch patch) => patch.Nodes.GroupBy(n => n.TypeId).ToDictionary(g => g.Key, g => g.Count());
    }

    [Fact]
    public void A_tutorial_is_found_by_its_title_whatever_the_case() =>
        ShippedTutorials.Find("your FIRST patch")!.Id.ShouldBe("first-patch");
}
