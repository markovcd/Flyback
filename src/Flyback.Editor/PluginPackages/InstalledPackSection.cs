using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Flyback.Plugins.Hosting;
using Flyback.Ui.Controls;
using Colors = Flyback.Ui.Controls.Colors;

namespace Flyback.Editor.PluginPackages;

/// <summary>The packs in the packs folder, on the plugins window's Packs tab, each with a Remove button.</summary>
internal sealed class InstalledPackSection
{
    private readonly Func<IReadOnlyList<PackFile>> installed;
    private readonly Func<string, string> remove;
    private readonly StackPanel rows = new() { Name = "installedPacks", Spacing = 10 };
    private readonly TextBlock said = new() { Name = "removedNotice", FontSize = Text.Body, TextWrapping = TextWrapping.Wrap, IsVisible = false };

    /// <param name="installed">Reads the packs folder.</param>
    /// <param name="remove">Deletes a pack by its id, and says how that went.</param>
    public InstalledPackSection(Func<IReadOnlyList<PackFile>> installed, Func<string, string> remove)
    {
        this.installed = installed;
        this.remove = remove;

        View = new StackPanel { Name = "installedPackSection", Spacing = 6, Children = { Heading(), said, rows } };

        Reread();
    }

    public Control View { get; }

    /// <summary>Whether the packs folder holds any pack, or held one when this window opened.</summary>
    public bool Any { get; private set; }

    /// <summary>Raised once a pack is removed.</summary>
    public event Action? Removed;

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

        button.Click += (_, _) =>
        {
            said.Text = remove(pack.Id);
            said.IsVisible = true;
            Reread();
            Removed?.Invoke();
        };

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Tag = pack };

        Grid.SetColumn(button, 1);
        row.Children.Add(new StackPanel { Spacing = 2, Children = { name, modules } });
        row.Children.Add(button);

        return row;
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
