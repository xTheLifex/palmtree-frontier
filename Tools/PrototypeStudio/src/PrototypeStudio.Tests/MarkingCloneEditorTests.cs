using Avalonia.Headless.XUnit;
using PrototypeStudio.App.ViewModels;
using PrototypeStudio.Core.Prototypes;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class MarkingCloneEditorTests
{
    private const string Png = "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAGklEQVR4nO3BAQEAAACCIP+vbkhAAQAAAO8GECAAARlDNO4AAAAASUVORK5CYII=";

    [AvaloniaFact]
    public async Task ClonesAnUnmanagedMarkingIntoAManagedVariant()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteRsi(
            "_PS/Test/clone_editor.rsi",
            """{ "version": 1, "size": { "x": 32, "y": 32 }, "states": [ { "name": "one" } ] }""",
            ("one", Convert.FromBase64String(Png)));
        workspace.WritePrototype("_PS/Markings/clone_source.yml", """
            - type: marking
              id: CloneSource
              bodyPart: Chest
              markingCategory: Chest
              sprites:
              - sprite: _PS/Test/clone_editor.rsi
                state: one
            """);

        var scan = PrototypeScanner.Scan(workspace.Info);
        var viewModel = new MarkingEditorViewModel(workspace.Info, scan);
        try
        {
            viewModel.SelectedMarking = scan.MarkingsById["CloneSource"];
            await viewModel.CloneSelectedAsync();

            var clone = viewModel.FilteredMarkings.FirstOrDefault(marking => marking.Id == "CloneSourceVariant");
            Assert.NotNull(clone);
            Assert.True(clone.IsManaged);
            Assert.Equal("CloneSource", clone.ManagedSource);
            Assert.Equal("CloneSourceVariant", viewModel.MarkingId);
            Assert.True(viewModel.CanEditSelected);
            Assert.False(viewModel.ShowEditLock);
            Assert.True(File.Exists(Path.Combine(workspace.Root, "Resources", "Prototypes", "_PS", "Markings", "Generated", "CloneSourceVariant.yml")));
        }
        finally
        {
            viewModel.Dispose();
        }
    }
}
