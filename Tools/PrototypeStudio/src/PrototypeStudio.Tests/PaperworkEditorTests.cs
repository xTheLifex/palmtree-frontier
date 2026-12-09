using Avalonia.Headless.XUnit;
using PrototypeStudio.App.ViewModels;
using PrototypeStudio.Core.Prototypes;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class PaperworkEditorTests
{
    [AvaloniaFact]
    public async Task LoadsTemplatesFiltersAndClonesIntoManagedPaper()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_NF/Catalog/Fills/Paper/forms_test.yml", """
            - type: entity
              id: BasePaperTest
              abstract: true
              components:
              - type: Paper
              - type: PaperVisuals
                contentMargin: 16, 16, 16, 16

            - type: entity
              id: BlankPaperTest
              parent: BasePaperTest
              name: blank paper

            - type: entity
              id: TestForm
              parent: BasePaperTest
              name: test form
              components:
              - type: Paper
                content: |2
                  [head=2]Test Form[/head]
                  [bold]Name:[/bold] [form]

            # prototype-studio: managed
            # prototype-studio-source: TestForm
            - type: entity
              id: ManagedForm
              parent: BasePaperTest
              name: managed form
              components:
              - type: Paper
                content: managed content
            """);

        var scan = PrototypeScanner.Scan(workspace.Info);
        var viewModel = new PaperworkEditorViewModel(workspace.Info, scan);
        try
        {
            await viewModel.InitializeAsync();

            Assert.True(viewModel.TemplatesOnly);
            Assert.Contains(viewModel.FilteredPapers, paper => paper.Id == "TestForm");
            Assert.Contains(viewModel.FilteredPapers, paper => paper.Id == "ManagedForm");
            Assert.DoesNotContain(viewModel.FilteredPapers, paper => paper.Id == "BlankPaperTest");

            viewModel.SelectedPaper = viewModel.FilteredPapers.Single(paper => paper.Id == "TestForm");
            Assert.NotNull(viewModel.PreviewControl);
            Assert.Contains("Test Form", viewModel.ContentText);
            Assert.False(viewModel.CanEditSelected);
            Assert.True(viewModel.ShowEditLock);
            Assert.Contains("Advanced user mode", viewModel.EditLockMessage);

            viewModel.ManagedOnly = true;
            Assert.DoesNotContain(viewModel.FilteredPapers, paper => paper.Id == "TestForm");
            Assert.Contains(viewModel.FilteredPapers, paper => paper.Id == "ManagedForm");

            viewModel.ManagedOnly = false;
            viewModel.SelectedPaper = viewModel.FilteredPapers.Single(paper => paper.Id == "ManagedForm");
            Assert.True(viewModel.CanEditSelected);
            Assert.False(viewModel.ShowEditLock);

            viewModel.ContentText = "edited managed content\n";
            Assert.Equal("edited managed content\n", viewModel.ContentText);
            Assert.Equal("managed content", viewModel.SelectedPaper.Content);
            await viewModel.SaveContentAsync();
            Assert.Equal("edited managed content\n", viewModel.SelectedPaper.Content);
            Assert.Contains("Saved", viewModel.SaveStatus);

            var rescanned = PaperScanner.Scan(workspace.Info, PrototypeScanner.Scan(workspace.Info));
            Assert.Equal("edited managed content\n", rescanned.PapersById["ManagedForm"].Content);

            viewModel.SelectedPaper = viewModel.FilteredPapers.Single(paper => paper.Id == "TestForm");
            Assert.NotNull(viewModel.SelectedPaper);
            Assert.Equal("TestForm", viewModel.SelectedPaper!.Id);
            viewModel.CloneId = "ClonedForm";
            viewModel.CloneName = "cloned form";
            await viewModel.ClonePaperAsync();

            Assert.Contains("Created", viewModel.CloneStatus);
            var clonePath = Path.Combine(workspace.Root, "Resources", "Prototypes", "_PS", "Paperwork", "Generated", "ClonedForm.yml");
            Assert.True(File.Exists(clonePath));
            Assert.Contains("Test Form", File.ReadAllText(clonePath));
            Assert.Equal("ClonedForm", viewModel.SelectedPaper?.Id);
            Assert.True(viewModel.SelectedPaper?.IsManaged);
            Assert.True(viewModel.CanEditSelected);
            Assert.Contains("Created", viewModel.CloneStatus);
            Assert.True(File.Exists(Path.Combine(workspace.Root, "Resources", "Prototypes", "_PS", "Paperwork", "Generated", "ClonedForm.yml")));
        }
        finally
        {
            viewModel.Dispose();
        }
    }
}
