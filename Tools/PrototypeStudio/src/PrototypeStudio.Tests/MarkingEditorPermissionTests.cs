using Avalonia.Headless.XUnit;
using PrototypeStudio.App.ViewModels;
using PrototypeStudio.Core.Prototypes;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class MarkingEditorPermissionTests
{
    private const string Png = "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAGklEQVR4nO3BAQEAAACCIP+vbkhAAQAAAO8GECAAARlDNO4AAAAASUVORK5CYII=";

    [AvaloniaFact]
    public void UnmanagedMarkingsAreReadOnlyUntilAdvancedMode()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteRsi(
            "_PS/Test/permissions.rsi",
            """{ "version": 1, "size": { "x": 32, "y": 32 }, "states": [ { "name": "icon" } ] }""",
            ("icon", Convert.FromBase64String(Png)));
        workspace.WritePrototype("_PS/Markings/permissions.yml", """
            - type: marking
              id: ManualMarking
              bodyPart: Chest
              markingCategory: Chest
              sprites:
              - sprite: _PS/Test/permissions.rsi
                state: icon

            # prototype-studio: managed
            # prototype-studio-source: ManualMarking
            - type: marking
              id: ManagedMarking
              bodyPart: Chest
              markingCategory: Chest
              sprites:
              - sprite: _PS/Test/permissions.rsi
                state: icon
            """);

        var scan = PrototypeScanner.Scan(workspace.Info);
        var viewModel = new MarkingEditorViewModel(workspace.Info, scan);
        try
        {
            viewModel.SelectedMarking = scan.MarkingsById["ManualMarking"];
            Assert.False(viewModel.CanEditSelected);
            Assert.False(viewModel.CanDeleteSelected);
            Assert.True(viewModel.IsSelectedReadOnly);
            Assert.True(viewModel.ShowEditLock);
            Assert.False(viewModel.SaveMarkingYamlCommand.CanExecute(null));

            viewModel.SelectedMarking = scan.MarkingsById["ManagedMarking"];
            Assert.True(viewModel.CanEditSelected);
            Assert.True(viewModel.CanDeleteSelected);
            Assert.False(viewModel.IsSelectedReadOnly);
            Assert.False(viewModel.ShowEditLock);
            Assert.True(viewModel.SaveMarkingYamlCommand.CanExecute(null));
        }
        finally
        {
            viewModel.Dispose();
        }

        var advancedViewModel = new MarkingEditorViewModel(workspace.Info, scan, advancedUserMode: true);
        try
        {
            advancedViewModel.SelectedMarking = scan.MarkingsById["ManualMarking"];
            Assert.True(advancedViewModel.CanEditSelected);
            Assert.True(advancedViewModel.SaveMarkingYamlCommand.CanExecute(null));
            Assert.False(advancedViewModel.CanDeleteSelected);
        }
        finally
        {
            advancedViewModel.Dispose();
        }
    }
}
