using PrototypeStudio.Core.Assets;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class RsiReaderTests
{
    private const string Transparent32 = "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAGklEQVR4nO3BAQEAAACCIP+vbkhAAQAAAO8GECAAARlDNO4AAAAASUVORK5CYII=";
    private const string Transparent32x128 = "iVBORw0KGgoAAAANSUhEUgAAACAAAACACAYAAABqZmsaAAAAJklEQVR4nO3BAQEAAACCIP+vbkhAAQAAAAAAAAAAAAAAAAAAAO8GQIAAAfnHrWYAAAAASUVORK5CYII=";
    private const string Transparent64 = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAJ0lEQVR4nO3BAQ0AAADCoPdPbQ43oAAAAAAAAAAAAAAAAAAAAIB3A0BAAAGP8slRAAAAAElFTkSuQmCC";

    [Fact]
    public void ReadsStatesAndComputesVerticalDirectionLayout()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteRsi(
            "_PS/Test/coat.rsi",
            """
            {
              "version": 1,
              "license": "CC-BY-SA-3.0",
              "copyright": "Test",
              "size": { "x": 32, "y": 32 },
              "states": [
                { "name": "icon", "directions": 1 },
                { "name": "equipped-OUTERCLOTHING", "directions": 4 }
              ]
            }
            """,
            ("icon", Convert.FromBase64String(Transparent32)),
            ("equipped-OUTERCLOTHING", Convert.FromBase64String(Transparent32x128)));

        var rsi = RsiReader.TryLoad(workspace.Info, "_PS/Test/coat.rsi");

        Assert.NotNull(rsi);
        Assert.Equal("CC-BY-SA-3.0", rsi.Metadata.License);
        Assert.Equal(2, rsi.States.Count);

        var equipped = rsi.FindState("equipped-OUTERCLOTHING");
        Assert.NotNull(equipped);
        Assert.Equal(4, equipped.Directions);
        Assert.Equal(4, equipped.FrameCount);
        Assert.Equal(1, equipped.Columns);
        Assert.Equal(4, equipped.Rows);
        Assert.Equal(4, equipped.Frames.Count);
        Assert.Equal(0, equipped.Frames[0].Y);
        Assert.Equal(32, equipped.Frames[1].Y);
        Assert.Equal(96, equipped.Frames[3].Y);
        Assert.Empty(rsi.Issues);
    }

    [Fact]
    public void ReadsGridLayoutRowMajor()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteRsi(
            "_PS/Test/grid.rsi",
            """
            {
              "version": 1,
              "size": { "x": 32, "y": 32 },
              "states": [
                { "name": "equipped", "directions": 4 }
              ]
            }
            """,
            ("equipped", Convert.FromBase64String(Transparent64)));

        var state = RsiReader.TryLoad(workspace.Info, "_PS/Test/grid.rsi")!.FindState("equipped");

        Assert.NotNull(state);
        Assert.Equal(2, state.Columns);
        Assert.Equal(2, state.Rows);
        Assert.Equal((0, 0), (state.Frames[0].X, state.Frames[0].Y));
        Assert.Equal((32, 0), (state.Frames[1].X, state.Frames[1].Y));
        Assert.Equal((0, 32), (state.Frames[2].X, state.Frames[2].Y));
        Assert.Equal((32, 32), (state.Frames[3].X, state.Frames[3].Y));
    }

    [Fact]
    public void ReportsMissingPngAndBadDimensions()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteRsi(
            "_PS/Test/broken.rsi",
            """
            {
              "version": 1,
              "size": { "x": 32, "y": 32 },
              "states": [
                { "name": "missing" },
                { "name": "bad", "directions": 4 }
              ]
            }
            """,
            ("bad", Convert.FromBase64String(Transparent32)));

        var rsi = RsiReader.TryLoad(workspace.Info, "_PS/Test/broken.rsi");

        Assert.NotNull(rsi);
        Assert.Contains(rsi.Issues, issue => issue.Contains("Missing image", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(rsi.Issues, issue => issue.Contains("needs 4 frames", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void NormalizesTexturePaths()
    {
        Assert.Equal("_PS/Test/coat.rsi", SpritePath.NormalizeRsiPath("/Textures/_PS/Test/coat.rsi"));
        Assert.Equal("_PS/Test/coat.rsi", SpritePath.NormalizeRsiPath("Textures/_PS/Test/coat.rsi"));
        Assert.Equal("_PS/Test/coat.rsi", SpritePath.NormalizeRsiPath("_PS\\Test\\coat.rsi"));
        Assert.Null(SpritePath.NormalizeRsiPath("   "));
    }
}
