using Avalonia.Headless.XUnit;
using PrototypeStudio.App.ViewModels;
using PrototypeStudio.Core.Prototypes;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class MarkingEditorAuthoringTests
{
    private const string Transparent32 = "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAGklEQVR4nO3BAQEAAACCIP+vbkhAAQAAAO8GECAAARlDNO4AAAAASUVORK5CYII=";

    [AvaloniaFact]
    public async Task CreatesANewMarkingThroughTheEditorViewModel()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteRsi(
            "_PS/Test/new_marking.rsi",
            """{ "version": 1, "size": { "x": 32, "y": 32 }, "states": [ { "name": "icon" } ] }""",
            ("icon", Convert.FromBase64String(Transparent32)));
        var scan = PrototypeScanner.Scan(workspace.Info);
        var viewModel = new MarkingEditorViewModel(workspace.Info, scan);
        try
        {
            viewModel.NewMarkingId = "PSNewMarking";
            viewModel.NewMarkingCategory = "Chest";
            viewModel.NewMarkingBodyPart = "Chest";
            viewModel.NewMarkingRsiPath = "_PS/Test/new_marking.rsi";
            viewModel.NewMarkingState = "icon";
            viewModel.NewMarkingDestination = "Resources/Prototypes/_PS/Markings/Generated/PSNewMarking.yml";

            await viewModel.CreateMarkingAsync();

            Assert.Contains(viewModel.FilteredMarkings, marking => marking.Id == "PSNewMarking");
            Assert.Equal("PSNewMarking", viewModel.MarkingId);
            Assert.Contains("Created", viewModel.NewMarkingStatus);
        }
        finally
        {
            viewModel.Dispose();
        }
    }
}
