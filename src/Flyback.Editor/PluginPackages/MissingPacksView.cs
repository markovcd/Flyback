using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Flyback.Editor.Controls;
using Flyback.Plugins.Hosting;
using Flyback.Ui.Controls;

namespace Flyback.Editor.PluginPackages;

/// <summary>The module packs a patch is short of that the preset site shares, offered to install.</summary>
internal static class MissingPacksView
{
    public const string Title = "Packs this patch needs";

    /// <param name="found">The site's pack for each one missing.</param>
    public static Control View(IReadOnlyList<SitePack> found, Action<bool> answer)
    {
        var page = new StackPanel { Width = 460, Spacing = 8 };

        page.Children.Add(new SelectableTextBlock
        {
            Name = "missingPacksSummary",
            Text = found.Count == 1
                ? "The preset site has a module pack this patch needs:"
                : $"The preset site has {found.Count} module packs this patch needs:",
            FontSize = Text.Body,
            TextWrapping = TextWrapping.Wrap,
        });

        var listed = new StackPanel { Name = "missingPacksList", Spacing = 2, Margin = new Thickness(8, 0, 0, 0) };

        foreach (var pack in found)
        {
            var line = new TextBlock { FontSize = Text.Body, TextWrapping = TextWrapping.Wrap };

            line.Inlines!.Add(new Run($"{pack.Pack} {pack.Version}") { FontWeight = FontWeight.SemiBold });
            line.Inlines.Add(new Run(": " + string.Join(", ", pack.Modules.Select(m => m.Name))));
            listed.Children.Add(line);
        }

        page.Children.Add(listed);

        var note = Text.Quiet("A pack is modules written in the patch text, so it can do nothing a patch cannot. The patch opens once it is installed.");

        note.TextWrapping = TextWrapping.Wrap;
        page.Children.Add(note);

        var install = new Button { Name = "installPacks", Content = "Install", MinWidth = 96 };
        var later = new Button { Name = "notNow", Content = "Not now", MinWidth = 96 };

        install.Click += (_, _) => answer(true);
        later.Click += (_, _) => answer(false);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 14, 0, 0),
            Children = { install, later },
        };

        return new DialogBody(page, buttons) { Name = "missingPacks" };
    }
}
