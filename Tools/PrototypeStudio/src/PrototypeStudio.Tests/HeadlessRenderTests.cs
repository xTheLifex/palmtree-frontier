using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using PrototypeStudio.App.ViewModels;
using PrototypeStudio.Core.Workspace;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class HeadlessRenderTests
{
    [AvaloniaFact]
    public async Task RendersOverviewAndAssetsWithoutADisplay()
    {
        var workspace = WorkspaceLocator.Find(Directory.GetCurrentDirectory());
        Assert.NotNull(workspace);

        var settingsPath = Path.Combine(Path.GetTempPath(), "prototype-studio-tests", Guid.NewGuid().ToString("N"), "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        File.WriteAllText(settingsPath, System.Text.Json.JsonSerializer.Serialize(new StudioSettings
        {
            LastWorkspace = workspace.RootPath,
        }));

        var viewModel = new MainWindowViewModel(new SettingsService(settingsPath));
        try
        {
            await viewModel.InitializeAsync();
            var coat = viewModel.FilteredPrototypes.First(record => record.Id == "ClothingOuterCoatSoviet");
            viewModel.SelectedPrototype = coat;
            await viewModel.SelectionTask;

            var window = new PrototypeStudio.App.MainWindow
            {
                DataContext = viewModel,
                Width = 1500,
                Height = 950,
            };
            window.Show();

            var tabs = window.FindControl<TabControl>("DetailTabs");
            Assert.NotNull(tabs);

            var outputDirectory = Path.Combine(Path.GetTempPath(), "prototype-studio-render");
            Directory.CreateDirectory(outputDirectory);

            Capture(window, Path.Combine(outputDirectory, "overview.png"));
            tabs!.SelectedIndex = 2;
            Capture(window, Path.Combine(outputDirectory, "assets.png"));
            tabs.SelectedIndex = 3;
            Capture(window, Path.Combine(outputDirectory, "settings.png"));

            tabs.SelectedIndex = 0;
            viewModel.SelectedCategory = viewModel.Categories.First(category => category.Category == null);
            var phaser = viewModel.FilteredPrototypes.First(record => record.Id == "NFWeaponEnergyPistolLaserPhaser");
            viewModel.SelectedPrototype = phaser;
            await viewModel.SelectionTask;
            Assert.Equal("Gun", viewModel.DetailCategory);
            Capture(window, Path.Combine(outputDirectory, "phaser.png"));

            window.Close();
        }
        finally
        {
            viewModel.Dispose();
        }
    }

    private static void Capture(PrototypeStudio.App.MainWindow window, string path)
    {
        Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        Assert.True(frame.PixelSize.Width > 0);
        frame.Save(path);
        Assert.True(File.Exists(path));
    }
}
