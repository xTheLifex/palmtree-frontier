using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Skia;
using System.Text.Json;
using PrototypeStudio.App.ViewModels;
using PrototypeStudio.Core.Prototypes;
using PrototypeStudio.Core.Workspace;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(PrototypeStudio.Tests.TestAppBuilder))]

namespace PrototypeStudio.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<PrototypeStudio.App.App>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions
        {
            UseHeadlessDrawing = false,
        });
}

public sealed class AppSmokeTests
{
    [AvaloniaFact]
    public void MainWindowLoadsAndBindsHeadlessly()
    {
        using var settings = new TemporarySettings();
        var viewModel = new MainWindowViewModel();
        var window = new PrototypeStudio.App.MainWindow
        {
            DataContext = viewModel,
        };

        window.Show();
        Assert.True(window.IsVisible);
        Assert.Same(viewModel, window.DataContext);

        window.Close();
        viewModel.Dispose();
    }


    [AvaloniaFact]
    public async Task RealWorkspaceLoadsAndSelectsCoatHeadlessly()
    {
        var workspace = WorkspaceLocator.Find(Directory.GetCurrentDirectory());
        Assert.NotNull(workspace);

        var settingsPath = Path.Combine(Path.GetTempPath(), "prototype-studio-tests", Guid.NewGuid().ToString("N"), "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        File.WriteAllText(settingsPath, JsonSerializer.Serialize(new StudioSettings
        {
            LastWorkspace = workspace.RootPath,
        }));

        var viewModel = new MainWindowViewModel(new SettingsService(settingsPath));
        try
        {
            await viewModel.InitializeAsync();

            Assert.Contains(viewModel.FilteredPrototypes, record => record.Category == PrototypeCategory.Clothing);
            Assert.All(viewModel.FilteredPrototypes, record => Assert.Equal(PrototypeCategory.Clothing, record.Category));
            var coat = viewModel.FilteredPrototypes.FirstOrDefault(record => record.Id == "ClothingOuterCoatSoviet");
            Assert.NotNull(coat);

            viewModel.SelectedPrototype = coat;
            await viewModel.SelectionTask;

            Assert.Equal("ClothingOuterCoatSoviet", viewModel.DetailId);
            Assert.NotEmpty(viewModel.Assets);
            Assert.Contains(viewModel.Assets, asset => asset.IsOk);
            Assert.NotEmpty(viewModel.QuickFields);
            Assert.Contains("ClothingOuterCoatSoviet", viewModel.YamlText);

            viewModel.SelectedCategory = viewModel.Categories.First(category => category.Category == null);
            var gun = viewModel.FilteredPrototypes.First(record => record.Id == "PSWeaponMinigun");
            viewModel.SelectedPrototype = gun;
            await viewModel.SelectionTask;
            Assert.Contains(viewModel.QuickFields, field => field.Label == "Gun.fireRate");
            Assert.Contains(viewModel.QuickFields, field => field.Label == "BallisticAmmoProvider.proto");
            Assert.Contains(viewModel.Assets, asset => asset.IsOk);

            var melee = viewModel.FilteredPrototypes.First(record => record.Id == "WhipPink");
            viewModel.SelectedPrototype = melee;
            await viewModel.SelectionTask;
            Assert.Contains(viewModel.QuickFields, field => field.Label == "MeleeWeapon.range");

            var projectile = viewModel.FilteredPrototypes.First(record => record.Id == "BulletEnergyGunMagnum");
            viewModel.SelectedPrototype = projectile;
            await viewModel.SelectionTask;
            Assert.Contains(viewModel.QuickFields, field => field.Label == "Projectile.impactEffect");
        }
        finally
        {
            viewModel.Dispose();
        }
    }

    [AvaloniaFact]
    public async Task CreatesAClothingVariantThroughTheAppViewModel()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_PS/Clothing/source.yml", """
            - type: entity
              id: SourceCoat
              name: source coat
              components:
              - type: Sprite
                sprite: _PS/Test/coat.rsi
              - type: Clothing
                sprite: _PS/Test/coat.rsi
                slots: [OUTERCLOTHING]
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
            var source = viewModel.FilteredPrototypes.Single(record => record.Id == "SourceCoat");
            viewModel.SelectedPrototype = source;
            await viewModel.SelectionTask;

            viewModel.VariantId = "VariantCoat";
            viewModel.VariantName = "variant coat";
            viewModel.VariantDescription = "A variant created by the test.";
            viewModel.VariantDestination = "Resources/Prototypes/_PS/Clothing/variant.yml";
            viewModel.VariantCopyTextures = false;

            await viewModel.CreateVariantAsync();
            await viewModel.SelectionTask;

            var path = Path.Combine(workspace.Root, "Resources", "Prototypes", "_PS", "Clothing", "variant.yml");
            Assert.True(File.Exists(path));
            var yaml = File.ReadAllText(path);
            Assert.Contains("# prototype-studio: managed", yaml);
            Assert.Contains("# prototype-studio-source: SourceCoat", yaml);
            Assert.Contains("parent: SourceCoat", yaml);
            Assert.Contains("id: VariantCoat", yaml);
            Assert.Contains("variant coat", yaml);
            Assert.Equal("VariantCoat", viewModel.DetailId);
            Assert.True(viewModel.DetailIsManaged);
            Assert.Contains("SourceCoat", viewModel.DetailManagedLabel);
        }
        finally
        {
            viewModel.Dispose();
        }
    }

    [AvaloniaFact]
    public async Task DefaultVariantPathsStayUnderPsForUpstreamSources()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteRsi(
            "Objects/Test/upstream_coat.rsi",
            """{ "version": 1, "size": { "x": 32, "y": 32 }, "states": [ { "name": "icon" } ] }""",
            ("icon", Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAGklEQVR4nO3BAQEAAACCIP+vbkhAAQAAAO8GECAAARlDNO4AAAAASUVORK5CYII=")));
        workspace.WritePrototype("Entities/Objects/Test/upstream_coat.yml", """
            - type: entity
              id: UpstreamCoat
              name: upstream coat
              components:
              - type: Sprite
                sprite: Objects/Test/upstream_coat.rsi
              - type: Clothing
                sprite: Objects/Test/upstream_coat.rsi
                slots: [OUTERCLOTHING]
              - type: Item
                size: Normal
            """);

        var settingsPath = Path.Combine(Path.GetTempPath(), "prototype-studio-tests", Guid.NewGuid().ToString("N"), "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        File.WriteAllText(settingsPath, JsonSerializer.Serialize(new StudioSettings
        {
            LastWorkspace = workspace.Root,
            CopyTexturesByDefault = true,
        }));

        var viewModel = new MainWindowViewModel(new SettingsService(settingsPath));
        try
        {
            await viewModel.InitializeAsync();
            var source = viewModel.FilteredPrototypes.Single(record => record.Id == "UpstreamCoat");
            viewModel.SelectedPrototype = source;
            await viewModel.SelectionTask;

            Assert.StartsWith("Resources/Prototypes/_PS/", viewModel.VariantDestination);
            Assert.StartsWith("_PS/", viewModel.VariantRsiPath);
            Assert.True(viewModel.VariantCopyTextures);
        }
        finally
        {
            viewModel.Dispose();
        }
    }

    private sealed class TemporarySettings : IDisposable
    {
        private readonly string? _previous;
        public TemporarySettings()
        {
            _previous = Environment.GetEnvironmentVariable("PROTOTYPE_STUDIO_SETTINGS_PATH");
            var path = Path.Combine(Path.GetTempPath(), "prototype-studio-tests", Guid.NewGuid().ToString("N"), "settings.json");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            Environment.SetEnvironmentVariable("PROTOTYPE_STUDIO_SETTINGS_PATH", path);
        }

        public void Dispose()
        {
            Environment.SetEnvironmentVariable("PROTOTYPE_STUDIO_SETTINGS_PATH", _previous);
        }
    }
}
