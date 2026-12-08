using PrototypeStudio.Core.Assets;
using PrototypeStudio.Core.Workspace;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class WorkspaceLocatorTests
{
    [Fact]
    public void FindWalksUpFromNestedDirectory()
    {
        using var workspace = new TestWorkspace();
        var nested = Path.Combine(workspace.Root, "Tools", "Some", "Nested");
        Directory.CreateDirectory(nested);

        var found = WorkspaceLocator.Find(nested);

        Assert.NotNull(found);
        Assert.Equal(workspace.Root, found.RootPath, ignoreCase: false);
    }

    [Fact]
    public void RejectsDirectoryWithoutMarkers()
    {
        using var workspace = new TestWorkspace();
        Directory.Delete(Path.Combine(workspace.Root, "Content.Shared"), recursive: true);

        Assert.Null(WorkspaceLocator.Find(workspace.Root));
    }

    [Fact]
    public void PathContainmentIsStrict()
    {
        using var workspace = new TestWorkspace();
        var prototypes = Path.Combine(workspace.Info.PrototypesPath, "a.yml");
        Assert.True(workspace.Info.IsInsidePrototypes(prototypes));
        Assert.False(workspace.Info.IsInsideTextures(prototypes));
        Assert.False(workspace.Info.IsInsidePrototypes(workspace.Info.PrototypesPath + "-other"));
    }
}
