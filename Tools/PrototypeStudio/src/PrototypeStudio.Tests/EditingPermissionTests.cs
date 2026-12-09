using System.Text.Json;
using Avalonia.Headless.XUnit;
using PrototypeStudio.App.ViewModels;
using PrototypeStudio.Core.Workspace;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class EditingPermissionTests
{
    [AvaloniaFact]
    public async Task UnmanagedPrototypesAreReadOnlyUntilAdvancedModeIsEnabled()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_PS/permissions.yml", """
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
            """);

        var settingsPath = Path.Combine(Path.GetTempPath(), "prototype-studio-tests", Guid.NewGuid().ToString("N"), "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        File.WriteAllText(settingsPath, JsonSerializer.Serialize(new StudioSettings
        {
            LastWorkspace = workspace.Root,
            AdvancedUserMode = false,
        }));

        var viewModel = new MainWindowViewModel(new SettingsService(settingsPath));
        try
        {
            await viewModel.InitializeAsync();

            var manual = viewModel.FilteredPrototypes.Single(record => record.Id == "ManualCoat");
            viewModel.SelectedPrototype = manual;
            await viewModel.SelectionTask;

            Assert.False(viewModel.CanEditSelected);
            Assert.False(viewModel.CanDeleteSelected);
            Assert.True(viewModel.IsSelectedReadOnly);
            Assert.True(viewModel.ShowEditLock);
            Assert.Contains("Advanced user mode", viewModel.EditLockMessage);
            Assert.False(viewModel.SaveOverviewCommand.CanExecute(null));
            Assert.False(viewModel.SaveQuickFieldsCommand.CanExecute(null));
            Assert.False(viewModel.SaveYamlCommand.CanExecute(null));

            var managed = viewModel.FilteredPrototypes.Single(record => record.Id == "ManagedCoat");
            viewModel.SelectedPrototype = managed;
            await viewModel.SelectionTask;

            Assert.True(viewModel.CanEditSelected);
            Assert.True(viewModel.CanDeleteSelected);
            Assert.False(viewModel.IsSelectedReadOnly);
            Assert.False(viewModel.ShowEditLock);
            Assert.True(viewModel.SaveOverviewCommand.CanExecute(null));
            Assert.True(viewModel.SaveYamlCommand.CanExecute(null));

            viewModel.SelectedPrototype = manual;
            await viewModel.SelectionTask;
            viewModel.AdvancedUserMode = true;
            viewModel.SaveSettingsCommand.Execute(null);

            Assert.True(viewModel.CanEditSelected);
            Assert.False(viewModel.CanDeleteSelected);
            Assert.False(viewModel.IsSelectedReadOnly);
            Assert.False(viewModel.ShowEditLock);
            Assert.True(viewModel.SaveOverviewCommand.CanExecute(null));
            Assert.True(viewModel.SaveQuickFieldsCommand.CanExecute(null));
            Assert.True(viewModel.SaveYamlCommand.CanExecute(null));
        }
        finally
        {
            viewModel.Dispose();
        }
    }
}
