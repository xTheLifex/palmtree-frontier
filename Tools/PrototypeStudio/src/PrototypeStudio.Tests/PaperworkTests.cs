using PrototypeStudio.Core.Prototypes;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class PaperworkTests
{
    private const string BasePaper = """
        - type: entity
          id: BasePaperTest
          abstract: true
          components:
          - type: Paper
          - type: PaperVisuals
            backgroundImagePath: "/Textures/Interface/Paper/paper_background_default.svg.96dpi.png"
            backgroundModulate: "#eaedde"
            headerImagePath: "/Textures/Interface/Paper/paper_heading_cargo_invoice.svg.96dpi.png"
            headerMargin: 0, 12, 0, 0
            contentImagePath: "/Textures/Interface/Paper/paper_content_lined.svg.96dpi.png"
            contentMargin: 16, 16, 16, 16
        """;

    [Fact]
    public void ScansPaperTemplatesAndResolvesInheritedVisuals()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_NF/Catalog/Fills/Paper/forms_test.yml", BasePaper + """


            - type: entity
              id: TestForm
              parent: BasePaperTest
              name: test form
              components:
              - type: Paper
                content: |2
                  hello
                  world

            """);

        var scan = PrototypeScanner.Scan(workspace.Info);
        var papers = PaperScanner.Scan(workspace.Info, scan);

        var form = papers.PapersById["TestForm"];
        Assert.Equal("test form", form.DisplayName);
        Assert.Equal("hello\nworld\n", form.Content);
        Assert.True(form.ContentIsLocal);
        Assert.Equal("Paper forms", form.Group);
        Assert.Equal("/Textures/Interface/Paper/paper_background_default.svg.96dpi.png", form.Visuals.BackgroundImagePath);
        Assert.Equal("/Textures/Interface/Paper/paper_heading_cargo_invoice.svg.96dpi.png", form.Visuals.HeaderImagePath);
        Assert.Equal(16, form.Visuals.ContentMargin.Left);
        Assert.Equal(12, form.Visuals.HeaderMargin.Top);

        var basePaper = papers.PapersById["BasePaperTest"];
        Assert.False(basePaper.ContentIsLocal);
        Assert.False(basePaper.HasContent);
    }

    [Fact]
    public void SavesMultilineContentAsABlockScalarAndPreservesSiblings()
    {
        using var workspace = new TestWorkspace();
        var file = workspace.WritePrototype("_PS/Paperwork/paper.yml", """
            - type: entity
              id: ManualPaper
              parent: BasePaperTest
              name: manual paper

            # prototype-studio: managed
            # prototype-studio-source: ManualPaper
            - type: entity
              id: ManagedPaper
              parent: BasePaperTest
              name: managed paper
              components:
              - type: Paper
                content: |2
                  old content
            """);
        var backupDirectory = Path.Combine(workspace.Root, "backups");

        var scan = PrototypeScanner.Scan(workspace.Info);
        var papers = PaperScanner.Scan(workspace.Info, scan);
        var paper = papers.PapersById["ManagedPaper"];
        var service = new PaperEditService(workspace.Info);
        var result = service.SaveContent(paper, "new line one\nnew line two\n", allowUnmanaged: false, backupDirectory);

        Assert.True(result.Ok, result.Error);
        Assert.NotNull(result.BackupPath);
        var text = File.ReadAllText(file);
        Assert.Contains("content: |2", text);
        Assert.Contains("new line one", text);
        Assert.Contains("new line two", text);
        Assert.Contains("ManualPaper", text);
        Assert.DoesNotContain("old content", text);

        var rescanned = PaperScanner.Scan(workspace.Info, PrototypeScanner.Scan(workspace.Info));
        Assert.Equal("new line one\nnew line two\n", rescanned.PapersById["ManagedPaper"].Content);
    }

    [Fact]
    public void SavesContentWithoutATrailingNewline()
    {
        using var workspace = new TestWorkspace();
        var file = workspace.WritePrototype("_PS/Paperwork/paper.yml", """
            # prototype-studio: managed
            - type: entity
              id: ManagedPaper
              parent: BasePaperTest
              components:
              - type: Paper
                content: old
            """);

        var scan = PrototypeScanner.Scan(workspace.Info);
        var papers = PaperScanner.Scan(workspace.Info, scan);
        var service = new PaperEditService(workspace.Info);
        var result = service.SaveContent(papers.PapersById["ManagedPaper"], "one\ntwo", allowUnmanaged: false, null);

        Assert.True(result.Ok, result.Error);
        var text = File.ReadAllText(file);
        Assert.Contains("content: |2-", text);
        var rescanned = PaperScanner.Scan(workspace.Info, PrototypeScanner.Scan(workspace.Info));
        Assert.Equal("one\ntwo", rescanned.PapersById["ManagedPaper"].Content);
    }

    [Fact]
    public void RefusesUnmanagedPaperUnlessAdvancedModeIsAllowed()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_NF/Catalog/Fills/Paper/manual.yml", BasePaper + """


            - type: entity
              id: ManualForm
              parent: BasePaperTest
              components:
              - type: Paper
                content: old
            """);

        var scan = PrototypeScanner.Scan(workspace.Info);
        var papers = PaperScanner.Scan(workspace.Info, scan);
        var service = new PaperEditService(workspace.Info);

        var refused = service.SaveContent(papers.PapersById["ManualForm"], "new", allowUnmanaged: false, null);
        Assert.False(refused.Ok);
        Assert.Contains("Advanced user mode", refused.Error);

        var allowed = service.SaveContent(papers.PapersById["ManualForm"], "new", allowUnmanaged: true, null);
        Assert.True(allowed.Ok, allowed.Error);
    }

    [Fact]
    public void ClonesAsManagedPaperUnderPs()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_NF/Catalog/Fills/Paper/forms_test.yml", BasePaper + """


            - type: entity
              id: SourceForm
              parent: BasePaperTest
              name: source form
              components:
              - type: Paper
                content: source content
            """);

        var scan = PrototypeScanner.Scan(workspace.Info);
        var papers = PaperScanner.Scan(workspace.Info, scan);
        var service = new PaperEditService(workspace.Info);
        var result = service.Clone(
            papers.PapersById["SourceForm"],
            "ClonedForm",
            "cloned form",
            "cloned content\nsecond line\n",
            "Resources/Prototypes/_PS/Paperwork/Generated/ClonedForm.yml",
            null);

        Assert.True(result.Ok, result.Error);
        var path = Path.Combine(workspace.Root, "Resources", "Prototypes", "_PS", "Paperwork", "Generated", "ClonedForm.yml");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("# prototype-studio: managed", text);
        Assert.Contains("# prototype-studio-source: SourceForm", text);
        Assert.Contains("parent: SourceForm", text);
        Assert.Contains("cloned content", text);

        var rescanned = PaperScanner.Scan(workspace.Info, PrototypeScanner.Scan(workspace.Info));
        var clone = rescanned.PapersById["ClonedForm"];
        Assert.True(clone.IsManaged);
        Assert.Equal("SourceForm", clone.ManagedSource);
        Assert.Equal("cloned content\nsecond line\n", clone.Content);
    }

    [Fact]
    public void AddsAComponentsBlockWhenThePaperHasNone()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_PS/Paperwork/no_components.yml", BasePaper + """


            # prototype-studio: managed
            - type: entity
              id: NoComponentsPaper
              parent: BasePaperTest
            """);

        var scan = PrototypeScanner.Scan(workspace.Info);
        var papers = PaperScanner.Scan(workspace.Info, scan);
        var service = new PaperEditService(workspace.Info);
        var result = service.SaveContent(papers.PapersById["NoComponentsPaper"], "added content\n", allowUnmanaged: false, null);

        Assert.True(result.Ok, result.Error);
        var rescanned = PaperScanner.Scan(workspace.Info, PrototypeScanner.Scan(workspace.Info));
        Assert.Equal("added content\n", rescanned.PapersById["NoComponentsPaper"].Content);
    }

    [Fact]
    public void AddsAPaperComponentWhenTheTemplateOnlyInheritsOne()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_PS/Paperwork/inherited.yml", BasePaper + """


            # prototype-studio: managed
            - type: entity
              id: InheritedPaper
              parent: BasePaperTest
              components:
              - type: Sprite
                sprite: Objects/Misc/bureaucracy.rsi
            """);

        var scan = PrototypeScanner.Scan(workspace.Info);
        var papers = PaperScanner.Scan(workspace.Info, scan);
        var service = new PaperEditService(workspace.Info);
        var result = service.SaveContent(papers.PapersById["InheritedPaper"], "added content\n", allowUnmanaged: false, null);

        Assert.True(result.Ok, result.Error);
        var rescanned = PaperScanner.Scan(workspace.Info, PrototypeScanner.Scan(workspace.Info));
        Assert.Equal("added content\n", rescanned.PapersById["InheritedPaper"].Content);
    }
}
