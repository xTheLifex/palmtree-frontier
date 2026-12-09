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
            Capture(window, Path.Combine(outputDirectory, "character-preview.png"));
            tabs.SelectedIndex = 4;
            Capture(window, Path.Combine(outputDirectory, "settings.png"));

            tabs.SelectedIndex = 0;
            viewModel.SelectedCategory = viewModel.Categories.First(category => category.Category == null);
            var phaser = viewModel.FilteredPrototypes.First(record => record.Id == "NFWeaponEnergyPistolLaserPhaser");
            viewModel.SelectedPrototype = phaser;
            await viewModel.SelectionTask;
            Assert.Equal("Gun", viewModel.DetailCategory);
            Capture(window, Path.Combine(outputDirectory, "phaser.png"));
            tabs.SelectedIndex = 3;
            Capture(window, Path.Combine(outputDirectory, "phaser-character-preview.png"));

            viewModel.SelectedCategory = viewModel.Categories.First(category => category.IsMarkings);
            var marking = viewModel.FilteredMarkings.First(record => record.Id == "VulpEar");
            viewModel.SelectedMarking = marking;
            Capture(window, Path.Combine(outputDirectory, "main-markings.png"));
            using var editorFromMain = viewModel.CreateMarkingEditor(marking);
            Assert.NotNull(editorFromMain);

            window.Close();

            var scan = viewModel.Scan;
            Assert.NotNull(scan);
            var markingViewModel = new MarkingEditorViewModel(workspace, scan);
            markingViewModel.SelectedSpecies = scan.SpeciesById["Vulpkanin"];
            markingViewModel.SelectedMarking = scan.MarkingsById["VulpEar"];
            markingViewModel.SelectedDirection = markingViewModel.Directions[2];
            Assert.NotNull(markingViewModel.Preview);
            Assert.Contains("East", markingViewModel.PreviewStatus);

            var markingWindow = new PrototypeStudio.App.MarkingEditorWindow
            {
                DataContext = markingViewModel,
                Width = 1450,
                Height = 920,
            };
            markingWindow.Show();
            Capture(markingWindow, Path.Combine(outputDirectory, "markings.png"));
            var markingTabs = markingWindow.FindControl<TabControl>("MarkingTabs");
            Assert.NotNull(markingTabs);
            markingTabs!.SelectedIndex = 1;
            Capture(markingWindow, Path.Combine(outputDirectory, "markings-author.png"));

            var profilePath = Path.Combine(workspace.RootPath, ".ai", "workspace", "Droid.yml");
            markingViewModel.LoadReference(profilePath);
            Assert.True(markingViewModel.HasReference);
            Assert.Contains("Synth", markingViewModel.ReferenceSummary);
            markingTabs.SelectedIndex = 0;
            Capture(markingWindow, Path.Combine(outputDirectory, "markings-reference.png"));
            markingWindow.Close();

            var paperEditor = new PaperworkEditorViewModel(workspace, scan);
            await paperEditor.InitializeAsync();
            paperEditor.SelectedPaper = paperEditor.FilteredPapers.First(paper => paper.Id == "PaperWrittenNfsdWarrant");
            var paperworkWindow = new PrototypeStudio.App.PaperworkEditorWindow
            {
                DataContext = paperEditor,
                Width = 1500,
                Height = 950,
            };
            paperworkWindow.Show();
            Capture(paperworkWindow, Path.Combine(outputDirectory, "paperwork.png"));
            paperEditor.SelectedPaper = paperEditor.FilteredPapers.First(paper => paper.Id == "PaperWrittenMedicalFormPatientInfo");
            Capture(paperworkWindow, Path.Combine(outputDirectory, "paperwork-medical.png"));
            paperworkWindow.Close();
            paperEditor.Dispose();

            var ear = scan.MarkingsById["VulpEar"];
            var pixelViewModel = new MarkingPixelEditorViewModel(workspace, ear, ear.Sprites[0]);
            var pixelWindow = new PrototypeStudio.App.MarkingPixelEditorWindow
            {
                DataContext = pixelViewModel,
                Width = 900,
                Height = 780,
            };
            pixelWindow.Show();
            pixelViewModel.Paint(10, 10, false);
            Assert.NotNull(pixelViewModel.Preview);
            ((Avalonia.Media.Imaging.Bitmap)pixelViewModel.Preview!).Save(Path.Combine(outputDirectory, "pixel-frame.png"));
            Capture(pixelWindow, Path.Combine(outputDirectory, "markings-pixel.png"));
            pixelWindow.Close();
        }
        finally
        {
            viewModel.Dispose();
        }
    }

    private static void Capture(Window window, string path)
    {
        Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        Assert.True(frame.PixelSize.Width > 0);
        frame.Save(path);
        Assert.True(File.Exists(path));
    }
}
