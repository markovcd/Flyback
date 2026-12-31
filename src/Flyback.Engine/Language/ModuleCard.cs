using Flyback.Core.Graph;

namespace Flyback.Engine.Language;

/// <summary>
/// What the <c>///</c> lines above a pack's <c>module</c> say of it: its help, and the
/// name, category, words, glyph and sink a plugin's module would declare in C#.
/// </summary>
/// <param name="Help">Every line that is not one of the named fields, joined with spaces.</param>
/// <param name="Category">The section it is listed under, or null where the lines name none.</param>
/// <param name="Words">What else a person might call it, apart by commas.</param>
/// <param name="Glyph">The SVG path drawn on its card, or null.</param>
/// <param name="Name">What it is called where a person reads it, or null for the name it is written with.</param>
/// <param name="Only">The one of <c>sound</c> and <c>picture</c> it means something to, or null for both; anything else is a mistake.</param>
public sealed record ModuleCard(string Help, string? Category, string Words, string? Glyph, string? Name = null, string? Only = null)
{
    /// <summary>The longest <c>glyph:</c> drawn, in characters of path data.</summary>
    public const int MostGlyph = 2000;

    /// <summary>The longest <c>name:</c>, in characters.</summary>
    public const int MostName = 60;

    /// <summary>Which of the sound and the picture it means something to, or null where <c>only:</c> says neither.</summary>
    public ModuleSinks? Sinks => Only switch
    {
        null => ModuleSinks.Both,
        "sound" => ModuleSinks.Audio,
        "picture" => ModuleSinks.Video,
        _ => null,
    };

    /// <summary>What is wrong with the card of the module <paramref name="module"/> on <paramref name="line"/>, or null.</summary>
    internal LanguageIssue? Mistake(string module, int line) => this switch
    {
        { Glyph.Length: > MostGlyph and var length } => new LanguageIssue(line, 1, IssueCode.ModuleGlyphTooLong,
            $"'{module}' has a glyph of {length} characters, and it is drawn on every frame of the canvas: at most {MostGlyph}."),
        { Name.Length: > MostName and var length } => new LanguageIssue(line, 1, IssueCode.ModuleNameTooLong,
            $"'{module}' is called something {length} characters long, and a card has room for {MostName}."),
        { Sinks: null } => new LanguageIssue(line, 1, IssueCode.ModuleBadSink,
            $"'{module}' is only for '{Only}'. A module is for both, or its card says 'only: sound' or 'only: picture'."),
        _ => null,
    };

    /// <summary>
    /// The card written in the unbroken run of <c>///</c> lines straight above
    /// <paramref name="line"/>, counted from one.
    /// </summary>
    /// <remarks>
    /// A line may hold several fields apart by <c>·</c>, as in
    /// <c>/// category: Patterns · words: 3d, tunnel</c>.
    /// </remarks>
    public static ModuleCard Above(IReadOnlyList<string> lines, int line)
    {
        var first = line - 1;

        while (first > 0 && lines[first - 1].TrimStart().StartsWith("///", StringComparison.Ordinal)) first--;

        var help = new List<string>();
        var fields = Fields.ToDictionary(field => field, _ => (string?)null, StringComparer.Ordinal);

        foreach (var written in lines.Skip(first).Take(line - 1 - first))
        {
            var text = written.TrimStart()[3..].Trim();
            var parts = text.Split('·', StringSplitOptions.TrimEntries).Select(Field).ToList();

            if (parts.All(part => part is not null)) foreach (var (field, value) in parts.OfType<(string, string)>()) fields[field] = value;
            else if (text.Length > 0) help.Add(text);
        }

        return new ModuleCard(string.Join(' ', help), fields["category"], fields["words"] ?? "", fields["glyph"], fields["name"], fields["only"]);
    }

    /// <summary>The fields a line may name.</summary>
    private static readonly string[] Fields = ["name", "category", "words", "glyph", "only"];

    /// <summary>A part of a line as the field it names and its value, or null, so a sentence with a colon in it stays help.</summary>
    private static (string Field, string Value)? Field(string part) =>
        part.IndexOf(':') is > 0 and var colon && part[..colon].Trim() is var field && Fields.Contains(field)
            ? (field, part[(colon + 1)..].Trim())
            : null;
}
