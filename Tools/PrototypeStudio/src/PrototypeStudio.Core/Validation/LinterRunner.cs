using System.Diagnostics;
using System.Text;
using PrototypeStudio.Core.Workspace;

namespace PrototypeStudio.Core.Validation;

public sealed class LinterResult
{
    public bool Ok { get; init; }
    public int ExitCode { get; init; }
    public string Output { get; init; } = string.Empty;
    public string? Error { get; init; }
}

public sealed class LinterRunner
{
    public async Task<LinterResult> RunAsync(
        WorkspaceInfo workspace,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var projectPath = Path.Combine(workspace.RootPath, "Content.YAMLLinter", "Content.YAMLLinter.csproj");
        var hasProject = File.Exists(projectPath);

        if (!hasProject && !File.Exists(workspace.LinterPath))
        {
            return new LinterResult
            {
                Ok = false,
                Error = "Content.YAMLLinter was not found. Build the repository first.",
            };
        }

        try
        {
            if (hasProject)
            {
                progress?.Report("Building Content.YAMLLinter (this also refreshes its copied server/client assemblies)...");
                var build = await RunProcessAsync(
                    "dotnet",
                    new[]
                    {
                        "build",
                        projectPath,
                        "-c",
                        "Debug",
                        "--nologo",
                        "-v:quiet",
                    },
                    workspace.RootPath,
                    cancellationToken);

                if (build.ExitCode != 0)
                {
                    return new LinterResult
                    {
                        Ok = false,
                        ExitCode = build.ExitCode,
                        Output = build.Output,
                        Error = "Content.YAMLLinter failed to build. The output above is from the build, not the linter.",
                    };
                }
            }

            if (!File.Exists(workspace.LinterPath))
            {
                return new LinterResult
                {
                    Ok = false,
                    Error = $"Content.YAMLLinter was not found at {workspace.LinterPath} after the build.",
                };
            }

            progress?.Report("Running Content.YAMLLinter...");
            var run = await RunProcessAsync(
                "dotnet",
                new[] { workspace.LinterPath },
                workspace.RootPath,
                cancellationToken);

            return new LinterResult
            {
                Ok = run.ExitCode == 0,
                ExitCode = run.ExitCode,
                Output = run.Output,
                Error = run.ExitCode == 0 ? null : "Content.YAMLLinter reported errors.",
            };
        }
        catch (OperationCanceledException)
        {
            return new LinterResult { Ok = false, Error = "Validation cancelled." };
        }
        catch (Exception ex)
        {
            return new LinterResult { Ok = false, Error = "Could not run Content.YAMLLinter: " + ex.Message };
        }
    }

    private static async Task<ProcessResult> RunProcessAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = new Process { StartInfo = startInfo };
        process.Start();

        using var cancellationRegistration = cancellationToken.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch
            {
                // Best effort.
            }
        });

        var output = new StringBuilder();
        var error = new StringBuilder();
        var outputTask = ReadAsync(process.StandardOutput, output, cancellationToken);
        var errorTask = ReadAsync(process.StandardError, error, cancellationToken);

        await process.WaitForExitAsync(cancellationToken);
        await Task.WhenAll(outputTask, errorTask);

        output.Append(error);
        return new ProcessResult(process.ExitCode, output.ToString());
    }

    private static async Task ReadAsync(StreamReader reader, StringBuilder output, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(cancellationToken);
            if (line == null)
                return;

            output.AppendLine(line);
        }
    }

    private readonly record struct ProcessResult(int ExitCode, string Output);
}
