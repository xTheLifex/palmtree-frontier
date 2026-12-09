using PrototypeStudio.Core.Assets;
using PrototypeStudio.Core.Prototypes;
using PrototypeStudio.Core.Workspace;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class MarkingTests
{
    [Fact]
    public void ScansMarkingsSpeciesAndBaseSprites()
    {
        var workspace = WorkspaceLocator.Find(Directory.GetCurrentDirectory());
        Assert.NotNull(workspace);

        var scan = PrototypeScanner.Scan(workspace);

        Assert.True(scan.Markings.Count > 2000, $"Only {scan.Markings.Count} markings found.");
        Assert.True(scan.Species.Count > 20);
        Assert.True(scan.SpeciesBaseSprites.Count > 15);
        Assert.True(scan.HumanoidBaseSprites.Count > 100);

        var ear = scan.MarkingsById["VulpEar"];
        Assert.Equal("HeadTop", ear.Category);
        Assert.Equal(2, ear.Sprites.Count);
        Assert.True(ear.Sprites.All(sprite => sprite.RsiPath.Contains("ear_markings", StringComparison.Ordinal)));

        var genital = scan.MarkingsById["PSGenitalBreasts0"];
        Assert.True(genital.IsGenital);
        Assert.True(genital.Hidden);
        Assert.NotEmpty(genital.Layering);

        var human = scan.SpeciesById["Human"];
        Assert.Equal("MobHumanSprites", human.SpriteSet);
        Assert.Contains("BasicHumanlike", human.Kind);

        var humanSprites = scan.SpeciesBaseSprites["MobHumanSprites"];
        Assert.Equal("MobHumanTorso", humanSprites.Sprites["Chest"]);
        var torso = scan.HumanoidBaseSprites["MobHumanTorso"];
        Assert.NotNull(torso.BaseSprite);
        Assert.Equal("Mobs/Species/Human/parts.rsi", torso.BaseSprite!.RsiPath);
    }

    [Fact]
    public void CreatesMarkingsUnderPsAndRejectsUpstreamDestinations()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteRsi(
            "_PS/Test/marking.rsi",
            """{ "version": 1, "size": { "x": 32, "y": 32 }, "states": [ { "name": "icon" } ] }""",
            ("icon", Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAGklEQVR4nO3BAQEAAACCIP+vbkhAAQAAAO8GECAAARlDNO4AAAAASUVORK5CYII=")));
        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new MarkingEditService(workspace.Info, scan);

        var created = service.Create(new MarkingCreateRequest
        {
            Id = "TestMarking",
            Category = "Chest",
            BodyPart = "Chest",
            RsiPath = "_PS/Test/marking.rsi",
            State = "icon",
            SpeciesRestrictions = new[] { "Human" },
            KindAllowance = new[] { "BasicHumanlike" },
            DestinationFile = "Resources/Prototypes/_PS/Markings/Generated/TestMarking.yml",
        }, null);

        Assert.True(created.Ok, created.Error);
        Assert.True(File.Exists(created.FilePath));
        var rescanned = PrototypeScanner.Scan(workspace.Info);
        Assert.True(rescanned.MarkingsById.ContainsKey("TestMarking"));
        Assert.True(rescanned.MarkingsById["TestMarking"].IsManaged);

        var editedText = File.ReadAllText(created.FilePath!)
            .Replace("markingCategory: Chest", "markingCategory: Head", StringComparison.Ordinal);
        var saved = service.SaveYaml(rescanned.MarkingsById["TestMarking"], editedText, null);
        Assert.True(saved.Ok, saved.Error);
        var edited = PrototypeScanner.Scan(workspace.Info);
        Assert.Equal("Head", edited.MarkingsById["TestMarking"].Category);

        var rejected = service.Create(new MarkingCreateRequest
        {
            Id = "UpstreamMarking",
            Category = "Chest",
            BodyPart = "Chest",
            RsiPath = "_PS/Test/marking.rsi",
            State = "icon",
            DestinationFile = "Resources/Prototypes/Entities/UpstreamMarking.yml",
        }, null);

        Assert.False(rejected.Ok);
        Assert.Contains("_PS", rejected.Error);
    }

    [Fact]
    public void ClonesAFullMarkingAndMarksItManaged()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteRsi(
            "_PS/Test/clone.rsi",
            """{ "version": 1, "size": { "x": 32, "y": 32 }, "states": [ { "name": "one" }, { "name": "two" } ] }""",
            ("one", Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAGklEQVR4nO3BAQEAAACCIP+vbkhAAQAAAO8GECAAARlDNO4AAAAASUVORK5CYII=")),
            ("two", Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAGklEQVR4nO3BAQEAAACCIP+vbkhAAQAAAO8GECAAARlDNO4AAAAASUVORK5CYII=")));
        workspace.WritePrototype("_PS/Markings/source.yml", """
            - type: marking
              id: SourceMarking
              bodyPart: Chest
              markingCategory: Chest
              layering:
                one: TailBehind
              colorLinks:
                two: one
              sprites:
              - sprite: _PS/Test/clone.rsi
                state: one
              - sprite: _PS/Test/clone.rsi
                state: two
            """);

        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new MarkingEditService(workspace.Info, scan);
        var result = service.Clone(
            scan.MarkingsById["SourceMarking"],
            "ClonedMarking",
            "Resources/Prototypes/_PS/Markings/Generated/ClonedMarking.yml",
            null);

        Assert.True(result.Ok, result.Error);
        var text = File.ReadAllText(result.FilePath!);
        Assert.Contains("layering:", text);
        Assert.Contains("colorLinks:", text);
        Assert.Contains("state: two", text);
        Assert.Contains("# prototype-studio: managed", text);

        var rescanned = PrototypeScanner.Scan(workspace.Info);
        var clone = rescanned.MarkingsById["ClonedMarking"];
        Assert.True(clone.IsManaged);
        Assert.Equal("SourceMarking", clone.ManagedSource);
        Assert.Equal(2, clone.Sprites.Count);
        Assert.Equal("TailBehind", clone.Layering["one"]);
    }

    [Fact]
    public void BuildsLayeredPreviewForSpeciesAndMarking()
    {
        var workspace = WorkspaceLocator.Find(Directory.GetCurrentDirectory());
        Assert.NotNull(workspace);
        var scan = PrototypeScanner.Scan(workspace);
        var builder = new MarkingPreviewBuilder();

        var plan = builder.Build(
            scan,
            scan.SpeciesById["Vulpkanin"],
            scan.MarkingsById["VulpEar"],
            Array.Empty<MarkingSelection>(),
            RgbaColor.Parse("#DE9696", RgbaColor.White),
            RgbaColor.Parse("#FF3366", RgbaColor.White));

        Assert.All(scan.Species, species =>
        {
            var basePlan = builder.Build(scan, species, null, Array.Empty<MarkingSelection>(),
                RgbaColor.Parse("#DE9696", RgbaColor.White), RgbaColor.White);
            Assert.NotEmpty(basePlan.Layers);
        });

        Assert.Contains(plan.Layers, layer => layer.IsBase && layer.Source == "MobVulpkaninTorso");
        Assert.Contains(plan.Layers, layer => layer.IsBase && layer.Source == "MobVulpkaninHead");
        Assert.Contains(plan.Layers, layer => !layer.IsBase && layer.Source == "VulpEar" && layer.Layer == "HeadTop");
        Assert.DoesNotContain(plan.Layers, layer => layer.Layer is "jumpsuit" or "outerClothing");

        var layered = builder.Build(
            scan,
            scan.SpeciesById["Vulpkanin"],
            scan.MarkingsById["PSGenitalBreasts0"],
            Array.Empty<MarkingSelection>(),
            RgbaColor.Parse("#985629", RgbaColor.White),
            RgbaColor.Parse("#FF5C8A", RgbaColor.White));
        Assert.Contains(layered.Layers, layer => layer.Layer == "Genital" && layer.Source == "PSGenitalBreasts0");
        Assert.Contains(layered.Layers, layer => layer.Layer == "TailBehind" && layer.Source == "PSGenitalBreasts0");
    }

    [Fact]
    public void PreviewsClothingGunsAndBackpacksOnACharacter()
    {
        var workspace = WorkspaceLocator.Find(Directory.GetCurrentDirectory());
        Assert.NotNull(workspace);
        var scan = PrototypeScanner.Scan(workspace);
        var builder = new MarkingPreviewBuilder();
        var human = scan.SpeciesById["Human"];
        var skin = RgbaColor.Parse("#DE9696", RgbaColor.White);

        var coat = builder.Build(scan, human, null, Array.Empty<MarkingSelection>(), skin,
            RgbaColor.White, scan.ById["ClothingOuterCoatSoviet"], includeInhand: false);
        Assert.Contains(coat.Layers, layer => layer.Layer == "outerClothing" && !layer.IsBase);
        Assert.DoesNotContain(coat.Layers, layer => layer.Layer == "LHand" && !layer.IsBase);

        var gun = builder.Build(scan, human, null, Array.Empty<MarkingSelection>(), skin,
            RgbaColor.White, scan.ById["PSWeaponMinigun"], includeInhand: true);
        Assert.Contains(gun.Layers, layer => layer.Layer == "LHand" && !layer.IsBase);
        Assert.Contains(gun.Layers, layer => layer.Layer == "RHand" && !layer.IsBase);

        var backpack = builder.Build(scan, human, null, Array.Empty<MarkingSelection>(), skin,
            RgbaColor.White, scan.ById["ClothingBackpackSatchel"], includeInhand: false);
        Assert.Contains(backpack.Layers, layer => layer.Layer == "back" && !layer.IsBase);
    }

    [Fact]
    public void ImportsCharacterReferenceWithoutGenitalsOrUnderwear()
    {
        var workspace = WorkspaceLocator.Find(Directory.GetCurrentDirectory());
        Assert.NotNull(workspace);
        var scan = PrototypeScanner.Scan(workspace);
        var path = Path.Combine(workspace.RootPath, ".ai", "workspace", "Droid.yml");
        Assert.True(File.Exists(path));

        var reference = CharacterProfileImporter.Import(File.ReadAllText(path), scan);

        Assert.Equal("Synth", reference.SpeciesId);
        Assert.Equal("Droid Template Character", reference.Name);
        Assert.Contains(reference.Markings, selection => selection.MarkingId == "CyberLimbsMarkingXionHead");
        Assert.DoesNotContain(reference.Markings, selection =>
            scan.MarkingsById[selection.MarkingId].IsGenital ||
            scan.MarkingsById[selection.MarkingId].IsUndergarment);
    }

    [Fact]
    public void FiltersGenitalAndUndergarmentMarkingsFromImportedProfiles()
    {
        var workspace = WorkspaceLocator.Find(Directory.GetCurrentDirectory());
        Assert.NotNull(workspace);
        var scan = PrototypeScanner.Scan(workspace);
        var yaml = """
            profile:
              name: Reference
              species: Vulpkanin
              appearance:
                skinColor: '#AA8866'
                markings:
                - markingId: VulpEar
                  markingColor: ['#FF0000', '#00FF00']
                - markingId: PSGenitalBreasts0
                  markingColor: ['#FFFFFF']
                - markingId: UndergarmentTopBinderAvali
                  markingColor: ['#FFFFFF']
            """;

        var reference = CharacterProfileImporter.Import(yaml, scan);

        Assert.Equal("Vulpkanin", reference.SpeciesId);
        Assert.Equal("Reference", reference.Name);
        Assert.Single(reference.Markings);
        Assert.Equal("VulpEar", reference.Markings[0].MarkingId);
        Assert.Equal(2, reference.Markings[0].Colors.Count);
    }
}
