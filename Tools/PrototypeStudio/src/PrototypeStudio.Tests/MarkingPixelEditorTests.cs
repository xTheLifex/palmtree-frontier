using Avalonia.Headless.XUnit;
using PrototypeStudio.App.Services;
using PrototypeStudio.App.ViewModels;
using PrototypeStudio.Core.Prototypes;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class MarkingPixelEditorTests
{
    private const string Transparent32 = "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAGklEQVR4nO3BAQEAAACCIP+vbkhAAQAAAO8GECAAARlDNO4AAAAASUVORK5CYII=";

    [AvaloniaFact]
    public void PaintsAndSavesAFrameWithTransparency()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteRsi(
            "_PS/Test/pixel.rsi",
            """{ "version": 1, "size": { "x": 32, "y": 32 }, "states": [ { "name": "icon" } ] }""",
            ("icon", Convert.FromBase64String(Transparent32)));
        workspace.WritePrototype("_PS/Markings/pixel.yml", """
            - type: marking
              id: PixelTest
              bodyPart: Chest
              markingCategory: Chest
              sprites:
              - sprite: _PS/Test/pixel.rsi
                state: icon
            """);

        var scan = PrototypeScanner.Scan(workspace.Info);
        var marking = scan.MarkingsById["PixelTest"];
        var viewModel = new MarkingPixelEditorViewModel(workspace.Info, marking, marking.Sprites[0]);

        viewModel.SelectedColor = "#FF5C8AFF";
        viewModel.Paint(10, 10, erase: false);
        Assert.True(viewModel.IsDirty);
        viewModel.Save();
        Assert.False(viewModel.IsDirty);

        var pixels = BitmapPixelIO.Load(Path.Combine(workspace.Info.TexturesPath, "_PS", "Test", "pixel.rsi", "icon.png"));
        Assert.NotNull(pixels);
        var index = (10 * pixels.Width + 10) * 4;
        Assert.Equal(0x8A, pixels.Pixels[index]);     // B
        Assert.Equal(0x5C, pixels.Pixels[index + 1]); // G
        Assert.Equal(0xFF, pixels.Pixels[index + 2]); // R
        Assert.Equal(0xFF, pixels.Pixels[index + 3]); // A

        viewModel.Paint(10, 10, erase: true);
        viewModel.Save();
        var erased = BitmapPixelIO.Load(Path.Combine(workspace.Info.TexturesPath, "_PS", "Test", "pixel.rsi", "icon.png"));
        Assert.NotNull(erased);
        Assert.Equal(0, erased.Pixels[index + 3]); // transparent after erase
    }
}
