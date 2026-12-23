using System.CommandLine;
using System.Text.Json;
using Flyback.Assist.Decide;
using Flyback.Assist.Keys;
using Flyback.Cli.Common;
using Flyback.Cli.Models;
using Flyback.Core;
using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Language;
using Flyback.Engine.Packs;
using PluginRegistry = Flyback.Cli.Plugins;

namespace Flyback.Cli.Commands;

/// <summary>
/// Compiles a patch for both sinks and says what is wrong with it.
/// </summary>
/// <remarks>
/// The command that makes a patch a thing continuous integration can have an opinion
/// about, which is why the exit code carries the answer and the text is only for
/// people. Both sinks, because each walks back from its own socket: a patch built for
/// the ear can be broken in ways the picture's compilation never visits.
/// </remarks>
internal static class CheckCommand
{
    public static Command Build(PluginRegistry plugins, Option<bool> json)
    {
        var given = new PatchInput("check");

        var strict = new Option<bool>("--strict")
        {
            Description = "Fail on warnings as well as on errors.",
        };

        var triage = new Option<bool>("--triage")
        {
            Description = "Put the complaints likeliest to be why the patch is silent or dark first, as the decision model the settings choose judges.",
        };

        var settings = DecisionSettingsOption.Create();

        var command = new Command("check", "Compile a patch and report what is wrong with it.")
        {
            given.Patch, given.Preset, given.Presets, json, strict, triage, settings,
        };

        command.SetAction(result =>
        {
            var error = result.InvocationConfiguration.Error;

            plugins.Ready();

            if (given.Listed(result, plugins, result.GetValue(json))) return Exit.Ok;

            if (!given.Chosen(result, out var file, out var named)) return Exit.Failed;

            if (file is null)
            {
                return ShippedPresets.Open(plugins.Catalog, named!, error) is not { } shipped
                    ? Exit.Failed
                    : Run(
                        shipped.Opened.Patch,
                        shipped.Name,
                        result.GetValue(json),
                        result.InvocationConfiguration.Output,
                        error,
                        shipped.Opened.Samples,
                        shipped.Opened.Pictures,
                        result.GetValue(strict),
                        rank: result.GetValue(triage) ? Ranked(plugins, error, result.GetValue(settings)) : null);
            }

            var read = Patches.Sourced(file) && file.Exists ? PatchLanguage.Build(File.ReadAllText(file.FullName)) : null;

            // Text that does not read is a patch with something wrong with it, not
            // a file that could not be looked at, so it answers the way a compile
            // error does.
            if (read is { Ok: false } unread)
            {
                return Unread(
                    unread.Issues,
                    file.Name,
                    result.GetValue(json),
                    result.InvocationConfiguration.Output,
                    result.InvocationConfiguration.Error);
            }

            // A pack offers modules rather than playing, so it is checked as installing it does.
            if (read is { Pack: not null })
            {
                var (_, wrong) = PackModules.Into(plugins.Catalog.Plain, File.ReadAllText(file.FullName));

                return wrong.Count > 0
                    ? Unread(wrong, file.Name, result.GetValue(json), result.InvocationConfiguration.Output, error)
                    : Say(file.Name, [.. read.Issues.Select(Complained)], result.GetValue(json), result.InvocationConfiguration.Output, result.GetValue(strict));
            }

            return Patches.Open(file, result.InvocationConfiguration.Error) is not { } opened
                ? Exit.Failed
                : Run(
                    opened.Patch,
                    file.Name,
                    result.GetValue(json),
                    result.InvocationConfiguration.Output,
                    result.InvocationConfiguration.Error,
                    opened.Samples,
                    opened.Pictures,
                    result.GetValue(strict),
                    read?.Issues,
                    result.GetValue(triage) ? Ranked(plugins, result.InvocationConfiguration.Error, result.GetValue(settings)) : null);
        });

        return command;
    }

    /// <summary>What the decision model the settings choose makes of a patch's complaints, as <c>--triage</c> asks.</summary>
    private static Func<IReadOnlyList<Complaint>, IReadOnlyList<double>?> Ranked(PluginRegistry plugins, TextWriter error, string? settingsPath) =>
        complaints =>
        {
            var decisions = new Decisions(
                plugins.DecisionModels.All,
                DecisionSettings.Load(settingsPath),
                new Credentials(plugins.SecretStores.Preferred),
                new ModelStore(ModelStore.DefaultRoot));

            var likely = Rank(decisions, complaints);

            if (likely is null) error.WriteLine($"Not put in order: {decisions.Problem}");

            return likely;
        };

    /// <summary>Each complaint's likelihood, or null where there is nothing to order or nothing answered.</summary>
    internal static IReadOnlyList<double>? Rank(Decisions decisions, IReadOnlyList<Complaint> complaints) =>
        new IssueTriage(decisions)
            .Likelihoods([.. complaints.Select(c => c.Module is null ? c.Message : $"{c.Module}: {c.Message}")], CancellationToken.None)
            .GetAwaiter()
            .GetResult();

    /// <param name="rank">Each complaint's likelihood, which puts the likeliest first; null leaves them in the compiler's order.</param>
    public static int Run(
        Patch patch,
        string name,
        bool json,
        TextWriter output,
        TextWriter error,
        ISampleLibrary? samples = null,
        IImageLibrary? pictures = null,
        bool strict = false,
        IReadOnlyList<LanguageIssue>? read = null,
        Func<IReadOnlyList<Complaint>, IReadOnlyList<double>?>? rank = null)
    {
        var video = patch.CompileForVideo(samples: samples, pictures: pictures);
        var audio = patch.CompileForAudio(samples: samples);

        // Deduplicated across the two, the way the window's status line does it:
        // a module both sinks reach complains once about the same thing, and
        // hearing it twice would say something untrue about how many there are.
        var complaints = (read ?? [])
            .Select(Complained)
            .Concat(video.Issues
                .Concat(audio.Issues)
                .DistinctBy(i => (i.NodeId, i.Message))
                .Select(i => new Complaint(
                    i.Severity == IssueSeverity.Error ? "error" : "warning",
                    NameOf(patch, i.NodeId),
                    i.Message)))
            .ToArray();

        if (complaints.Length > 1 && rank?.Invoke(complaints) is { } likely)
            complaints = [.. IssueTriage.Ordered([.. complaints.Select((c, i) => c with { Likely = Math.Round(likely[i], 2) })], likely)];

        return Say(name, complaints, json, output, strict);
    }

    /// <summary>Writes what was found, as prose or as JSON, and answers with the exit code it comes to.</summary>
    private static int Say(string name, Complaint[] complaints, bool json, TextWriter output, bool strict)
    {
        var errors = complaints.Count(c => c.Severity == "error");

        if (json)
        {
            output.WriteLine(JsonSerializer.Serialize(
                new { patch = name, plugins = Loaded(NodeCatalog.Current), packs = Packed(NodeCatalog.Current), errors, warnings = complaints.Length - errors, issues = complaints },
                Writing.Json));
        }
        else
        {
            Write(name, complaints, errors, output);
            output.WriteLine(Loading(NodeCatalog.Current));
        }

        // Warnings are things worth saying about a patch somebody meant, so only
        // an error is a patch that does not mean what it says — unless a build has
        // decided otherwise, which is what --strict is.
        return errors > 0 || (strict && complaints.Length > 0) ? Exit.Problems : Exit.Ok;
    }

    /// <summary>Says what is wrong with a text patch that does not build.</summary>
    public static int Unread(
        IReadOnlyList<LanguageIssue> issues,
        string name,
        bool json,
        TextWriter output,
        TextWriter error)
    {
        if (json)
        {
            var complaints = issues.Select(Complained).ToArray();
            var errors = complaints.Count(c => c.Severity == "error");

            output.WriteLine(JsonSerializer.Serialize(
                new { patch = name, plugins = Loaded(NodeCatalog.Current), packs = Packed(NodeCatalog.Current), errors, warnings = complaints.Length - errors, issues = complaints },
                Writing.Json));
        }
        else
        {
            error.WriteLine($"{GlobalConstants.ApplicationName}: {name}: this patch does not read.");

            foreach (var issue in issues) error.WriteLine($"    {name}:{issue}");

            error.WriteLine(Loading(NodeCatalog.Current));
        }

        return Exit.Problems;
    }

    /// <summary>The plugins this run had loaded, which decide what a module's short name means.</summary>
    internal static string[] Loaded(ModuleCatalog modules) => [.. modules.Providers
        .Where(p => p != NodeCatalog.BuiltInProvider)
        .Select(p => p.Id)
        .Except(Packed(modules))
        .Order(StringComparer.Ordinal)];

    /// <summary>The module packs this run had, installed or brought by a bundle.</summary>
    internal static string[] Packed(ModuleCatalog modules) => [.. modules.All
        .Select(PackModules.SourceOf)
        .OfType<PackSource>()
        .Select(pack => pack.Id)
        .Distinct()
        .Order(StringComparer.Ordinal)];

    /// <summary>The plugins and packs a run had, as the check's last line says them.</summary>
    internal static string Loading(ModuleCatalog modules) =>
        (Loaded(modules) is [_, ..] ids ? $"plugins: {string.Join(", ", ids)}." : "plugins: none.")
        + (Packed(modules) is [_, ..] packs ? $" packs: {string.Join(", ", packs)}." : "");

    private static Complaint Complained(LanguageIssue issue) =>
        new(issue.IsError ? "error" : "warning", null, issue.Message, issue.Line, issue.Column, issue.Code);

    private static void Write(string name, Complaint[] complaints, int errors, TextWriter output)
    {
        if (complaints.Length == 0)
        {
            output.WriteLine($"{name}: nothing to report.");
            return;
        }

        output.WriteLine(name);

        foreach (var complaint in complaints)
        {
            var about = complaint.Module is not null ? $"{complaint.Module}: "
                : complaint.Line is { } line ? $"{line}:{complaint.Column}: "
                : string.Empty;
            var likely = complaint.Likely is { } p ? $" ({p.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} likely)" : string.Empty;
            output.WriteLine($"  {complaint.Severity,-7}  {about}{complaint.Message}{likely}");
        }

        var warnings = complaints.Length - errors;

        output.WriteLine(errors switch
        {
            0 => $"{Writing.Count(warnings, "warning")}.",
            _ => $"{Writing.Count(errors, "error")}, {Writing.Count(warnings, "warning")}.",
        });
    }

    /// <summary>
    /// What to call the module an issue is about. Null for an issue about the
    /// patch as a whole, and for a node that is named but no longer there.
    /// </summary>
    private static string? NameOf(Patch patch, Guid? node) =>
        node is { } id && patch.Find(id) is { } instance
            ? NodeCatalog.Get(instance.TypeId)?.Name ?? instance.TypeId
            : null;
}
