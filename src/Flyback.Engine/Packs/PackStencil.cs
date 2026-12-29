using Flyback.Core.Graph;
using Flyback.Engine.Language;

namespace Flyback.Engine.Packs;

/// <summary>
/// One pack module built once, around stand-ins: the modules it is made of, the socket
/// standing for each input and the result taking each output. Placing the module copies it.
/// </summary>
/// <param name="Inner">The modules and wires the body builds, with the stand-ins and nothing it does not reach.</param>
/// <param name="Sockets">The stand-in for each input, in order.</param>
/// <param name="Results">The stand-in taking each output, in order.</param>
/// <param name="Delayed">The sockets whose wires carry the evaluation before: those the body closes a loop into with <c>&lt;-</c>.</param>
internal sealed record PackStencil(
    Patch Inner, IReadOnlyList<Guid> Sockets, IReadOnlyList<Guid> Results, IReadOnlySet<(Guid Node, int Port)> Delayed)
{
    /// <summary>
    /// Builds <paramref name="module"/> from the <paramref name="pack"/> it was read in, its
    /// inputs fed by stand-ins, its outputs taken by them and its settings at <paramref name="chosen"/>.
    /// </summary>
    /// <remarks>
    /// Against the engine's modules and no others, so a pack builds the same on every host and
    /// a module never stands for another that has to be expanded in its turn.
    /// </remarks>
    /// <param name="chosen">One value for each of the module's choices, in order.</param>
    /// <returns>The stencil, or the issues that stopped it, reported on the pack's own lines, and how many modules were placed to find out.</returns>
    public static (PackStencil? Stencil, IReadOnlyList<LanguageIssue> Issues, int Placed) Build(
        LanguageLoad pack, PackModule module, IReadOnlyList<string> chosen)
    {
        var harness = new System.Text.StringBuilder();
        var inputs = module.Sockets.Select((_, i) => $"pack_socket_{i}__").ToList();
        var outputs = module.Outputs.Select((_, i) => $"pack_result_{i}__").ToList();

        foreach (var input in inputs) harness.Append($"let {input} = {PackStandIns.SocketTypeId}()\n");

        var arguments = string.Join(", ", [
            .. module.Sockets.Select((socket, i) => $"{socket.Name}: {inputs[i]}"),
            .. module.Choices.Select((choice, i) => $"{choice.Name}: {(choice.Texts ? $"\"{chosen[i]}\"" : chosen[i])}"),
        ]);
        var taken = outputs.Count == 1 ? outputs[0] : $"({string.Join(", ", outputs)})";

        harness.Append($"let {taken} = {module.Name}({arguments})\n");

        foreach (var output in outputs) harness.Append($"{PackStandIns.ResultTypeId}(in: {output})\n");

        var load = PatchLanguage.After(pack, harness.ToString(), PackStandIns.Catalog);

        var patch = load.Patch;
        var placed = patch.Nodes.Count;

        if (!load.Ok) return (null, [.. load.Issues.Where(issue => issue.IsError).Select(OnThePack)], placed);

        var sockets = patch.Nodes.Where(n => n.TypeId == PackStandIns.SocketTypeId).Select(n => n.Id).ToList();
        var results = patch.Nodes.Where(n => n.TypeId == PackStandIns.ResultTypeId).Select(n => n.Id).ToList();

        if (sockets.Count != inputs.Count || results.Count != outputs.Count)
        {
            return (null, [new LanguageIssue(module.Line, 1, IssueCode.ModuleNamesStandIn,
                $"'{module.Name}' places '{PackStandIns.SocketTypeId}' or '{PackStandIns.ResultTypeId}', which only Flyback does, to build it.")], placed);
        }

        // A body's buses are its own: wires before it is copied, so no two copies share one with each other or the patch.
        string? unheard = null;
        var joined = Buses.Joined(patch, (_, why) => unheard ??= why);

        if (unheard is not null)
            return (null, [new LanguageIssue(module.Line, 1, IssueCode.ModuleBusUnheard, $"'{module.Name}' cannot be placed: {unheard}")], placed);

        // The harness's names are nobody's to read in a complaint about the patch.
        foreach (var node in patch.Nodes.Where(n => n.Name is { } name && (inputs.Contains(name) || outputs.Contains(name)))) node.Name = null;

        var body = Reached(joined, results);

        return (new PackStencil(body, sockets, results, Cycles.Closing(body, load.BackWires)), [], placed);

        // A mistake in what is written after the pack is one in what the module takes or gives.
        LanguageIssue OnThePack(LanguageIssue issue) => issue.Line <= PatchLanguage.LinesOf(pack)
            ? issue
            : issue with { Line = module.Line, Column = 1, Message = $"'{module.Name}' cannot be placed: {issue.Message}" };
    }

    /// <summary>What the results are fed by: the module's body, without the rest of the pack.</summary>
    private static Patch Reached(Patch patch, IReadOnlyList<Guid> results)
    {
        var kept = new Feeds(patch, PackStandIns.Catalog).Upstream(results);

        return new Patch
        {
            Nodes = [.. patch.Nodes.Where(n => kept.Contains(n.Id))],
            Connections = [.. patch.Connections.Where(c => kept.Contains(c.SourceNode) && kept.Contains(c.TargetNode))],
        };
    }
}
