using System.Text.RegularExpressions;
using Flyback.Core.Graph;
using Flyback.Engine.Language.Ast;
using Flyback.Engine.Language.Ast.Expressions;
using Flyback.Engine.Language.Ast.Statements;
using Flyback.Engine.Language.Values;

namespace Flyback.Engine.Language;

/// <summary>
/// The <c>module</c> defs a pack offers, each checked as it is read: written at the top of
/// a pack, named in lower case, and every parameter with a default, as every socket has one.
/// </summary>
internal sealed partial class PackOffers(Issues issues)
{
    private readonly List<OfferedModule> offered = [];
    private readonly Dictionary<Parameter, PackSocket> sockets = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Parameter, PackChoice> choices = new(ReferenceEqualityComparer.Instance);

    /// <summary>The modules offered, in the order written; their cards are read from the source.</summary>
    public IReadOnlyList<OfferedModule> Offered => offered;

    /// <summary>The socket a module's parameter declares, or null where it is a setting or was refused.</summary>
    public PackSocket? Socket(Parameter parameter) => sockets.GetValueOrDefault(parameter);

    /// <summary>Checks a <c>module</c> where it is read; <paramref name="top"/> says it is outside every block.</summary>
    public void Offer(DefStatement module, PackHeader? pack, bool top)
    {
        if (!top)
        {
            issues.Complain(IssueCode.ModuleNotAtTop, module.Line, module.Column,
                $"'{module.Name}' is a module its pack offers, so it is written at the top of the file, outside every group, def, loop and if. Write 'def' for one used only here.");
            return;
        }

        if (pack is null)
        {
            issues.Complain(IssueCode.ModuleOutsidePack, module.Line, module.Column,
                $"'{module.Name}' is a module, which a pack offers: open the file with 'pack <id> <version>', or write 'def' for one used only here.");
            return;
        }

        if (!Name().IsMatch(module.Name))
        {
            issues.Complain(IssueCode.BadModuleName, module.Line, module.Column,
                $"'{module.Name}' is not a module's name. It is lower-case letters, digits and '_', starting with a letter, as in 'module tape_echo(...)'.");
            return;
        }

        foreach (var parameter in module.Parameters) Read(parameter);

        var takes = module.Parameters.Select(sockets.GetValueOrDefault).OfType<PackSocket>().ToList();
        var decides = module.Parameters.Select(choices.GetValueOrDefault).OfType<PackChoice>().ToList();

        if (!Named(module) || takes.Count + decides.Count < module.Parameters.Count) return;

        var settings = decides.Aggregate(1L, (ways, choice) => ways * choice.Options.Count);

        if (settings > MostSettings)
        {
            issues.Complain(IssueCode.ModuleTooManyChoices, module.Line, module.Column,
                $"'{module.Name}' can be set {settings} ways, and a module is built once for each: at most {MostSettings}. Offer fewer choices.");
            return;
        }

        offered.Add(new OfferedModule(module, takes, decides, [.. module.Named.Select(Output)]));
    }

    /// <summary>Whether every output a module names has a name of its own.</summary>
    private bool Named(DefStatement module)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var sound = true;

        foreach (var output in module.Named)
        {
            if (taken.Add(output.Name)) continue;

            issues.Complain(IssueCode.ModuleDuplicateOutput, output.Line, output.Column,
                $"'{module.Name}' already has an output called '{output.Name}'. Give each 'out' a name of its own.");
            sound = false;
        }

        return sound;
    }

    /// <summary>An output as its <c>out</c> line declares it, its range and its help read.</summary>
    private PackOutput Output(NamedOutput output)
    {
        var help = Help(output.Name, output.Help, output.Standard, SocketHelp.Outputs, output.Line, output.Column);

        if (output.Within is not { } within || PackSockets.Bounds(within, $"'{output.Name}' stays in", $"out {output.Name} = value in 0..1", issues) is not var (low, high))
            return new PackOutput(output.Name, help, Color: output.Color);

        if (low.Style != NumberStyle.Plain || high.Style != NumberStyle.Plain)
        {
            issues.Complain(IssueCode.ModuleBadRange, within.Line, within.Column,
                $"'{output.Name}' gives plain numbers, so its range is of those: out {output.Name} = value in 0..1.");
        }

        return new PackOutput(output.Name, help, (float)low.Amount, (float)high.Amount);
    }

    /// <summary>What a socket is for: the text written after it, or the standard words for its name where it asks for them.</summary>
    private string Help(string name, string written, bool standard, IReadOnlyDictionary<string, string> words, int line, int column)
    {
        if (!standard) return written;
        if (words.TryGetValue(PackSockets.Spaced(name), out var said)) return said;

        issues.Complain(IssueCode.ModuleNoStandard, line, column,
            $"'{name}' has no standard help, so say what it is for in quotes. These have: {string.Join(", ", words.Keys.Select(word => word.Replace(' ', '_')))}.");

        return "";
    }

    /// <summary>The most ways a module's choices may combine, since each is built when the pack loads.</summary>
    public const int MostSettings = 64;

    /// <summary>Reads what a parameter declares, a setting or a socket, or says what is wrong with it.</summary>
    private void Read(Parameter parameter)
    {
        if (parameter.Default is null)
        {
            issues.Complain(IssueCode.ModuleInputWithoutDefault, parameter.Line, parameter.Column,
                $"'{parameter.Name}' has no default. Every socket of a module has one, so give it a value: {parameter.Name} = 0.");
        }
        else if (parameter.Within is ListExpr list)
        {
            if (parameter.Standard)
            {
                issues.Complain(IssueCode.ModuleNoStandard, parameter.Line, parameter.Column,
                    $"'{parameter.Name}' offers choices, which have no standard help: say what it decides in quotes.");
            }

            if (PackChoices.Read(parameter, list, issues) is { } choice) choices[parameter] = choice;
        }
        else if (PackSockets.Read(parameter, issues) is { } socket)
        {
            sockets[parameter] = socket with { Help = Help(parameter.Name, parameter.Help, parameter.Standard, SocketHelp.Inputs, parameter.Line, parameter.Column) };
        }
    }

    [GeneratedRegex("^[a-z][a-z0-9_]*$")]
    private static partial Regex Name();
}
