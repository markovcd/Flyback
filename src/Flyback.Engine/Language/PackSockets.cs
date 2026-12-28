using Flyback.Core.Graph;
using Flyback.Engine.Language.Ast;
using Flyback.Engine.Language.Ast.Expressions;

namespace Flyback.Engine.Language;

/// <summary>
/// A module's parameter read as the socket it declares. What its default is written as says
/// what the socket is: a number, a note, a length of time, the clock, a coordinate or a color.
/// </summary>
internal static class PackSockets
{
    /// <summary>The default of a socket that takes a color and rests on none.</summary>
    private const string ColorWord = "color";

    /// <summary>Whether a default says the socket takes a color.</summary>
    public static bool IsColor(Expr? fallback) => fallback is NameExpr { Name: ColorWord, Port: null };

    /// <summary>
    /// Whether a parameter is named for the source it rests on, <c>x = x</c>. Inside the module
    /// the word is then the socket, which reads what the word does until it is wired.
    /// </summary>
    public static bool IsItsOwnSource(Parameter parameter) =>
        parameter.Default is NameExpr { Port: null } word && word.Name == parameter.Name && SourceWords.Of(word.Name) is not null;

    /// <summary>The socket <paramref name="parameter"/>, which has a default and offers no choices, declares; null where it declares none, said as an issue.</summary>
    public static PackSocket? Read(Parameter parameter, Issues issues)
    {
        var (name, fallback) = (parameter.Name, parameter.Default!);

        if (IsColor(fallback)) return Unranged(new PackSocket(name, 0f, Help: parameter.Help) { Color = true });

        if (fallback is NameExpr { Port: null } word && SourceWords.Of(word.Name) is { } source)
            return Unranged(new PackSocket(name, 0f, Help: parameter.Help) { Rests = source });

        if (Number(fallback) is not { } value)
        {
            return Refuse(IssueCode.ModuleDefaultNotANumber, fallback,
                $"'{name}' is a socket, so its default is a number or arithmetic on numbers, a note, a length of time, 'color', or what it reads with no wire: t, x, y, radius, angle or aspect. "
                + $"A text is one of a setting's choices: {name} = \"a\" in [\"a\", \"b\"].");
        }

        var range = parameter.Within as RangeExpr;
        var bounds = (Low: Number(range?.Low), High: Number(range?.High));

        if (range is not null && (bounds.Low is null || bounds.High is null || bounds.Low.Amount >= bounds.High.Amount))
            return Refuse(IssueCode.ModuleBadRange, range, $"'{name}' turns through a range of two numbers, the lower first: {name} = 0 in 0..1.");

        var written = new[] { value, bounds.Low, bounds.High }.OfType<NumberWritten>().ToList();
        var timed = written.Count(n => n.Style == NumberStyle.Duration);
        var noted = written.Any(n => n.Style == NumberStyle.Note);

        if (timed > 0 && timed < written.Count)
        {
            return Refuse(IssueCode.ModuleMixedRange, range!,
                $"'{name}' is a length of time in one place and a number in another. Write all three as times: {name} = 100ms in 1ms..3s.");
        }

        if (parameter.Whole && (noted || timed > 0 || written.Any(n => n.Amount != Math.Floor(n.Amount))))
            return Refuse(IssueCode.ModuleNotWhole, fallback, $"'{name}' turns through whole numbers, so it rests on one and its range ends on them: {name} = 4 in 1..16 as whole.");

        var display = timed > 0 ? PortDisplay.Duration : noted ? PortDisplay.Note : parameter.Whole ? PortDisplay.Integer : PortDisplay.Number;

        // A note and a time turn as far as a built-in module's do where no range is written.
        PortSpec? usual = range is not null ? null : display switch
        {
            PortDisplay.Note => Sockets.Pitched(name, 0f),
            PortDisplay.Duration => Sockets.Seconds(name, 0f),
            _ => null,
        };
        var socket = new PackSocket(name, (float)value.Amount, (float?)bounds.Low?.Amount ?? usual?.Min, (float?)bounds.High?.Amount ?? usual?.Max, parameter.Help) { Display = display };

        if (socket is { Min: { } min, Max: { } max } && (socket.Default < min || socket.Default > max))
        {
            var shown = new PortSpec(name, Display: display);

            return Refuse(IssueCode.ModuleDefaultOutsideRange, fallback,
                $"'{name}' rests at {shown.Format(socket.Default)}, outside the {shown.Format(min)} to {shown.Format(max)} it turns through.");
        }

        return socket;

        PackSocket? Unranged(PackSocket unranged) => parameter.Within is { } within
            ? Refuse(IssueCode.ModuleBadRange, within, $"'{name}' has no number to turn, so it has no range: write {name} = {((NameExpr)fallback).Name}.")
            : unranged;

        PackSocket? Refuse(string code, Expr where, string message)
        {
            issues.Complain(code, where.Line, where.Column, message);
            return null;
        }
    }

    /// <summary>What a number is worth and how it was written, or null where it is not one. Only plain numbers take arithmetic, as everywhere in the text.</summary>
    internal static NumberWritten? Number(Expr? expr) => expr switch
    {
        NumberExpr number => new(number.Value, number.Style),
        NegateExpr { Value: var inner } when Number(inner) is { Style: NumberStyle.Plain } number => number with { Amount = -number.Amount },
        BinaryExpr { Operator: var op, Left: var left, Right: var right }
            when Number(left) is { Style: NumberStyle.Plain, Amount: var a } && Number(right) is { Style: NumberStyle.Plain, Amount: var b } => op switch
            {
                TokenKind.Plus => new(a + b, NumberStyle.Plain),
                TokenKind.Minus => new(a - b, NumberStyle.Plain),
                TokenKind.Star => new(a * b, NumberStyle.Plain),
                TokenKind.Slash when b != 0 => new(a / b, NumberStyle.Plain),
                _ => null,
            },
        _ => null,
    };
}
