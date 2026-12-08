using PrototypeStudio.Core.Assets;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class ExternalEditorLauncherTests
{
    [Fact]
    public void SplitsQuotedCommands()
    {
        var parts = ExternalEditorLauncher.SplitCommandLine("krita --new-window \"{file}\" --title 'my file'");

        Assert.Equal(new[] { "krita", "--new-window", "{file}", "--title", "my file" }, parts);
    }

    [Fact]
    public void ConfiguredCommandWins()
    {
        var launcher = new ExternalEditorLauncher
        {
            ConfiguredCommand = "my-editor --flag {file}",
        };

        var editor = launcher.Detect();

        Assert.Equal("Configured editor", editor.Name);
        Assert.Equal("my-editor", editor.Executable);
        Assert.Equal(new[] { "--flag", "{file}" }, editor.Arguments);
    }
}
