using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PrototypeStudio.App.Services;
using PrototypeStudio.Core.Prototypes;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class PaperPreviewRendererTests
{
    [AvaloniaFact]
    public void RendersMarkupInOrderAndSupportsSelfClosingTags()
    {
        using var workspace = new TestWorkspace();
        var paper = new PaperRecord
        {
            Id = "PreviewPaper",
            Parents = Array.Empty<string>(),
            Group = "Test",
            FilePath = Path.Combine(workspace.Root, "paper.yml"),
            RelativePath = "paper.yml",
            Content = string.Empty,
            Visuals = new PaperVisualRecord(),
        };

        var renderer = new PaperPreviewRenderer(workspace.Info);
        var preview = renderer.Build(
            paper,
            "[bold]Bold[/bold] [bullet/] [head=2]Title[/head] [form] [check]");

        var window = new Window { Width = 620, Height = 900, Content = preview };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var text = FindTextBlock(preview);
        Assert.NotNull(text);
        var inlines = text!.Inlines;
        Assert.NotNull(inlines);
        var list = inlines!.ToList();

        var bold = Assert.IsType<Bold>(list[0]);
        Assert.Equal("Bold", Assert.IsType<Run>(Assert.Single(bold.Inlines)).Text);
        Assert.Equal(" ", Assert.IsType<Run>(list[1]).Text);
        Assert.Equal(" · ", Assert.IsType<Run>(list[2]).Text);
        Assert.Equal(" ", Assert.IsType<Run>(list[3]).Text);

        var heading = Assert.IsType<Span>(list[4]);
        Assert.Equal(23, heading.FontSize);
        Assert.Equal("Title", Assert.IsType<Run>(Assert.Single(heading.Inlines)).Text);

        Assert.Equal(" ", Assert.IsType<Run>(list[5]).Text);
        Assert.Equal("________", Assert.IsType<Run>(list[6]).Text);
        Assert.Equal(" ", Assert.IsType<Run>(list[7]).Text);
        Assert.Equal("☐", Assert.IsType<Run>(list[8]).Text);

        window.Close();
    }

    private static TextBlock? FindTextBlock(Control control)
    {
        if (control is TextBlock text && text.Inlines is { Count: > 0 })
            return text;

        foreach (var child in control.GetVisualChildren())
        {
            if (child is Control childControl && FindTextBlock(childControl) is { } found)
                return found;
        }

        return null;
    }
}
