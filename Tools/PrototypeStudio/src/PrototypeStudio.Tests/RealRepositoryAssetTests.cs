using PrototypeStudio.Core.Assets;
using PrototypeStudio.Core.Prototypes;
using PrototypeStudio.Core.Workspace;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class RealRepositoryAssetTests
{
    [Fact]
    public void ResolvesRepresentativeRealClothingGunsAndMelee()
    {
        var workspace = WorkspaceLocator.Find(Directory.GetCurrentDirectory());
        Assert.NotNull(workspace);

        var scan = PrototypeScanner.Scan(workspace);
        var resolver = new SpriteResolver(workspace, new InheritanceResolver(scan));

        var coat = scan.ById["ClothingOuterCoatSoviet"];
        Assert.Equal(PrototypeCategory.Clothing, coat.Category);
        var coatReferences = resolver.Resolve(coat);
        Assert.Contains(coatReferences, reference =>
            reference.Origin == "Sprite.sprite" &&
            reference.State == "icon" &&
            reference.IsOk);
        Assert.Contains(coatReferences, reference =>
            reference.State == "equipped-OUTERCLOTHING" &&
            reference.IsDerived &&
            reference.IsOk);

        var hat = scan.ById["ClothingHeadHatCJToque"];
        Assert.Contains(resolver.Resolve(hat), reference =>
            reference.State == "equipped-HELMET" &&
            reference.IsDerived &&
            reference.IsOk);

        var gun = scan.ById["PSWeaponMinigun"];
        Assert.Equal(PrototypeCategory.Gun, gun.Category);
        Assert.Contains(resolver.Resolve(gun), reference =>
            reference.Origin == "Sprite.layers[0]" &&
            reference.IsOk);

        var whip = scan.ById["WhipPink"];
        Assert.Equal(PrototypeCategory.Melee, whip.Category);

        // Energy pistols inherit a Clothing component for the belt slot.
        var phaser = scan.ById["NFWeaponEnergyPistolLaserPhaser"];
        Assert.Equal(PrototypeCategory.Gun, phaser.Category);

        var grenade = scan.ById["SmokeGrenade"];
        Assert.Equal(PrototypeCategory.Item, grenade.Category);
        var backpack = scan.ById["ClothingBackpackSatchel"];
        Assert.Equal(PrototypeCategory.Item, backpack.Category);
    }

    [Fact]
    public void RealRepositoryHasClothingGunsAndMelee()
    {
        var workspace = WorkspaceLocator.Find(Directory.GetCurrentDirectory());
        Assert.NotNull(workspace);

        var scan = PrototypeScanner.Scan(workspace);

        Assert.True(scan.Records.Count(r => r.Category == PrototypeCategory.Clothing) > 100);
        Assert.True(scan.Records.Count(r => r.Category == PrototypeCategory.Gun) > 50);
        Assert.True(scan.Records.Count(r => r.Category == PrototypeCategory.Melee) > 100);
        Assert.True(scan.Records.Count(r => r.Category == PrototypeCategory.Item) > 500);
    }
}
