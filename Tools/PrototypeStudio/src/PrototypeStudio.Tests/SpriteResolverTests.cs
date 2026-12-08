using PrototypeStudio.Core.Assets;
using PrototypeStudio.Core.Prototypes;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class SpriteResolverTests
{
    private const string Png32 = "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAGklEQVR4nO3BAQEAAACCIP+vbkhAAQAAAO8GECAAARlDNO4AAAAASUVORK5CYII=";
    private const string Png32x128 = "iVBORw0KGgoAAAANSUhEUgAAACAAAACACAYAAABqZmsaAAAAJklEQVR4nO3BAQEAAACCIP+vbkhAAQAAAAAAAAAAAAAAAAAAAO8GQIAAAfnHrWYAAAAASUVORK5CYII=";

    [Fact]
    public void ResolvesInheritedClothingAndDerivedEquippedState()
    {
        using var workspace = CreateWorkspace();
        var scan = PrototypeScanner.Scan(workspace.Info);
        var inheritance = new InheritanceResolver(scan);
        var resolver = new SpriteResolver(workspace.Info, inheritance);

        var child = scan.ById["ChildCoat"];
        var references = resolver.Resolve(child);

        Assert.Contains(references, reference =>
            reference.Origin == "Sprite.sprite" &&
            reference.State == "icon" &&
            reference.IsOk);
        Assert.Contains(references, reference =>
            reference.ComponentType == "Clothing" &&
            reference.State == "equipped-OUTERCLOTHING" &&
            reference.IsDerived &&
            reference.IsOk);
    }

    [Fact]
    public void ExplicitClothingVisualsOverrideDerivedState()
    {
        using var workspace = CreateWorkspace();
        var scan = PrototypeScanner.Scan(workspace.Info);
        var resolver = new SpriteResolver(workspace.Info, new InheritanceResolver(scan));

        var references = resolver.Resolve(scan.ById["VisualCoat"]);

        var visual = Assert.Single(references, reference => reference.ComponentType == "Clothing");
        Assert.Equal("clothingVisuals.outerClothing[0]", visual.Origin);
        Assert.Equal("custom-state", visual.State);
        Assert.False(visual.IsDerived);
        Assert.True(visual.IsOk);
    }

    [Fact]
    public void ResolvesItemInhandDefaultsAndSpriteLayers()
    {
        using var workspace = CreateWorkspace();
        var scan = PrototypeScanner.Scan(workspace.Info);
        var resolver = new SpriteResolver(workspace.Info, new InheritanceResolver(scan));

        var itemReferences = resolver.Resolve(scan.ById["TestItem"]);
        Assert.Contains(itemReferences, reference => reference.State == "inhand-left" && reference.IsDerived && reference.IsOk);
        Assert.Contains(itemReferences, reference => reference.State == "inhand-right" && reference.IsDerived && reference.IsOk);

        var gunReferences = resolver.Resolve(scan.ById["TestGun"]);
        Assert.Contains(gunReferences, reference => reference.Origin == "Sprite.layers[1]" && reference.State == "bolt" && reference.IsOk);
    }

    private static TestWorkspace CreateWorkspace()
    {
        var workspace = new TestWorkspace();
        workspace.WriteRsi(
            "_PS/Test/coat.rsi",
            """
            {
              "version": 1,
              "size": { "x": 32, "y": 32 },
              "states": [
                { "name": "icon" },
                { "name": "equipped-OUTERCLOTHING", "directions": 4 },
                { "name": "custom-state" },
                { "name": "inhand-left" },
                { "name": "inhand-right" }
              ]
            }
            """,
            ("icon", Convert.FromBase64String(Png32)),
            ("equipped-OUTERCLOTHING", Convert.FromBase64String(Png32x128)),
            ("custom-state", Convert.FromBase64String(Png32)),
            ("inhand-left", Convert.FromBase64String(Png32)),
            ("inhand-right", Convert.FromBase64String(Png32)));

        workspace.WriteRsi(
            "_PS/Test/bolt.rsi",
            """
            {
              "version": 1,
              "size": { "x": 32, "y": 32 },
              "states": [ { "name": "bolt" } ]
            }
            """,
            ("bolt", Convert.FromBase64String(Png32)));

        workspace.WritePrototype("_PS/Clothing/test.yml", """
            - type: entity
              abstract: true
              id: BaseCoat
              name: base coat
              components:
              - type: Sprite
                sprite: _PS/Test/coat.rsi
              - type: Clothing
                slots:
                - outerClothing

            - type: entity
              parent: BaseCoat
              id: ChildCoat
              name: child coat

            - type: entity
              parent: BaseCoat
              id: VisualCoat
              name: visual coat
              components:
              - type: Clothing
                clothingVisuals:
                  outerClothing:
                  - state: custom-state
            """);

        workspace.WritePrototype("_PS/Items/test.yml", """
            - type: entity
              id: TestItem
              name: test item
              components:
              - type: Sprite
                sprite: _PS/Test/coat.rsi
              - type: Item
                size: Small

            - type: entity
              id: TestGun
              name: test gun
              components:
              - type: Sprite
                sprite: _PS/Test/coat.rsi
                layers:
                - state: icon
                - state: bolt
                  sprite: _PS/Test/bolt.rsi
              - type: Item
                sprite: _PS/Test/coat.rsi
              - type: Gun
                fireRate: 2
            """);

        return workspace;
    }
}
