using PrototypeStudio.Core.IO;
using PrototypeStudio.Core.Prototypes;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class PrototypeEditServiceTests
{
    [Fact]
    public void EditsNameAndCreatesBackup()
    {
        using var workspace = new TestWorkspace();
        var file = workspace.WritePrototype("_PS/Clothing/edit.yml", """
            # comment
            - type: entity
              id: EditCoat
              name: old coat
              description: old description
              components:
              - type: Clothing
                slots:
                - outerClothing
            """);
        var backupRoot = Path.Combine(workspace.Root, "backups");
        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new PrototypeEditService(workspace.Info);

        var result = service.EditTopLevel(scan.ById["EditCoat"], "new coat", "new description", null, backupRoot);

        Assert.True(result.Ok, result.Error);
        var text = File.ReadAllText(file);
        Assert.Contains("# comment", text);
        Assert.Contains("name: new coat", text);
        Assert.Contains("description: new description", text);
        Assert.False(File.Exists(file + ".prototype-studio.tmp"));
        Assert.NotNull(result.BackupPath);
        Assert.True(File.Exists(result.BackupPath));
        Assert.Contains("name: old coat", File.ReadAllText(result.BackupPath!));
    }

    [Fact]
    public void EditsMultipleComponentFieldsInOneSave()
    {
        using var workspace = new TestWorkspace();
        var file = workspace.WritePrototype("_PS/gun.yml", """
            - type: entity
              id: TestGun
              name: test gun
              components:
              - type: Gun
                fireRate: 2
              - type: BallisticAmmoProvider
                proto: CartridgeTest
                capacity: 10
              - type: Clothing
                slots: [HEAD]
            """);
        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new PrototypeEditService(workspace.Info);

        var result = service.EditComponentFields(scan.ById["TestGun"], new[]
        {
            new ComponentScalarEdit { ComponentType = "Gun", Field = "fireRate", Value = "5.5" },
            new ComponentScalarEdit { ComponentType = "BallisticAmmoProvider", Field = "capacity", Value = "30" },
            new ComponentScalarEdit { ComponentType = "Clothing", Field = "quickEquip", Value = "false" },
        }, null);

        Assert.True(result.Ok, result.Error);
        var text = File.ReadAllText(file);
        Assert.Contains("fireRate: 5.5", text);
        Assert.Contains("capacity: 30", text);
        Assert.Contains("quickEquip: false", text);
        Assert.True(PrototypeEditService.ValidateYaml(text, out var error), error);
    }

    [Fact]
    public void RefusesToOverwriteAChangedFile()
    {
        using var workspace = new TestWorkspace();
        var file = workspace.WritePrototype("_PS/test.yml", "- type: entity\n  id: Test\n  name: old\n");
        var files = new PrototypeFileService();
        var original = files.Read(file);

        File.WriteAllText(file, "- type: entity\n  id: Test\n  name: changed elsewhere\n");

        var result = files.Save(workspace.Info, file, "- type: entity\n  id: Test\n  name: mine\n", original.HasBom, original.Hash, null);

        Assert.False(result.Ok);
        Assert.Contains("changed on disk", result.Error);
        Assert.Contains("changed elsewhere", File.ReadAllText(file));
    }

    [Fact]
    public void NoOpEditDoesNotWriteOrBackup()
    {
        using var workspace = new TestWorkspace();
        var file = workspace.WritePrototype("_PS/test.yml", "- type: entity\n  id: Test\n  name: same\n");
        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new PrototypeEditService(workspace.Info);

        var result = service.EditTopLevel(scan.ById["Test"], "same", null, null, Path.Combine(workspace.Root, "backups"));

        Assert.True(result.Ok, result.Error);
        Assert.Null(result.BackupPath);
        Assert.False(Directory.Exists(Path.Combine(workspace.Root, "backups")));
    }

    [Fact]
    public void RejectsInvalidYamlOnDirectSave()
    {
        using var workspace = new TestWorkspace();
        var file = workspace.WritePrototype("_PS/test.yml", "- type: entity\n  id: Test\n  name: valid\n");
        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new PrototypeEditService(workspace.Info);

        var result = service.SaveYaml(scan.ById["Test"], "- type: entity\n  id: [unclosed\n", null);

        Assert.False(result.Ok);
        Assert.Contains("valid", File.ReadAllText(file));
    }
}
