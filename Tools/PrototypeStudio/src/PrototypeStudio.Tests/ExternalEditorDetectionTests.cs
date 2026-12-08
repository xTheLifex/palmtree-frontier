using PrototypeStudio.Core.Assets;
using Xunit;

namespace PrototypeStudio.Tests;

[CollectionDefinition("Environment", DisableParallelization = true)]
public sealed class EnvironmentCollection
{
}

[Collection("Environment")]
public sealed class ExternalEditorDetectionTests
{
    [Fact]
    public void DetectsPintaBeforeTheSystemFallback()
    {
        var previousPath = Environment.GetEnvironmentVariable("PATH");
        var directory = Path.Combine(Path.GetTempPath(), "prototype-studio-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var executable = Path.Combine(directory, OperatingSystem.IsWindows() ? "pinta.exe" : "pinta");
        File.WriteAllText(executable, string.Empty);

        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        try
        {
            Environment.SetEnvironmentVariable("PATH", directory + Path.PathSeparator + previousPath);
            var launcher = new ExternalEditorLauncher();
            var editor = launcher.Detect();

            Assert.Equal("Pinta", editor.Name);
            Assert.Equal(executable, editor.Executable);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", previousPath);
            Directory.Delete(directory, recursive: true);
        }
    }
}
