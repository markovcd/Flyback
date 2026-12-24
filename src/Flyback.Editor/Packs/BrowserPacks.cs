using System.Text;
using System.Text.Json;
using Flyback.Core;
using Flyback.Editor.Shell;
using Flyback.Plugins.Hosting;

namespace Flyback.Editor.Packs;

/// <summary>
/// The packs a page keeps between visits. A page's packs folder lives in memory, so each
/// pack file is copied into the browser's storage too, and back into the folder at the next visit.
/// </summary>
internal sealed class BrowserPacks(IBrowserStore browser, EditorHost host)
{
    /// <summary>The browser storage section the pack files are kept in, by file name.</summary>
    public const string Section = "packs";

    /// <summary>Writes the pack files this browser keeps into <paramref name="folder"/>.</summary>
    public static void Restore(IBrowserStore browser, string folder)
    {
        Directory.CreateDirectory(folder);

        foreach (var (name, text) in Read(browser.Read(Section)))
        {
            try
            {
                WholeFile.Write(Path.Combine(folder, name), text);
            }
            catch (IOException)
            {
            }
        }
    }

    /// <summary>
    /// Copies every pack file in <paramref name="folder"/> into the browser's storage. Outside a
    /// page the folder outlasts the run already.
    /// </summary>
    /// <returns>Whether the browser kept them.</returns>
    public bool Keep(string folder)
    {
        if (!host.InPage) return true;

        var buffer = new MemoryStream();

        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();

            IEnumerable<string> files = Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*" + InstalledPacks.Extension) : [];

            foreach (var file in files.Order(StringComparer.Ordinal))
                json.WriteString(Path.GetFileName(file), File.ReadAllText(file));

            json.WriteEndObject();
        }

        var written = Encoding.UTF8.GetString(buffer.ToArray());
        browser.Write(Section, written);

        return browser.Read(Section) == written;
    }

    /// <summary>The kept pack files, skipping any name that is not a plain pack file name.</summary>
    private static List<(string Name, string Text)> Read(string? json)
    {
        if (json is null) return [];

        try
        {
            using var document = JsonDocument.Parse(json);

            if (document.RootElement.ValueKind != JsonValueKind.Object) return [];

            return
            [
                .. document.RootElement.EnumerateObject()
                    .Where(entry => entry.Value.ValueKind == JsonValueKind.String && IsPackName(entry.Name))
                    .Take(InstalledPacks.MostPacks)
                    .Select(entry => (entry.Name, entry.Value.GetString()!)),
            ];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static bool IsPackName(string name) =>
        name.EndsWith(InstalledPacks.Extension, StringComparison.Ordinal)
        && !name.StartsWith('.')
        && name.Length < 200
        && name.IndexOfAny(['/', '\\', ':', '\0']) < 0
        && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
}
