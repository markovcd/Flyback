using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Flyback.Plugins.Hosting;
using Flyback.Ui.Controls;
using Colors = Flyback.Ui.Controls.Colors;

namespace Flyback.Editor.PluginPackages;

/// <summary>The packs in the packs folder, each with a Remove button, under what a pack is and a button that installs one from a file.</summary>
internal sealed class InstalledPackSection
{
    private readonly Func<IReadOnlyList<PackFile>> installed;
    private readonly Func<string, string> remove;
    private readonly StackPanel rows = new() { Name = "installedPacks", Spacing = 10 };
    private readonly TextBlock said = new() { Name = "installedNotice", FontSize = Text.Body, TextWrapping = TextWrapping.Wrap, IsVisible = false };

    /// <param name="installed">Reads the packs folder.</param>
    /// <param name="remove">Deletes a pack by its id, and says how that went.</param>
    /// <param name="fromFile">Asks for a pack file and installs it, and says how that went, or null where none was picked.</param>
    public InstalledPackSection(Func<IReadOnlyList<PackFile>> installed, Func<string, string> remove, Func<Task<string?>> fromFile)
    {
        this.installed = installed;
        this.remove = remove;

        var about = Text.Quiet("A module pack is a text file (.fbks) that adds modules to the module list.", Text.Body);
        about.Name = "aboutPacks";
        about.TextWrapping = TextWrapping.Wrap;

        var pick = new Button { Name = "installPackFile", Content = "Install from a file…", FontSize = Text.Body, Margin = new Thickness(0, 4, 0, 4) };

        pick.Click += async (_, _) =>
        {
            if (await fromFile() is { } answer) Say(answer);
        };

        View = new StackPanel { Name = "installedPackSection", Spacing = 6, Children = { Heading(), about, pick, said, rows } };

        Reread();
    }

    public Control View { get; }

    /// <summary>Whether the packs folder holds any pack, or held one when this window opened.</summary>
    public bool Any { get; private set; }

    /// <summary>Raised once a pack is installed from a file, or removed.</summary>
    public event Action? Changed;

    /// <summary>Reads the packs folder again and lists what it holds.</summary>
    public void Reread()
    {
        var packs = installed();

        Any |= packs.Count > 0;
        rows.Children.Clear();

        if (packs.Count == 0) rows.Children.Add(Text.Quiet("No packs are installed.", Text.Body));

        foreach (var pack in packs) rows.Children.Add(Row(pack));
    }

    private Grid Row(PackFile pack)
    {
        var name = new TextBlock { Text = $"{pack.Id} {pack.Version}", FontSize = Text.Body, FontWeight = FontWeight.SemiBold };
        var modules = Text.Quiet(string.Join(", ", pack.Modules.Select(m => m.Name)), Text.Body);
        modules.TextWrapping = TextWrapping.Wrap;

        var button = new Button { Name = "removePack", Content = "Remove", FontSize = Text.Body, VerticalAlignment = VerticalAlignment.Center };

        button.Click += (_, _) => Say(remove(pack.Id));

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Tag = pack };

        Grid.SetColumn(button, 1);
        row.Children.Add(new StackPanel { Spacing = 2, Children = { name, modules } });
        row.Children.Add(button);

        return row;
    }

    private void Say(string answer)
    {
        said.Text = answer;
        said.IsVisible = true;
        Reread();
        Changed?.Invoke();
    }

    private static TextBlock Heading() => new()
    {
        Text = "INSTALLED MODULE PACKS",
        FontSize = Text.Caption,
        FontWeight = FontWeight.SemiBold,
        Foreground = new SolidColorBrush(Colors.Attention),
        Margin = new Thickness(0, 10, 0, 2),
    };
}
