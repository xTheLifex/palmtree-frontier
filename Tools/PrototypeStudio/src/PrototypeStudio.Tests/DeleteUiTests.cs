using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PrototypeStudio.App.ViewModels;
using PrototypeStudio.Core.Workspace;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class DeleteUiTests
{
    [AvaloniaFact]
    public async Task DeleteButtonsAreVisibleOnlyForManagedContent()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_PS/delete_ui.yml", """
            - type: entity
              id: ManualCoat
              name: manual coat
              components:
              - type: Clothing
                slots: [OUTERCLOTHING]
              - type: Item
                size: Normal

            # prototype-studio: managed
            # prototype-studio-source: ManualCoat
            - type: entity
              id: ManagedCoat
              name: managed coat
              components:
              - type: Clothing
                slots: [OUTERCLOTHING]
              - type: Item
                size: Normal

            - type: marking
              id: ManualMarking
              bodyPart: Chest
              markingCategory: Chest
              sprites: []

            # prototype-studio: managed
            # prototype-studio-source: ManualMarking
            - type: marking
              id: ManagedMarking
              bodyPart: Chest
              markingCategory: Chest
              sprites: []
            """);

        var settingsPath = Path.Combine(Path.GetTempPath(), "prototype-studio-tests", Guid.NewGuid().ToString("N"), "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        File.WriteAllText(settingsPath, JsonSerializer.Serialize(new StudioSettings
        {
            LastWorkspace = workspace.Root,
        }));

        var viewModel = new MainWindowViewModel(new SettingsService(settingsPath));
        var window = new PrototypeStudio.App.MainWindow
        {
            DataContext = viewModel,
            Width = 1500,
            Height = 950,
        };

        try
        {
            await viewModel.InitializeAsync();
            window.Show();

            var entityDelete = window.FindControl<Button>("DeletePrototypeButton");
            Assert.NotNull(entityDelete);

            viewModel.SelectedPrototype = viewModel.FilteredPrototypes.Single(record => record.Id == "ManagedCoat");
            Dispatcher.UIThread.RunJobs();
            Assert.True(entityDelete!.IsVisible);

            viewModel.SelectedPrototype = viewModel.FilteredPrototypes.Single(record => record.Id == "ManualCoat");
            Dispatcher.UIThread.RunJobs();
            Assert.False(entityDelete.IsVisible);

            viewModel.SelectedCategory = viewModel.Categories.First(category => category.IsMarkings);
            var markingDelete = window.FindControl<Button>("DeleteMarkingButton");
            Assert.NotNull(markingDelete);

            viewModel.SelectedMarking = viewModel.FilteredMarkings.Single(marking => marking.Id == "ManagedMarking");
            Dispatcher.UIThread.RunJobs();
            Assert.True(markingDelete!.IsVisible);

            var outputDirectory = Path.Combine(Path.GetTempPath(), "prototype-studio-render");
            Directory.CreateDirectory(outputDirectory);
            window.CaptureRenderedFrame()?.Save(Path.Combine(outputDirectory, "delete-managed.png"));

            using var markingEditor = viewModel.CreateMarkingEditor(viewModel.SelectedMarking);
            Assert.NotNull(markingEditor);
            var markingWindow = new PrototypeStudio.App.MarkingEditorWindow
            {
                DataContext = markingEditor,
                Width = 1450,
                Height = 920,
            };
            markingWindow.Show();
            Dispatcher.UIThread.RunJobs();
            var editorDelete = markingWindow.FindControl<Button>("DeleteMarkingButton");
            Assert.NotNull(editorDelete);
            Assert.True(editorDelete!.IsVisible);
            markingWindow.CaptureRenderedFrame()?.Save(Path.Combine(outputDirectory, "marking-editor-managed.png"));
            markingWindow.Close();

            viewModel.SelectedMarking = viewModel.FilteredMarkings.Single(marking => marking.Id == "ManualMarking");
            Dispatcher.UIThread.RunJobs();
            Assert.False(markingDelete.IsVisible);
        }
        finally
        {
            window.Close();
            viewModel.Dispose();
        }
    }
}
