using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Language;
using Flyback.Engine.Packs;
using Shouldly;

namespace Flyback.Core.Tests.Language;

/// <summary>A pack read, a patch built with it, and what the two are compared by.</summary>
internal static class Packs
{
    /// <summary>The built-in modules and those the pack in <paramref name="source"/> offers, which has no mistake in it.</summary>
    public static ModuleCatalog Catalog(string source)
    {
        var (catalog, issues) = PackModules.Into(NodeCatalog.BuiltIn, source);

        issues.ShouldBeEmpty();

        return catalog;
    }

    /// <summary>Every mistake in a pack holding <paramref name="modules"/>, which start on its second line.</summary>
    public static IReadOnlyList<LanguageIssue> Issues(string modules) =>
        PackModules.Into(NodeCatalog.BuiltIn, "pack ada.bad 1.0.0\n" + modules).Issues;

    /// <summary>The one mistake in a pack holding <paramref name="modules"/>.</summary>
    public static LanguageIssue Refused(string modules) => Issues(modules).ShouldHaveSingleItem();

    /// <summary>The patch <paramref name="source"/> writes, which has no mistake in it.</summary>
    public static Patch Built(string source, ModuleCatalog catalog)
    {
        var load = PatchLanguage.Build(source, catalog);

        load.Issues.ShouldBeEmpty(load.Report);

        return load.Patch;
    }

    /// <summary>Every instruction <paramref name="patch"/> plays, for telling whether two sound the same.</summary>
    public static IEnumerable<(OpCode, int, int, int, int, float)> Sound(Patch patch, ModuleCatalog catalog) => Ops(patch.CompileForAudio(catalog).Program);

    /// <summary>Every instruction <paramref name="patch"/> draws with, for telling whether two look the same.</summary>
    public static IEnumerable<(OpCode, int, int, int, int, float)> Picture(Patch patch, ModuleCatalog catalog) => Ops(patch.CompileForVideo(catalog).Program);

    /// <summary>Every instruction of a program, for telling whether two are the same.</summary>
    public static IEnumerable<(OpCode, int, int, int, int, float)> Ops(CompiledPatch program) =>
        program.Ops.Select(o => (o.Code, o.Out, o.A, o.B, o.C, o.K));
}
