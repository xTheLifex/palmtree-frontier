using PrototypeStudio.Core.Prototypes;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class PrototypeVariantServiceTests
{
    private const string Png32 = "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAGklEQVR4nO3BAQEAAACCIP+vbkhAAQAAAO8GECAAARlDNO4AAAAASUVORK5CYII=";

    [Fact]
    public void CreatesVariantWithCopiedTextures()
    {
        using var workspace = CreateWorkspace();
        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new PrototypeVariantService(workspace.Info, scan);

        var result = service.Create(new VariantRequest
        {
            Source = scan.ById["SourceCoat"],
            NewId = "VariantCoat",
            Name = "variant coat",
            Description = "A copied coat.",
            DestinationFile = "Resources/Prototypes/_PS/Clothing/variant.yml",
            CopyTextures = true,
            NewRsiPath = "_PS/Test/variant.rsi",
        }, backupDirectory: null);

        Assert.True(result.Ok, result.Error);
        Assert.True(File.Exists(result.FilePath));
        var yaml = File.ReadAllText(result.FilePath!);
        Assert.Contains("# prototype-studio: managed", yaml);
        Assert.Contains("# prototype-studio-source: SourceCoat", yaml);
        Assert.Contains("parent: SourceCoat", yaml);
        Assert.Contains("id: VariantCoat", yaml);
        Assert.Contains("name: variant coat", yaml);
        Assert.Contains("description: A copied coat.", yaml);
        Assert.Contains("sprite: _PS/Test/variant.rsi", yaml);
        Assert.Contains("- type: Sprite", yaml);
        Assert.Contains("- type: Clothing", yaml);

        var copied = Path.Combine(workspace.Info.TexturesPath, "_PS", "Test", "variant.rsi");
        Assert.True(File.Exists(Path.Combine(copied, "meta.json")));
        Assert.True(File.Exists(Path.Combine(copied, "icon.png")));

        Assert.True(PrototypeEditService.ValidateYaml(yaml, out var error), error);

        var rescanned = PrototypeScanner.Scan(workspace.Info);
        Assert.True(rescanned.ById["VariantCoat"].IsManaged);
        Assert.Equal("SourceCoat", rescanned.ById["VariantCoat"].ManagedSource);
    }

    [Fact]
    public void CreatesVariantsOfHitscanProjectileGunsAndMelee()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_PS/weapons.yml", """
            - type: entity
              id: BaseHitscanGun
              name: base hitscan gun
              components:
              - type: Gun
                fireRate: 4
              - type: HitscanBatteryAmmoProvider
                proto: TestHitscan
                fireCost: 10
              - type: Item
                size: Normal

            - type: entity
              id: BaseProjectileGun
              name: base projectile gun
              components:
              - type: Gun
                fireRate: 2
              - type: BallisticAmmoProvider
                proto: TestCartridge
                capacity: 10
              - type: Item
                size: Normal

            - type: entity
              id: BaseMelee
              name: base melee
              components:
              - type: MeleeWeapon
                range: 1.5
              - type: Item
                size: Small

            - type: entity
              id: BaseBullet
              name: base bullet
              components:
              - type: Projectile
                damage:
                  types:
                    Piercing: 10
            """);
        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new PrototypeVariantService(workspace.Info, scan);

        foreach (var (source, newId) in new[]
                 {
                     ("BaseHitscanGun", "VariantHitscanGun"),
                     ("BaseProjectileGun", "VariantProjectileGun"),
                     ("BaseMelee", "VariantMelee"),
                     ("BaseBullet", "VariantBullet"),
                 })
        {
            var result = service.Create(new VariantRequest
            {
                Source = scan.ById[source],
                NewId = newId,
                Name = newId,
                DestinationFile = $"Resources/Prototypes/_PS/Generated/{newId}.yml",
            }, backupDirectory: null);

            Assert.True(result.Ok, result.Error);
            Assert.Contains($"parent: {source}", File.ReadAllText(result.FilePath!));
        }
    }

    [Fact]
    public void RefusesTextureCopyWhenSourceUsesMultipleRsis()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteRsi(
            "_PS/Test/sprite.rsi",
            """{ "version": 1, "size": { "x": 32, "y": 32 }, "states": [ { "name": "icon" } ] }""",
            ("icon", Convert.FromBase64String(Png32)));
        workspace.WriteRsi(
            "_PS/Test/clothing.rsi",
            """{ "version": 1, "size": { "x": 32, "y": 32 }, "states": [ { "name": "icon" } ] }""",
            ("icon", Convert.FromBase64String(Png32)));
        workspace.WritePrototype("_PS/multi.yml", """
            - type: entity
              id: MultiRsiCoat
              components:
              - type: Sprite
                sprite: _PS/Test/sprite.rsi
              - type: Clothing
                sprite: _PS/Test/clothing.rsi
                slots: [OUTERCLOTHING]
            """);
        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new PrototypeVariantService(workspace.Info, scan);

        var result = service.Create(new VariantRequest
        {
            Source = scan.ById["MultiRsiCoat"],
            NewId = "CopiedCoat",
            Name = "copied coat",
            DestinationFile = "Resources/Prototypes/_PS/Generated/CopiedCoat.yml",
            CopyTextures = true,
            NewRsiPath = "_PS/Test/copied.rsi",
        }, backupDirectory: null);

        Assert.False(result.Ok);
        Assert.Contains("more than one RSI", result.Error);
    }

    [Fact]
    public void RefusesDestinationsOutsidePalmtreeFolders()
    {
        using var workspace = CreateWorkspace();
        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new PrototypeVariantService(workspace.Info, scan);

        var upstreamYaml = service.Create(new VariantRequest
        {
            Source = scan.ById["SourceCoat"],
            NewId = "UpstreamCoat",
            Name = "upstream coat",
            DestinationFile = "Resources/Prototypes/Entities/UpstreamCoat.yml",
        }, backupDirectory: null);

        Assert.False(upstreamYaml.Ok);
        Assert.Contains("_PS", upstreamYaml.Error);

        var upstreamRsi = service.Create(new VariantRequest
        {
            Source = scan.ById["SourceCoat"],
            NewId = "UpstreamRsiCoat",
            Name = "upstream rsi coat",
            DestinationFile = "Resources/Prototypes/_PS/Clothing/upstream-rsi.yml",
            CopyTextures = true,
            NewRsiPath = "Objects/Test/upstream.rsi",
        }, backupDirectory: null);

        Assert.False(upstreamRsi.Ok);
        Assert.Contains("_PS", upstreamRsi.Error);
    }

    [Fact]
    public void RejectsDuplicateIds()
    {
        using var workspace = CreateWorkspace();
        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new PrototypeVariantService(workspace.Info, scan);

        var result = service.Create(new VariantRequest
        {
            Source = scan.ById["SourceCoat"],
            NewId = "SourceCoat",
            Name = "duplicate",
            DestinationFile = "Resources/Prototypes/_PS/Clothing/duplicate.yml",
        }, backupDirectory: null);

        Assert.False(result.Ok);
        Assert.Contains("already exists", result.Error);
    }

    [Fact]
    public void AppendsToExistingFileAndKeepsComments()
    {
        using var workspace = CreateWorkspace();
        var existing = workspace.WritePrototype("_PS/Clothing/existing.yml", """
            # keep me
            - type: entity
              id: Existing
              name: existing
            """);
        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new PrototypeVariantService(workspace.Info, scan);

        var result = service.Create(new VariantRequest
        {
            Source = scan.ById["SourceCoat"],
            NewId = "AppendedCoat",
            Name = "appended coat",
            DestinationFile = existing,
        }, backupDirectory: null);

        Assert.True(result.Ok, result.Error);
        var yaml = File.ReadAllText(existing);
        Assert.Contains("# keep me", yaml);
        Assert.Contains("id: Existing", yaml);
        Assert.Contains("id: AppendedCoat", yaml);
        Assert.DoesNotContain("components:", yaml);
        Assert.True(PrototypeEditService.ValidateYaml(yaml, out var error), error);

        var rescanned = PrototypeScanner.Scan(workspace.Info);
        Assert.True(rescanned.ById["AppendedCoat"].IsManaged);
        Assert.Equal("SourceCoat", rescanned.ById["AppendedCoat"].ManagedSource);
    }

    private static TestWorkspace CreateWorkspace()
    {
        var workspace = new TestWorkspace();
        workspace.WriteRsi(
            "_PS/Test/coat.rsi",
            """
            {
              "version": 1,
              "license": "CC-BY-SA-3.0",
              "copyright": "Test",
              "size": { "x": 32, "y": 32 },
              "states": [ { "name": "icon" } ]
            }
            """,
            ("icon", Convert.FromBase64String(Png32)));

        workspace.WritePrototype("_PS/Clothing/source.yml", """
            - type: entity
              id: SourceCoat
              name: source coat
              components:
              - type: Sprite
                sprite: _PS/Test/coat.rsi
              - type: Clothing
                sprite: _PS/Test/coat.rsi
                slots:
                - outerClothing
            """);

        return workspace;
    }
}
