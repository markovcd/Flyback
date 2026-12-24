using System.Text.Json.Nodes;

namespace Flyback.Specs.Support;

/// <summary>What people share on the preset site: a preset, a plugin or a pack, and the pages each has.</summary>
/// <param name="One">What the site calls one.</param>
/// <param name="Shelf">The page that lists them.</param>
/// <param name="Own">The page that shows one, or null where only the shelf does.</param>
/// <param name="Form">The page that submits one.</param>
/// <param name="Ending">What its file ends with.</param>
public sealed record SharedThing(string One, string Shelf, string? Own, string Form, string Ending)
{
    private static readonly SharedThing[] All =
    [
        new("preset", "presets.html", "preset.html", "submit.html", ".fbk"),
        new("plugin", "shared-plugins.html", "plugin.html", "submit-plugin.html", ".fbkp"),
        new("pack", "shared-packs.html", null, "submit-pack.html", ".fbks"),
    ];

    /// <summary>The kind of this name, one of them or several.</summary>
    public static SharedThing Of(string name) => All.Single(t => name == t.One || name == t.Kind);

    /// <summary>What the API calls them.</summary>
    public string Kind => One + "s";

    /// <summary>One called Drift, as the site's API answers it.</summary>
    /// <param name="status"><c>checked</c>, <c>unchecked</c> or <c>refused</c>.</param>
    public JsonObject Drift(string status = "checked", bool published = true)
    {
        var drift = new JsonObject
        {
            ["id"] = "drift",
            ["fileName"] = "drift" + Ending,
            ["size"] = 2 * 1048576,
            ["submitted"] = "2026-10-01T12:00:00Z",
            ["downloads"] = 3,
            ["published"] = published && status == "checked",
            ["file"] = $"/api/v1/{Kind}/drift/file",
            ["rating"] = new JsonObject { ["average"] = 0, ["count"] = 0 },
            ["status"] = status,
            ["reason"] = status == "refused" ? "It is empty." : null,
        };

        foreach (var (name, value) in Said(status == "checked")) drift[name] = value?.DeepClone();

        return drift;
    }

    /// <summary>What it says of itself, which the site knows of a plugin or a pack once it has been read.</summary>
    private JsonObject Said(bool read) => One switch
    {
        "preset" => new()
        {
            ["name"] = "Drift",
            ["author"] = "Ada",
            ["description"] = null,
            ["tags"] = new JsonArray("slow"),
            ["media"] = new JsonObject { ["state"] = "done" },
            ["lacks"] = null,
        },
        "plugin" => new()
        {
            ["name"] = read ? "Drift" : "",
            ["assembly"] = read ? "Drift" : "",
            ["version"] = read ? "1.0.0" : "",
            ["versions"] = 1,
            ["author"] = "Ada",
            ["description"] = null,
            ["tags"] = new JsonArray("slow"),
            ["adds"] = new JsonArray("modules"),
            ["reaches"] = new JsonArray(),
            ["builds"] = new JsonArray("any"),
            ["contract"] = new JsonObject(),
            ["modules"] = new JsonArray(new JsonObject { ["id"] = "drift.sway", ["name"] = "Sway" }),
            ["sha256"] = "00",
            ["signer"] = null,
            ["preview"] = null,
        },
        _ => new()
        {
            ["pack"] = read ? "drift" : "",
            ["version"] = read ? "1.0.0" : "",
            ["versions"] = 1,
            ["sha256"] = "00",
            ["modules"] = new JsonArray(new JsonObject { ["id"] = "drift.sway", ["name"] = "Sway" }),
        },
    };
}
