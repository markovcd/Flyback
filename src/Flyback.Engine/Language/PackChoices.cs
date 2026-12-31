using System.Globalization;
using Flyback.Engine.Language.Ast;
using Flyback.Engine.Language.Ast.Expressions;

namespace Flyback.Engine.Language;

/// <summary>A module's parameter with a list after <c>in</c>, read as the setting it declares.</summary>
internal static class PackChoices
{
    /// <summary>The most choices one setting offers.</summary>
    private const int Most = 32;

    /// <summary>The setting <paramref name="parameter"/>, which has a default and offers <paramref name="choices"/>, declares; null where it declares none, said as an issue.</summary>
    public static PackChoice? Read(Parameter parameter, ListExpr choices, Issues issues)
    {
        var (name, fallback) = (parameter.Name, parameter.Default!);
        var said = issues.Count;
        var options = choices.Items.Select(item => Option(item, issues)).OfType<(string Value, bool Text)>().ToList();
        var start = Option(fallback, issues);

        // What is wrong with a sum is said where it is worked out.
        if (issues.Count > said) return null;

        if (options.Count != choices.Items.Count || options.Count is < 2 or > Most || options.Any(o => string.IsNullOrWhiteSpace(o.Value))
            || options.Distinct().Count() != options.Count || options.DistinctBy(o => o.Text).Count() > 1)
        {
            issues.Complain(IssueCode.ModuleBadChoices, choices.Line, choices.Column,
                $"'{name}' offers 2 to {Most} different choices, all numbers or all texts with something in them: {name} = 16 in [16, 32, 64].");
            return null;
        }

        if (start is not { } chosen || !options.Contains(chosen))
        {
            issues.Complain(IssueCode.ModuleDefaultOutsideRange, fallback.Line, fallback.Column,
                $"'{name}' starts at one of its choices: {string.Join(", ", options.Select(o => o.Text ? $"\"{o.Value}\"" : o.Value))}.");
            return null;
        }

        return new PackChoice(name, [.. options.Select(o => o.Value)], chosen.Value, options[0].Text, parameter.Help);
    }

    /// <summary>One choice as written: a text without its quotes, or a number in the invariant form.</summary>
    private static (string Value, bool Text)? Option(Expr expr, Issues issues) => expr switch
    {
        TextExpr text => (text.Value, true),
        _ when PackSockets.Number(expr, issues) is { } number => (number.Amount.ToString(CultureInfo.InvariantCulture), false),
        _ => null,
    };
}
