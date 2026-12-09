using Avalonia.Headless.XUnit;
using PrototypeStudio.App.Services;
using PrototypeStudio.Core.Assets;
using PrototypeStudio.Core.Prototypes;
using PrototypeStudio.Core.Workspace;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class MarkingPreviewRendererTests
{
    [AvaloniaFact]
    public void RotationChangesTheComposedPixels()
    {
        var workspace = WorkspaceLocator.Find(Directory.GetCurrentDirectory());
        Assert.NotNull(workspace);
        var scan = PrototypeScanner.Scan(workspace);
        var plan = new MarkingPreviewBuilder().Build(
            scan,
            scan.SpeciesById["Vulpkanin"],
            scan.MarkingsById["VulpEar"],
            Array.Empty<MarkingSelection>(),
            RgbaColor.Parse("#985629", RgbaColor.White),
            RgbaColor.Parse("#FF5C8A", RgbaColor.White));

        using var renderer = new MarkingPreviewRenderer(workspace);
        var south = renderer.Render(plan, 0);
        var east = renderer.Render(plan, 2);
        Assert.NotNull(south);
        Assert.NotNull(east);

        var directory = Path.Combine(Path.GetTempPath(), "prototype-studio-render", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var southPath = Path.Combine(directory, "south.png");
        var eastPath = Path.Combine(directory, "east.png");
        south!.Save(southPath);
        east!.Save(eastPath);

        var southPixels = BitmapPixelIO.Load(southPath);
        var eastPixels = BitmapPixelIO.Load(eastPath);
        Assert.NotNull(southPixels);
        Assert.NotNull(eastPixels);
        Assert.NotEqual(southPixels!.Pixels, eastPixels!.Pixels);

        south.Dispose();
        east.Dispose();
        Directory.Delete(directory, recursive: true);
    }
}
