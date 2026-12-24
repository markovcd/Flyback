using System.Text.Json.Nodes;
using Reqnroll.UnitTestProvider;
using Shouldly;

namespace Flyback.Specs.Support;

/// <summary>
/// One visit to a page of the preset site: the page Hugo built, its scripts run under Node on a stand-in document by
/// <c>site-page.mjs</c>, with the API's answers given here. It is made when something is first asked of it.
/// </summary>
/// <param name="page">The page's file, such as <c>presets.html</c>.</param>
/// <param name="answers">Each address the page asks, to its answer, as <c>site-page.mjs</c> reads them.</param>
/// <param name="search">The query the page is opened with.</param>
internal sealed class SitePage(IUnitTestRuntimeProvider runtime, string page, JsonObject answers, string search = "")
{
    private readonly JsonArray acts = [];

    private JsonObject? came;

    /// <summary>The whole page as it ended up.</summary>
    public JsonObject Body => Came["body"]!.AsObject();

    /// <summary>The element of this id.</summary>
    public JsonObject this[string id] =>
        All(Body).FirstOrDefault(e => (string?)e["attributes"]!["id"] == id).ShouldNotBeNull($"{page} has no #{id}.");

    /// <summary>Every request the page made, as <c>PATCH api/v1/admin/packs/p1 {"published":true}</c>, in order.</summary>
    public IReadOnlyList<string> Asked =>
        [.. Came["asked"]!.AsArray().Select(a => $"{a!["method"]} {a["address"]} {a["body"]?.ToJsonString()}".TrimEnd())];

    /// <summary>What the page put up in a message box, in order.</summary>
    public IReadOnlyList<string> Alerts => [.. Came["alerts"]!.AsArray().Select(a => (string)a!)];

    /// <summary>The waits of a second or more the page began, in milliseconds.</summary>
    public IReadOnlyList<int> Waits => [.. Came["waits"]!.AsArray().Select(a => (int)a!)];

    /// <summary>Where the visitor ended up, as a relative address.</summary>
    public string Address => (string)Came["address"]!;

    /// <summary>Whether the page loaded itself again.</summary>
    public bool Reloaded => (bool)Came["reloaded"]!;

    /// <summary>The page's title.</summary>
    public string Title => (string)Came["title"]!;

    /// <summary>Everything the visitor can read on it: nothing hidden, nor under what is.</summary>
    public string Read => string.Join('\n', Shown(Body).Select(e => ((string)e["text"]!).Trim()).Where(text => text.Length > 0));

    /// <summary>Presses the button of these words.</summary>
    public void Press(string words) => Do(new JsonObject { ["press"] = words });

    /// <summary>Types into the element of this id.</summary>
    public void Type(string id, string text) => Do(new JsonObject { ["type"] = id, ["value"] = text });

    /// <summary>Picks a file in the page's file box.</summary>
    public void Pick(string name, long size = 1024, string text = "") =>
        Do(new JsonObject { ["pick"] = new JsonObject { ["name"] = name, ["size"] = size, ["text"] = text } });

    private void Do(JsonObject act)
    {
        came.ShouldBeNull("the visit was over when it was asked for more");
        acts.Add(act);
    }

    private JsonObject Came => came ??= Visit();

    private JsonObject Visit()
    {
        BuiltSite.Need(runtime);
        var folder = Directory.CreateTempSubdirectory("flyback-site-page");

        try
        {
            var file = Path.Combine(folder.FullName, "visit.json");
            File.WriteAllText(file, new JsonObject { ["search"] = search, ["answers"] = answers.DeepClone(), ["acts"] = acts.DeepClone() }.ToJsonString());

            var (exit, printed, said) = NodeScript.Run(
                runtime,
                "a page of the preset site",
                Path.Combine(AppContext.BaseDirectory, "Support", "site-page.mjs"),
                [BuiltSite.Root, page, file],
                folder.FullName,
                TimeSpan.FromSeconds(30));

            exit.ShouldBe(0, said);

            return JsonNode.Parse(printed)!.AsObject();
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>Every element under <paramref name="element"/>, itself first.</summary>
    public static IEnumerable<JsonObject> All(JsonNode? element) => Under(element, _ => true);

    private static IEnumerable<JsonObject> Shown(JsonNode? element) => Under(element, e => !(bool)e["hidden"]!);

    private static IEnumerable<JsonObject> Under(JsonNode? element, Func<JsonObject, bool> into)
    {
        if (element is not JsonObject e || !into(e)) yield break;

        yield return e;

        foreach (var child in e["children"]!.AsArray())
            foreach (var below in Under(child, into))
                yield return below;
    }

    /// <summary>The text of <paramref name="element"/> and everything under it.</summary>
    public static string Text(JsonNode? element) => string.Concat(All(element).Select(e => (string?)e["text"]));

    /// <summary>The elements a visitor sees under <paramref name="element"/> of class <paramref name="name"/>.</summary>
    public static IEnumerable<JsonObject> OfClass(JsonNode? element, string name) =>
        Shown(element).Where(e => ((string?)e["attributes"]!["class"] ?? "").Split(' ').Contains(name));
}
