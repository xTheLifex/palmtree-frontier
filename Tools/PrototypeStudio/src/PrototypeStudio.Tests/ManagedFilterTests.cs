using System.Text.Json;
using Avalonia.Headless.XUnit;
using PrototypeStudio.App.ViewModels;
using PrototypeStudio.Core.Prototypes;
using PrototypeStudio.Core.Workspace;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class ManagedFilterTests
{
    [AvaloniaFact]
    public async Task ManagedOnlyFiltersPrototypesAndMarkings()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_PS/managed_filter.yml", """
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
        try
        {
            await viewModel.InitializeAsync();
            Assert.Contains(viewModel.FilteredPrototypes, record => record.Id == "ManualCoat");
            Assert.Contains(viewModel.FilteredPrototypes, record => record.Id == "ManagedCoat");

            viewModel.ManagedOnly = true;

            Assert.DoesNotContain(viewModel.FilteredPrototypes, record => record.Id == "ManualCoat");
            Assert.Contains(viewModel.FilteredPrototypes, record => record.Id == "ManagedCoat");
            Assert.Contains("managed only", viewModel.ResultSummary);
            Assert.Equal(1, viewModel.Categories.Single(category => category.Category == PrototypeCategory.Clothing).Count);

            viewModel.SelectedCategory = viewModel.Categories.First(category => category.IsMarkings);

            Assert.DoesNotContain(viewModel.FilteredMarkings, marking => marking.Id == "ManualMarking");
            Assert.Contains(viewModel.FilteredMarkings, marking => marking.Id == "ManagedMarking");
            Assert.Contains("managed only", viewModel.ResultSummary);

            viewModel.ManagedOnly = false;

            Assert.Contains(viewModel.FilteredMarkings, marking => marking.Id == "ManualMarking");
            Assert.Contains(viewModel.FilteredMarkings, marking => marking.Id == "ManagedMarking");
        }
        finally
        {
            viewModel.Dispose();
        }
    }
}
