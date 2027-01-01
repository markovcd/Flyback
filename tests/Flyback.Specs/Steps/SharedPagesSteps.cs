using System.Text.Json.Nodes;
using Flyback.Specs.Support;
using Reqnroll;
using Reqnroll.UnitTestProvider;
using Shouldly;

namespace Flyback.Specs.Steps;

/// <summary>The preset site's pages of shared presets, plugins and packs, as a visitor and as the admin, against an API that answers as told.</summary>
[Binding]
public sealed class SharedPagesSteps(IUnitTestRuntimeProvider runtime)
{
    private const string Api = "api/v1/";
    private const string Admin = "admin.html";

    /// <summary>What the API answers each address, as <see cref="SitePage"/> takes them.</summary>
    private readonly JsonObject answers = new() { [Api + "admin"] = SignedIn(false) };

    private SitePage? opened;

    /// <summary>What the admin page said before anything was dismissed from it.</summary>
    private string before = string.Empty;

    private SitePage Page => opened.ShouldNotBeNull("no page was opened");

    [StepArgumentTransformation("(presets?|plugins?|packs?)", Name = "shared")]
    public static SharedThing Shared(string name) => SharedThing.Of(name);

    [StepArgumentTransformation("(report|letter)", Name = "writing")]
    public static string Writing(string name) => name;

    // ---- what is on the site ----

    [Given("more {shared} are shared than fit on a page")]
    public void GivenTwoPages(SharedThing kind) => List(kind, 30, kind.Drift());

    [Given("no {shared} are shared")]
    public void GivenNone(SharedThing kind) => List(kind, 0);

    [Given("the site is slow to find the {shared} with {string}")]
    public void GivenSlow(SharedThing kind, string words) =>
        answers[$"{Api}{kind.Kind}?q={words}"] = new JsonObject { ["$late"] = Listed(1, kind.Drift()) };

    [Given("the site fails to list its {word}")]
    public void GivenNoList(string things) =>
        answers[Api + (things is "reports" or "letters" ? "admin/" : "") + things] = Answering(500);

    [Given("a {shared} is shared")]
    public void GivenShared(SharedThing kind) => Keep(kind, kind.Drift());

    [Given("an unpublished {shared} is on the site")]
    public void GivenUnpublished(SharedThing kind) => Keep(kind, kind.Drift(published: false));

    [Given("a submitted {shared} is still being read")]
    public void GivenUnread(SharedThing kind) => Keep(kind, kind.Drift("unchecked"));

    [Given("a submitted {shared} was refused because it is empty")]
    public void GivenRefused(SharedThing kind) => Keep(kind, kind.Drift("refused"));

    [Given("the site turns a {shared} away because {}")]
    public void GivenTurnedAway(SharedThing kind, string reason) =>
        answers[Sent(kind)] = reason switch
        {
            "it is empty" => Answering(400, new JsonObject { ["error"] = "It is empty." }),
            "too many were sent" => Answering(429),
            "it is too large" => Answering(413),
            "the site itself is broken" => Answering(502),
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "not a reason the site has"),
        };

    /// <summary>It waits unread at first, and a pack, which its form follows, has been read by the next look.</summary>
    [Given("the site takes a {shared}")]
    public void GivenTaken(SharedThing kind)
    {
        answers[Sent(kind)] = kind.Drift("unchecked");
        answers[Api + kind.Kind + "/drift"] = kind.Drift(published: false);
    }

    [Given("the pack is then refused because it is empty")]
    public void GivenPackRefused() => answers[Api + "packs/drift"] = SharedThing.Of("pack").Drift("refused");

    [Given("the admin is signed in")]
    public void GivenAdmin()
    {
        answers[Api + "admin"] = SignedIn(true);

        foreach (var list in (string[])["reports", "letters"])
            answers.TryAdd(Api + "admin/" + list, new JsonArray());

        answers.TryAdd(Api + "packs", Listed(0, null));

        foreach (var kind in Kinds)
        {
            answers["PATCH " + Looked(kind)] = new JsonObject();
            answers["DELETE " + Looked(kind)] = Answering(204);
        }
    }

    [Given("the admin's sign-in has just run out")]
    public void GivenAdminRunOut()
    {
        GivenAdmin();
        foreach (var kind in Kinds) answers["DELETE " + Looked(kind)] = Answering(401);
    }

    [Given("somebody sent a {writing}")]
    public void GivenWriting(string writing)
    {
        JsonObject one = writing == "report"
            ? new()
            {
                ["id"] = "w1",
                ["kind"] = "pack",
                ["subject"] = "drift",
                ["name"] = "Drift",
                ["reason"] = "stolen",
                ["details"] = "I wrote this.",
                ["submitted"] = "2026-10-01T12:00:00Z",
            }
            : new()
            {
                ["id"] = "w1",
                ["mood"] = "idea",
                ["message"] = "I wrote this.",
                ["contact"] = null,
                ["version"] = "0.15.0",
                ["platform"] = null,
                ["plugins"] = null,
                ["submitted"] = "2026-10-01T12:00:00Z",
            };

        answers[$"{Api}admin/{writing}s"] = new JsonObject { ["$then"] = new JsonArray(new JsonArray(one), new JsonArray()) };
        answers[$"DELETE {Api}admin/{writing}s/w1"] = Answering(204);
    }

    // ---- what is done there ----

    [When("someone opens the {shared} shelf")]
    public void WhenTheShelfIsOpened(SharedThing kind) => Open(kind.Shelf);

    [When("someone opens the second page of the {shared} shelf")]
    public void WhenTheSecondPageIsOpened(SharedThing kind) => Open(kind.Shelf, "?page=2");

    [When("someone opens the {shared} shelf past its last page")]
    public void WhenPastTheLast(SharedThing kind)
    {
        answers[$"{Api}{kind.Kind}?page=9"] = Listed(30, null);
        Open(kind.Shelf, "?page=9");
    }

    [When("they turn to the older ones")]
    public void WhenOlder() => Page.Press("Older");

    [When("they search it for {string}")]
    public void WhenSearched(string words) => Page.Type("search", words);

    [When("someone opens the {shared}'s page")]
    public void WhenItsPageIsOpened(SharedThing kind) => Open(Own(kind), "?id=drift");

    [When("someone opens the page of a {shared} the site never had")]
    public void WhenNoSuchPageIsOpened(SharedThing kind) => Open(Own(kind), "?id=never");

    [When("someone reports the {shared}")]
    public void WhenReported(SharedThing kind)
    {
        answers[$"POST {Api}{kind.Kind}/drift/reports"] = Answering(204);
        OpenOne(kind);
        Page.Press("Report");
        Page.Press("Send report");
    }

    [When("someone gives the {shared} a star")]
    public void WhenStarred(SharedThing kind)
    {
        var at = $"{Api}{kind.Kind}/drift/rating";
        answers[at] = new JsonObject { ["average"] = 0, ["count"] = 0, ["mine"] = null };
        answers["PUT " + at] = new JsonObject { ["average"] = 1, ["count"] = 1, ["mine"] = 1 };
        WhenItsPageIsOpened(kind);
        Page.Press("★");
    }

    [When("someone picks {} to submit as a {shared}")]
    public void WhenPicked(string file, SharedThing kind)
    {
        Open(kind.Form);

        if (file == "a picture") Page.Pick("drift.png", text: "PNG");
        else if (file == "a package over 64 MB") Page.Pick("drift.fbkp", 64 * 1048576 + 1);
        else if (file == "a pack over 1 MB") Page.Pick("drift.fbks", 1048576 + 1);
        else throw new ArgumentOutOfRangeException(nameof(file), file, "not a file there is");
    }

    [When("someone submits a {shared}")]
    public void WhenSubmitted(SharedThing kind)
    {
        Open(kind.Form);
        Page.Pick("drift" + kind.Ending, text: """{ "Nodes": [] }""");
        Page.Press("Submit");
    }

    [When("the admin opens the admin page")]
    public void WhenTheAdminPageIsOpened() => Open(Admin);

    [When("the admin publishes the {shared}")]
    public void WhenPublished(SharedThing kind) => LookAfter(kind, "Publish");

    [When("the admin unpublishes the {shared}")]
    public void WhenUnpublished(SharedThing kind) => LookAfter(kind, "Unpublish");

    [When("the admin deletes the {shared}")]
    public void WhenDeleted(SharedThing kind) => LookAfter(kind, "Delete");

    [When("the admin renames the {shared}")]
    public void WhenRenamed(SharedThing kind) => LookAfter(kind, "Rename");

    [When("the admin deletes the {shared} from its own page")]
    public void WhenDeletedFromItsPage(SharedThing kind)
    {
        WhenItsPageIsOpened(kind);
        Page.Press("Delete");
    }

    [When("the admin publishes the {shared} from its own page")]
    public void WhenPublishedFromItsPage(SharedThing kind)
    {
        WhenItsPageIsOpened(kind);
        Page.Press("Publish");
    }

    [When("the admin dismisses the {writing}")]
    public void WhenDismissed(string writing)
    {
        Open(Admin);
        before = new SitePage(runtime, Admin, answers).Read;
        Page.Press("Dismiss");
    }

    [When("someone signs in as the admin with a wrong password")]
    public void WhenSignedInWrongly()
    {
        answers[$"POST {Api}admin/session"] = Answering(401);
        Open(Admin);
        Page.Type("user", "ada");
        Page.Type("password", "guess");
        Page.Press("Sign in");
    }

    // ---- what came of it ----

    [Then("the second page of {shared} is shown")]
    public void ThenTheSecondPage(SharedThing kind)
    {
        Reads(kind.Kind)[^1].ShouldBe("?page=2");
        Page.Read.ShouldContain("Page 2 of 2");
        Cards().ShouldBe(1);
    }

    [Then("the first page of {shared} with {string} is shown")]
    public void ThenTheFirstPage(SharedThing kind, string words)
    {
        Reads(kind.Kind)[^1].ShouldBe("?q=" + words);
        Page.Read.ShouldContain("Page 1 of 2");
        Cards().ShouldBe(1);
    }

    [Then("the shelf is empty")]
    public void ThenTheShelfIsEmpty() => Cards().ShouldBe(0);

    [Then("the address opens the shelf there again")]
    public void ThenTheAddressKeepsThePlace()
    {
        var read = Page.Asked[^1];
        Page.Address.ShouldEndWith(read[read.IndexOf('?')..]);
    }

    [Then("the page says {string}")]
    public void ThenItSays(string words) => Page.Read.ShouldContain(words);

    [Then("it does not say {string}")]
    public void ThenItDoesNotSay(string words) => Page.Read.ShouldNotContain(words);

    [Then("the page is headed with its name")]
    public void ThenHeaded() => ThenHeadedWith("Drift");

    [Then("the page is headed {string}")]
    public void ThenHeadedWith(string name)
    {
        SitePage.All(Page.Body).Single(e => (string?)e["tag"] == "h1")["text"]!.GetValue<string>().ShouldBe(name);
        Page.Title.ShouldStartWith(name + " — Flyback");
    }

    [Then("it says when the {shared} was sent, its size and its downloads")]
    public void ThenItsNumbers(SharedThing kind)
    {
        var facts = SitePage.OfClass(Page[kind.One], "facts").Single();

        var said = SitePage.All(facts).Select(SitePage.Text).TakeLast(3).ToArray();

        said[0].ShouldContain("2026");
        said[1..].ShouldBe(["2.0 MB", "3 downloads"]);
    }

    [Then("the report reaches the site")]
    public void ThenReported() =>
        Page.Asked.ShouldContain(a => a.StartsWith("POST ", StringComparison.Ordinal) && a.EndsWith("""/drift/reports {"reason":"broken","details":""}""", StringComparison.Ordinal));

    [Then("the star reaches the site")]
    public void ThenStarred() =>
        Page.Asked.ShouldContain(a => a.StartsWith("PUT ", StringComparison.Ordinal) && a.EndsWith("""/drift/rating {"stars":1}""", StringComparison.Ordinal));

    [Then("the form complains {string}")]
    public void ThenComplained(string words)
    {
        SitePage.Text(Page["status"]).ShouldBe(words);
        ((string?)Page["status"]["attributes"]!["class"]).ShouldBe("status bad");
    }

    [Then("the {shared} can be sent again")]
    public void ThenSendable(SharedThing kind)
    {
        Page.Asked.ShouldContain("POST " + Api + kind.Kind);
        ((bool)Page["send"]["disabled"]!).ShouldBeFalse();
    }

    [Then("they are taken to the {shared}'s page")]
    public void ThenTakenToItsPage(SharedThing kind) => Page.Address.ShouldBe(Own(kind) + "?id=drift");

    [Then("they are taken to the {shared}'s shelf")]
    public void ThenTakenToTheShelf(SharedThing kind) => Page.Address.ShouldBe(kind.Shelf);

    [Then("it says the {shared} was received, and looks again in half a minute")]
    public void ThenWaiting(SharedThing kind)
    {
        SitePage.Text(Page[kind.One]).ShouldContain("Received. Flyback is reading it");
        Page.Waits.ShouldBe([30_000]);
    }

    [Then("it offers to submit another {shared}")]
    public void ThenAnother(SharedThing kind) =>
        SitePage.All(Page[kind.One]).Single(e => (string?)e["text"] == "Submit another")["attributes"]!["href"]!.GetValue<string>()
            .ShouldBe(kind.Form);

    [Then("the {shared} is published")]
    public void ThenPublished(SharedThing kind) => Page.Asked.ShouldContain($$"""PATCH {{Looked(kind)}} {"published":true}""");

    [Then("the {shared} is unpublished")]
    public void ThenUnpublished(SharedThing kind) => Page.Asked.ShouldContain($$"""PATCH {{Looked(kind)}} {"published":false}""");

    [Then("the {shared} is renamed")]
    public void ThenRenamed(SharedThing kind) => Page.Asked.ShouldContain($$"""PATCH {{Looked(kind)}} {"name":"Renamed"}""");

    [Then("the {shared} is deleted")]
    public void ThenDeleted(SharedThing kind) => Page.Asked.ShouldContain($"DELETE {Looked(kind)}");

    [Then("the list is read afresh")]
    public void ThenReadAfresh()
    {
        var changed = Page.Asked.ToList().FindIndex(a => a.StartsWith("PATCH ", StringComparison.Ordinal) || a.StartsWith("DELETE ", StringComparison.Ordinal));
        var kind = Page.Asked[changed].Split(' ')[1].Split('/')[^2];

        Page.Asked.Skip(changed + 1).ShouldContain(a => a.Split('?')[0] == $"GET {Api}{kind}");
    }

    [Then("its page is loaded again")]
    public void ThenLoadedAgain() => Page.Reloaded.ShouldBeTrue();

    [Then("they are told {string}")]
    public void ThenTold(string words) => Page.Alerts.ShouldBe([words]);

    [Then("the {writing} was there to read")]
    public void ThenItWasThere(string writing)
    {
        before.ShouldContain(writing == "report" ? "It is somebody else's work" : "Something I would like");
        before.ShouldContain("I wrote this.");
    }

    [Then("the {writing} is gone")]
    public void ThenItIsGone(string writing)
    {
        Page.Asked.ShouldContain($"DELETE {Api}admin/{writing}s/w1");
        Page.Read.ShouldContain($"No {writing}s");
        Page.Read.ShouldNotContain("I wrote this.");
    }

    // ---- the site ----

    private static readonly SharedThing[] Kinds = [SharedThing.Of("preset"), SharedThing.Of("plugin"), SharedThing.Of("pack")];

    private static string Own(SharedThing kind) => kind.Own ?? throw new InvalidOperationException($"A {kind.One} has no page of its own.");

    private static string Sent(SharedThing kind) => $"POST {Api}{kind.Kind}";

    /// <summary>Where the admin changes the one there is.</summary>
    private static string Looked(SharedThing kind) => $"{Api}admin/{kind.Kind}/drift";

    private static JsonObject SignedIn(bool signedIn) => new() { ["enabled"] = true, ["signedIn"] = signedIn };

    /// <summary>An answer of this status, with nothing in it unless <paramref name="body"/> is given.</summary>
    private static JsonObject Answering(int status, JsonObject? body = null) =>
        body is null ? new() { ["$status"] = status } : new() { ["$status"] = status, ["$body"] = body };

    private static JsonObject Listed(int total, JsonObject? item) => new()
    {
        ["items"] = item is null ? new JsonArray() : new JsonArray(item),
        ["total"] = total,
        ["pageSize"] = 24,
    };

    private void List(SharedThing kind, int total, JsonObject? item = null) => answers[Api + kind.Kind] = Listed(total, item);

    private void Keep(SharedThing kind, JsonObject item)
    {
        answers[$"{Api}{kind.Kind}/drift"] = item;
        List(kind, 1, item.DeepClone().AsObject());
    }

    private void Open(string page, string search = "") => opened = new SitePage(runtime, page, answers, search);

    /// <summary>Opens where a visitor sees one: its own page, or the shelf where it has none.</summary>
    private void OpenOne(SharedThing kind) => Open(kind.Own ?? kind.Shelf, kind.Own is null ? "" : "?id=drift");

    /// <summary>Presses one of the admin's buttons for the one there is, on the shelf, or on the admin page for a pack.</summary>
    private void LookAfter(SharedThing kind, string button)
    {
        Open(kind.Own is null ? Admin : kind.Shelf);
        Page.Press(button);
    }

    /// <summary>The query of every read of a shelf, in order.</summary>
    private List<string> Reads(string kind) =>
        [.. Page.Asked.Where(a => a.Split('?')[0] == $"GET {Api}{kind}").Select(a => a[$"GET {Api}{kind}".Length..])];

    private int Cards() => SitePage.OfClass(Page["shelf"], "card").Count();
}
