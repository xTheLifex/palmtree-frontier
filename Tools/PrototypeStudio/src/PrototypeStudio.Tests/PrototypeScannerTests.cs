using PrototypeStudio.Core.Prototypes;
using PrototypeStudio.Core.Workspace;
using Xunit;
using Xunit.Abstractions;

namespace PrototypeStudio.Tests;

public sealed class PrototypeScannerTests
{
    private readonly ITestOutputHelper _output;

    public PrototypeScannerTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void ScansCategoriesParentsAndComponents()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_PS/Clothing/test.yml", """
            # A comment that must survive edits.
            - type: entity
              abstract: true
              id: BaseTestCoat
              name: base test coat
              components:
              - type: Sprite
                sprite: _PS/Test/base.rsi
              - type: Clothing
                slots:
                - outerClothing
              - type: Item
                size: Normal

            - type: entity
              parent: BaseTestCoat
              id: TestCoat
              name: test coat
              description: A coat.
              components:
              - type: Clothing
                sprite: _PS/Test/coat.rsi
            """);
        workspace.WritePrototype("_PS/Guns/test.yml", """
            - type: entity
              id: TestGun
              name: test gun
              components:
              - type: Gun
                fireRate: 2
              - type: Item
                size: Normal
              - type: Sprite
                sprite: Objects/Weapons/Guns/test.rsi
            """);
        workspace.WritePrototype("_PS/Melee/test.yml", """
            - type: entity
              id: TestMelee
              name: test sword
              components:
              - type: MeleeWeapon
                damage:
                  types:
                    Slash: 10
              - type: Item
                size: Normal
            """);
        workspace.WritePrototype("_PS/Projectiles/test.yml", """
            - type: entity
              id: TestProjectile
              name: test bullet
              components:
              - type: Projectile
                damage:
                  types:
                    Piercing: 10
            """);
        workspace.WritePrototype("_PS/Items/test.yml", """
            - type: entity
              id: TestItem
              name: test item
              components:
              - type: Item
                size: Small
            """);

        var result = PrototypeScanner.Scan(workspace.Info);

        Assert.Equal(6, result.Records.Count);
        Assert.True(result.ById.ContainsKey("TestCoat"));
        Assert.Equal(PrototypeCategory.Clothing, result.ById["TestCoat"].Category);
        Assert.Equal(PrototypeCategory.Gun, result.ById["TestGun"].Category);
        Assert.Equal(PrototypeCategory.Melee, result.ById["TestMelee"].Category);
        Assert.Equal(PrototypeCategory.Projectile, result.ById["TestProjectile"].Category);
        Assert.Equal(PrototypeCategory.Item, result.ById["TestItem"].Category);
        Assert.Equal(new[] { "BaseTestCoat" }, result.ById["TestCoat"].Parents);
        Assert.Contains("Clothing", result.ById["TestCoat"].Components.Keys);
        Assert.True(result.ById["TestCoat"].Line > 1);
        Assert.Empty(result.Duplicates);
    }

    [Fact]
    public void CategoryIncludesInheritedComponents()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_PS/melee.yml", """
            - type: entity
              abstract: true
              id: BaseTestMelee
              components:
              - type: MeleeWeapon
                range: 1.5
              - type: Item
                size: Normal

            - type: entity
              parent: BaseTestMelee
              id: ChildTestMelee
              name: child melee
              components:
              - type: Sprite
                sprite: _PS/Test/melee.rsi
            """);

        var result = PrototypeScanner.Scan(workspace.Info);

        Assert.Equal(PrototypeCategory.Melee, result.ById["ChildTestMelee"].Category);
    }

    [Fact]
    public void DetectsPrototypeStudioMarkersPerEntity()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_PS/managed.yml", """
            # prototype-studio: managed
            # prototype-studio-source: SourceCoat
            - type: entity
              id: ManagedCoat
              name: managed coat
              components:
              - type: Clothing
                slots: [OUTERCLOTHING]
              - type: Item
                size: Normal

            - type: entity
              id: ManualCoat
              name: manual coat
              components:
              - type: Clothing
                slots: [OUTERCLOTHING]
              - type: Item
                size: Normal
            """);

        var result = PrototypeScanner.Scan(workspace.Info);

        Assert.True(result.ById["ManagedCoat"].IsManaged);
        Assert.Equal("SourceCoat", result.ById["ManagedCoat"].ManagedSource);
        Assert.False(result.ById["ManualCoat"].IsManaged);
        Assert.Null(result.ById["ManualCoat"].ManagedSource);
    }

    [Fact]
    public void BeltAndBackWearablesAreItemsNotClothes()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_PS/wearables.yml", """
            - type: entity
              id: BeltGrenade
              name: belt grenade
              components:
              - type: Clothing
                slots: [BELT]
              - type: Item
                size: Small

            - type: entity
              id: BackpackThing
              name: backpack thing
              components:
              - type: Clothing
                slots: [BACK]
              - type: Item
                size: Normal

            - type: entity
              id: RealHat
              name: real hat
              components:
              - type: Clothing
                slots: [HEAD]
              - type: Item
                size: Small
            """);

        var result = PrototypeScanner.Scan(workspace.Info);

        Assert.Equal(PrototypeCategory.Item, result.ById["BeltGrenade"].Category);
        Assert.Equal(PrototypeCategory.Item, result.ById["BackpackThing"].Category);
        Assert.Equal(PrototypeCategory.Clothing, result.ById["RealHat"].Category);
    }

    [Fact]
    public void WeaponsWithClothingComponentsStayGuns()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_PS/gun.yml", """
            - type: entity
              id: BeltPistol
              name: belt pistol
              components:
              - type: Gun
                fireRate: 2
              - type: Clothing
                slots: [BELT]
              - type: Item
                size: Small
            """);

        var result = PrototypeScanner.Scan(workspace.Info);

        Assert.Equal(PrototypeCategory.Gun, result.ById["BeltPistol"].Category);
    }

    [Fact]
    public void DetectsDuplicateIds()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("a.yml", "- type: entity\n  id: Duplicate\n  name: one\n");
        workspace.WritePrototype("b.yml", "- type: entity\n  id: Duplicate\n  name: two\n");

        var result = PrototypeScanner.Scan(workspace.Info);

        Assert.Single(result.Duplicates);
        Assert.Equal(2, result.Duplicates[0].Records.Count);
        Assert.Equal("one", result.ById["Duplicate"].Name);
    }

    [Fact]
    public void ScansTheRealRepositoryHeadlessly()
    {
        var workspace = WorkspaceLocator.Find(Directory.GetCurrentDirectory());
        Assert.NotNull(workspace);

        var result = PrototypeScanner.Scan(workspace);

        _output.WriteLine($"Scanned {result.Records.Count} prototypes in {result.Elapsed.TotalSeconds:0.00}s");
        _output.WriteLine($"Clothing: {result.Records.Count(r => r.Category == PrototypeCategory.Clothing)}");
        _output.WriteLine($"Guns: {result.Records.Count(r => r.Category == PrototypeCategory.Gun)}");
        _output.WriteLine($"Melee: {result.Records.Count(r => r.Category == PrototypeCategory.Melee)}");
        _output.WriteLine($"Items: {result.Records.Count(r => r.Category == PrototypeCategory.Item)}");

        Assert.True(result.Records.Count > 3000, $"Expected a full repository, got {result.Records.Count} prototypes.");
        Assert.True(result.Records.Count(r => r.Category == PrototypeCategory.Clothing) > 50);
        Assert.True(result.Records.Count(r => r.Category == PrototypeCategory.Gun) > 10);
        Assert.True(result.Records.Count(r => r.Category == PrototypeCategory.Melee) > 10);
    }
}
