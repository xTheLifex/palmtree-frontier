using PrototypeStudio.Core.Prototypes;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class YamlPatcherTests
{
    private const string Sample = """
        # Header comment.
        # Second header line.

        - type: entity
          parent: ClothingOuterBase
          id: TestCoat
          name: test coat # keep this comment
          description: A test coat.
          components:
          - type: Sprite
            sprite: _PS/Test/coat.rsi
          - type: Clothing
            sprite: _PS/Test/coat.rsi
            clothingVisuals:
              outerClothing:
              - state: equipped-OUTERCLOTHING
        """;

    [Fact]
    public void ReplacesTopLevelScalarWithoutLosingComments()
    {
        var result = YamlPatcher.SetTopLevelScalar(Sample, 0, 0, "name", "new coat", "\n");

        Assert.True(result.Changed, result.Error);
        Assert.Contains("name: new coat # keep this comment", result.Text);
        Assert.Contains("# Header comment.", result.Text);
        Assert.Contains("# Second header line.", result.Text);
        Assert.DoesNotContain("name: test coat", result.Text);
        Assert.Equal(Sample.Count(c => c == '\n'), result.Text!.Count(c => c == '\n'));
    }

    [Fact]
    public void AddsMissingScalarAfterId()
    {
        var result = YamlPatcher.SetTopLevelScalar(Sample, 0, 0, "suffix", "resprited", "\n");

        Assert.True(result.Changed, result.Error);
        Assert.Contains("  id: TestCoat\n  suffix: resprited\n", result.Text);
    }

    [Fact]
    public void AddsQuotesWhenNeeded()
    {
        var result = YamlPatcher.SetTopLevelScalar(Sample, 0, 0, "description", "Report: ready", "\n");

        Assert.True(result.Changed, result.Error);
        Assert.Contains("description: \"Report: ready\"", result.Text);
    }

    [Fact]
    public void RemovesField()
    {
        var result = YamlPatcher.SetTopLevelScalar(Sample, 0, 0, "description", null, "\n");

        Assert.True(result.Changed, result.Error);
        Assert.DoesNotContain("description:", result.Text);
        Assert.Contains("name: test coat", result.Text);
    }

    [Fact]
    public void ReplacesComponentScalar()
    {
        const string gun = """
            - type: entity
              id: TestGun
              name: test gun
              components:
              - type: Gun
                fireRate: 2
            """;

        var result = YamlPatcher.SetComponentScalar(gun, 0, 0, "Gun", "fireRate", "7.5", "\n", false);

        Assert.True(result.Changed, result.Error);
        Assert.Contains("fireRate: 7.5", result.Text);
        Assert.DoesNotContain("fireRate: 2", result.Text);
    }

    [Fact]
    public void AddsComponentFieldAndComponent()
    {
        const string item = """
            - type: entity
              id: TestItem
              name: test item
              components:
              - type: Item
                size: Small
            """;

        var field = YamlPatcher.SetComponentScalar(item, 0, 0, "Item", "heldPrefix", "open", "\n", false);
        Assert.True(field.Changed, field.Error);
        Assert.Contains("    heldPrefix: open", field.Text);

        var component = YamlPatcher.SetComponentScalar(item, 0, 0, "Clothing", "sprite", "_PS/Test/item.rsi", "\n", true);
        Assert.True(component.Changed, component.Error);
        Assert.Contains("  - type: Clothing\n    sprite: _PS/Test/item.rsi", component.Text);
    }

    [Fact]
    public void ReplacesBlockSequence()
    {
        const string clothing = """
            - type: entity
              id: TestCoat
              components:
              - type: Clothing
                slots:
                - HEAD
                sprite: _PS/Test/coat.rsi
            """;

        var result = YamlPatcher.SetComponentSequence(
            clothing, 0, 0, "Clothing", "slots", new[] { "HEAD", "OUTERCLOTHING" }, "\n", false);

        Assert.True(result.Changed, result.Error);
        Assert.Contains("slots:\n    - HEAD\n    - OUTERCLOTHING", result.Text);
        Assert.Contains("sprite: _PS/Test/coat.rsi", result.Text);
        Assert.True(PrototypeEditService.ValidateYaml(result.Text!, out var error), error);
    }

    [Fact]
    public void ReplacesFlowSequenceAndAddsMissingSequence()
    {
        const string clothing = """
            - type: entity
              id: TestCoat
              components:
              - type: Clothing
                slots: [HEAD]
            """;

        var replaced = YamlPatcher.SetComponentSequence(
            clothing, 0, 0, "Clothing", "slots", new[] { "HEAD", "OUTERCLOTHING" }, "\n", false);
        Assert.True(replaced.Changed, replaced.Error);
        Assert.Contains("slots: [HEAD, OUTERCLOTHING]", replaced.Text);

        const string noSlots = """
            - type: entity
              id: TestCoat
              components:
              - type: Clothing
                sprite: _PS/Test/coat.rsi
            """;
        var added = YamlPatcher.SetComponentSequence(
            noSlots, 0, 0, "Clothing", "slots", new[] { "HEAD" }, "\n", false);
        Assert.True(added.Changed, added.Error);
        Assert.Contains("slots:\n    - HEAD", added.Text);
    }

    [Fact]
    public void RefusesFlowStyleMappings()
    {
        const string flow = "- { type: entity, id: Flow, name: flow }\n";

        var result = YamlPatcher.SetTopLevelScalar(flow, 0, 0, "name", "changed", "\n");

        Assert.False(result.Changed);
        Assert.Contains("flow-style", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ParsesMultipleDocumentsAndPrototypes()
    {
        const string text = """
            - type: entity
              id: One
              name: one
            ---
            - type: entity
              id: Two
              name: two
            - type: entity
              id: Three
              name: three
            """;

        var document = YamlSpanDocument.Parse(text);
        Assert.Equal(2, document.Documents.Count);
        Assert.Equal("Two", document.GetEntity(1, 0)?.GetScalar("id"));
        Assert.Equal("Three", document.GetEntity(1, 1)?.GetScalar("id"));

        var patched = YamlPatcher.SetTopLevelScalar(text, 1, 1, "name", "three changed", "\n");
        Assert.True(patched.Changed, patched.Error);
        Assert.Contains("id: Three\n  name: three changed", patched.Text);
    }
}
