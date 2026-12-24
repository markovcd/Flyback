using System.CommandLine;
using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Flyback.Cli.Commands;
using Flyback.Cli.Common;
using Flyback.Core;
using Flyback.Engine.Graph;
using Flyback.Plugins.Hosting;
using Shouldly;
using Xunit;
using PluginRegistry = Flyback.Cli.Plugins;

namespace Flyback.Cli.Tests;

/// <summary><c>packs install</c>, <c>list</c> and <c>remove</c>: putting a module pack where every editor finds it, and taking it away, from a script.</summary>
public sealed class PacksCommandTests : IDisposable
{
    private readonly string root = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), $"flyback-cli-packs-{Guid.NewGuid():N}")).FullName;

    private string Folder => Path.Combine(root, "packs");

    public void Dispose() => Directory.Delete(root, recursive: true);

    private string Written(string name, string text)
    {
        var path = Path.Combine(root, name);
        File.WriteAllText(path, text);
        return path;
    }

    private const string Echoes = "pack ada.echoes 1.0.0\nmodule wobble(rate = 3) = sine(freq: rate)\n";

    [Fact]
    public void Installing_a_pack_copies_it_into_the_folder_and_names_its_modules()
    {
        var (code, output, _) = Run("packs", "install", Written("echoes.fbks", Echoes), "--folder", Folder, "--json");

        code.ShouldBe(Exit.Ok);

        var answer = JsonElement.Parse(output);
        answer.GetProperty("id").GetString().ShouldBe("ada.echoes");
        answer.GetProperty("modules")[0].GetString().ShouldBe("ada.echoes.wobble");
        File.ReadAllText(Path.Combine(Folder, "ada.echoes.fbks")).ShouldBe(Echoes);
    }

    [Fact]
    public void A_pack_with_a_mistake_fails_and_says_the_line()
    {
        var (code, _, error) = Run("packs", "install", Written("bad.fbks", "pack ada.bad 1.0.0\nmodule m(in = 0) = sine(fre: in)\n"), "--folder", Folder);

        code.ShouldBe(Exit.Failed);
        error.ShouldContain("bad.fbks: line 2:");
        Directory.Exists(Folder).ShouldBeFalse();
    }

    [Fact]
    public void Checking_a_pack_with_nothing_wrong_has_nothing_to_report()
    {
        var (code, output, _) = Run("check", Written("echoes.fbks", Echoes));

        code.ShouldBe(Exit.Ok);
        output.ShouldContain("echoes.fbks: nothing to report.");
    }

    [Fact]
    public void Checking_a_pack_finds_a_mistake_inside_a_module_and_says_the_line()
    {
        var (code, output, _) = Run("check", Written("bad.fbks", "pack ada.bad 1.0.0\nmodule m(in = 0) = sine(fre: in)\n"), "--json");

        code.ShouldBe(Exit.Problems);
        JsonElement.Parse(output).GetProperty("issues")[0].GetProperty("line").GetInt32().ShouldBe(2);
    }

    /// <summary>A pack that checks clean installs.</summary>
    [Theory]
    [InlineData("pack ada.bad 1.0.0\ndef half(a) = a * 0.5\n")]
    [InlineData("pack ada.bad 1.0.0\nmodule said(a = 0) = \"hello\"\n")]
    [InlineData("pack ada.bad 1.0.0\nmodule sly(a = 0) = a + flyback.pack.socket()\n")]
    public void Checking_a_pack_refuses_what_installing_it_does(string text)
    {
        var file = Written("bad.fbks", text);

        Run("check", file).Code.ShouldBe(Exit.Problems);
        Run("packs", "install", file, "--folder", Folder).Code.ShouldBe(Exit.Failed);
    }

    /// <summary>A server's user often has no <c>~/.config</c>, and the pack went wherever the command was run.</summary>
    [Fact]
    public void A_user_with_no_settings_folder_gets_the_pack_in_their_own_rather_than_where_the_command_runs()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux has a user without the folder.");

        var home = Directory.CreateDirectory(Path.Combine(root, "home")).FullName;
        var elsewhere = Directory.CreateDirectory(Path.Combine(root, "elsewhere")).FullName;

        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "flyback-cli"), ["packs", "install", Written("echoes.fbks", Echoes)])
        {
            WorkingDirectory = elsewhere,
            RedirectStandardError = true,
            Environment =
            {
                ["HOME"] = home,
                ["DOTNET_ROOT"] = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..")),
            },
        };

        start.Environment.Remove("XDG_CONFIG_HOME");

        using var process = Process.Start(start)!;
        var said = process.StandardError.ReadToEnd();
        process.WaitForExit();

        process.ExitCode.ShouldBe(Exit.Ok, said);
        Directory.EnumerateFileSystemEntries(elsewhere).ShouldBeEmpty();
        File.Exists(Path.Combine(home, ".config", GlobalConstants.ApplicationName, "packs", "ada.echoes.fbks")).ShouldBeTrue();
    }

    [Fact]
    public void Packing_a_patch_says_the_packs_that_went_with_it()
    {
        var report = new BundleReport([], [], ["ada.echoes"]);
        var bundle = new FileInfo(Path.Combine(root, "wobbling.fbkb"));

        using var prose = new StringWriter();
        using var json = new StringWriter();

        PackCommand.Say(report, bundle, TextWriter.Null, prose, json: false).ShouldBe(Exit.Ok);
        PackCommand.Say(report, bundle, TextWriter.Null, json, json: true).ShouldBe(Exit.Ok);

        prose.ToString().ShouldContain("packs    ada.echoes");
        JsonElement.Parse(json.ToString()).GetProperty("packs")[0].GetString().ShouldBe("ada.echoes");
    }

    [Fact]
    public void The_help_lists_the_packs_command() =>
        Run("--help").Out.ShouldContain("Install module packs");

    [Fact]
    public void Removing_a_pack_deletes_its_file_by_the_id_inside_it()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Path.Combine(Folder, "renamed by hand.fbks"), Echoes);
        File.WriteAllText(Path.Combine(Folder, "tones.fbks"), "pack ada.tones 1.0.0\nmodule hum(level = 0.1) = sine(freq: 50, amp: level)\n");

        var (code, output, _) = Run("packs", "remove", "ada.echoes", "--folder", Folder, "--json");

        code.ShouldBe(Exit.Ok);
        JsonElement.Parse(output).GetProperty("removed")[0].GetProperty("version").GetString().ShouldBe("1.0.0");
        Directory.GetFiles(Folder).Select(Path.GetFileName).ShouldBe(["tones.fbks"]);
    }

    [Fact]
    public void Removing_a_pack_that_is_not_installed_fails_and_says_so()
    {
        var (code, _, error) = Run("packs", "remove", "ada.echoes", "--folder", Folder);

        code.ShouldBe(Exit.Failed);
        error.ShouldContain("ada.echoes: no pack ada.echoes is installed");
    }

    [Fact]
    public void The_list_says_each_pack_and_each_problem()
    {
        Run("packs", "install", Written("echoes.fbks", Echoes), "--folder", Folder);
        File.WriteAllText(Path.Combine(Folder, "broken.fbks"), "pack ada.broken 1.0.0\nmodule bad(in = 0) = sine(fre: in)\n");

        var (code, output, _) = Run("packs", "list", "--folder", Folder, "--json");

        code.ShouldBe(Exit.Ok);

        var answer = JsonElement.Parse(output);
        answer.GetProperty("packs")[0].GetProperty("id").GetString().ShouldBe("ada.echoes");
        answer.GetProperty("problems")[0].GetProperty("file").GetString().ShouldBe("broken.fbks");
    }

    [Fact]
    public async Task Getting_a_pack_from_the_site_installs_its_newest_version()
    {
        using var output = new StringWriter();
        var cancel = TestContext.Current.CancellationToken;

        var code = await PacksCommand.Get(Shared(Echoes), PluginCatalog.Empty.Modules, "ada.echoes", Folder, json: true, output, TextWriter.Null, cancel);

        code.ShouldBe(Exit.Ok);
        JsonElement.Parse(output.ToString()).GetProperty("version").GetString().ShouldBe("1.0.0");
        File.ReadAllText(Path.Combine(Folder, "ada.echoes.fbks")).ShouldBe(Echoes);
    }

    [Fact]
    public async Task A_pack_the_site_does_not_share_fails_and_says_so()
    {
        using var error = new StringWriter();
        var cancel = TestContext.Current.CancellationToken;

        var code = await PacksCommand.Get(Shared(Echoes), PluginCatalog.Empty.Modules, "ada.other", Folder, json: false, TextWriter.Null, error, cancel);

        code.ShouldBe(Exit.Failed);
        error.ToString().ShouldContain("shares no pack ada.other");
        Directory.Exists(Folder).ShouldBeFalse();
    }

    [Fact]
    public async Task The_search_names_each_shared_pack_and_its_modules()
    {
        using var output = new StringWriter();

        var code = await PacksCommand.Search(Shared(Echoes), "wobble", json: false, output, TextWriter.Null, TestContext.Current.CancellationToken);

        code.ShouldBe(Exit.Ok);
        output.ToString().ShouldContain("ada.echoes 1.0.0: ada.echoes.wobble");
    }

    /// <summary>A site sharing one pack, ada.echoes, whatever it is asked.</summary>
    private static PackSite Shared(string text) => new(new HttpClient(new Site(text)), new Uri("https://presets.example.org/"));

    private sealed class Site(string text) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var asked = request.RequestUri!;
            var listing = asked.Query.Contains("pack=ada.other", StringComparison.Ordinal)
                ? """{ "items": [], "total": 0, "page": 1, "pageSize": 24 }"""
                : $$"""
                    { "items": [ { "id": "v1", "pack": "ada.echoes", "version": "1.0.0",
                      "sha256": "{{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))}}",
                      "file": "/api/v1/packs/v1/file", "modules": [ { "id": "ada.echoes.wobble", "name": "Wobble" } ] } ],
                      "total": 1, "page": 1, "pageSize": 24 }
                    """;

            return Task.FromResult(asked.AbsolutePath == "/api/v1/packs/v1/file"
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(text) }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(listing, Encoding.UTF8, "application/json") });
        }
    }

    private (int Code, string Out, string Error) Run(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var registry = new PluginRegistry(() => PluginCatalog.Empty, Path.Combine(root, PluginHost.DirectoryName), null);

        var code = Program.Run(args, registry, new InvocationConfiguration { Output = output, Error = error });

        return (code, output.ToString(), error.ToString());
    }
}
