using System.Text.Json;
using Avalonia.Headless.XUnit;
using PrototypeStudio.App.ViewModels;
using PrototypeStudio.Core.Prototypes;
using PrototypeStudio.Core.Workspace;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class MainWindowMarkingTests
{
    private const string Png = "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAGklEQVR4nO3BAQEAAACCIP+vbkhAAQAAAO8GECAAARlDNO4AAAAASUVORK5CYII=";

    [AvaloniaFact]
    public async Task MainEditorListsClonesAndOpensMarkings()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteRsi(
            "_PS/Test/main_markings.rsi",
            """{ "version": 1, "size": { "x": 32, "y": 32 }, "states": [ { "name": "one" } ] }""",
            ("one", Convert.FromBase64String(Png)));
        workspace.WritePrototype("_PS/Markings/main_source.yml", """
            - type: marking
              id: MainSource
              bodyPart: Chest
              markingCategory: Chest
              sprites:
              - sprite: _PS/Test/main_markings.rsi
                state: one
            """);

        var settingsPath = Path.Combine(Path.GetTempPath(), "prototype-studio-tests", Guid.NewGuid().ToString("N"), "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        File.WriteAllText(settingsPath, JsonSerializer.Serialize(new StudioSettings
        {
            LastWorkspace = workspace.Root,
        }));

        var viewModel = new MainWindowViewModel(new SettingsService(settingsPath));
        try
        {
            await viewModel.InitializeAsync();
            viewModel.SelectedCategory = viewModel.Categories.First(category => category.IsMarkings);
            Assert.Contains(viewModel.FilteredMarkings, marking => marking.Id == "MainSource");
            viewModel.SelectedMarking = viewModel.FilteredMarkings.First(marking => marking.Id == "MainSource");

            var editor = viewModel.CreateMarkingEditor(viewModel.SelectedMarking);
            Assert.NotNull(editor);
            Assert.Equal("MainSource", editor.SelectedMarking?.Id);
            editor.Dispose();

            await viewModel.CloneSelectedMarkingAsync();

            Assert.Equal("MainSourceVariant", viewModel.SelectedMarking?.Id);
            Assert.True(viewModel.MarkingIsManaged);
            Assert.True(viewModel.CanDeleteSelectedMarking);
            Assert.Contains(viewModel.FilteredMarkings, marking => marking.Id == "MainSourceVariant");

            await viewModel.DeleteSelectedMarkingAsync();

            Assert.DoesNotContain(viewModel.FilteredMarkings, marking => marking.Id == "MainSourceVariant");
            Assert.False(File.Exists(Path.Combine(workspace.Root, "Resources", "Prototypes", "_PS", "Markings", "Generated", "MainSourceVariant.yml")));
            Assert.Contains(viewModel.FilteredMarkings, marking => marking.Id == "MainSource");
        }
        finally
        {
            viewModel.Dispose();
        }
    }
}
