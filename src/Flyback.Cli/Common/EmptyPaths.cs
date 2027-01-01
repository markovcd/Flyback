using System.CommandLine;
using System.CommandLine.Parsing;

namespace Flyback.Cli.Common;

/// <summary>
/// Refuses an empty path wherever a command takes one, in the shell's own words: what a
/// script passes when the variable holding the path was never set.
/// </summary>
internal static class EmptyPaths
{
    /// <summary>Has every file and folder that <paramref name="command"/> or one under it takes refused when it is empty.</summary>
    public static void Refuse(Command command)
    {
        foreach (var argument in command.Arguments.Where(argument => TakesPath(argument.ValueType)))
            argument.Validators.Add(result => Check(result, argument.Name));

        foreach (var option in command.Options.Where(option => TakesPath(option.ValueType)))
            option.Validators.Add(result => Check(result, option.Name));

        foreach (var child in command.Subcommands) Refuse(child);
    }

    private static bool TakesPath(Type type) =>
        typeof(FileSystemInfo).IsAssignableFrom(type.IsArray ? type.GetElementType() : type);

    private static void Check(SymbolResult result, string name)
    {
        if (result.Tokens.Any(token => token.Value.Length == 0)) result.AddError($"{name} is an empty path.");
    }
}
