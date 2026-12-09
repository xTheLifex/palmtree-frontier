using System.Text.Json;
using Avalonia.Headless.XUnit;
using PrototypeStudio.App.ViewModels;
using PrototypeStudio.Core.Workspace;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class MainWindowDeleteTests
{
    [AvaloniaFact]
    public async Task DeletesAManagedEntityFromTheMainEditor()
    {
        using var workspace = new TestWorkspace();
        var file = workspace.WritePrototype("_PS/delete_main.yml", """
            # prototype-studio: managed
            # prototype-studio-source: Somewhere
            - type: entity
              id: ManagedThing
              name: managed thing
              components:
              - type: Item
                size: Normal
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
            viewModel.SelectedCategory = viewModel.Categories.First(category => category.Category == null);
            viewModel.SelectedPrototype = viewModel.FilteredPrototypes.Single(record => record.Id == "ManagedThing");
            await viewModel.SelectionTask;

            Assert.True(viewModel.CanDeleteSelected);
            await viewModel.DeleteSelectedPrototypeAsync();

            Assert.False(File.Exists(file));
            Assert.DoesNotContain(viewModel.FilteredPrototypes, record => record.Id == "ManagedThing");
            Assert.False(viewModel.CanDeleteSelected);
        }
        finally
        {
            viewModel.Dispose();
        }
    }
}
