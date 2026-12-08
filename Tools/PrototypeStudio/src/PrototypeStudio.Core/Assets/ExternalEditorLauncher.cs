using System.Diagnostics;

namespace PrototypeStudio.Core.Assets;

public sealed class EditorInfo
{
    public EditorInfo(string name, string? executable, IReadOnlyList<string>? arguments = null, bool isFallback = false)
    {
        Name = name;
        Executable = executable;
        Arguments = arguments ?? Array.Empty<string>();
        IsFallback = isFallback;
    }

    public string Name { get; }
    public string? Executable { get; }
    public IReadOnlyList<string> Arguments { get; }
    public bool IsFallback { get; }
}

public sealed class ExternalEditorLauncher
{
    public string? ConfiguredCommand { get; set; }

    public EditorInfo Detect()
    {
        if (!string.IsNullOrWhiteSpace(ConfiguredCommand))
        {
            var parts = SplitCommandLine(ConfiguredCommand);
            if (parts.Count > 0)
                return new EditorInfo("Configured editor", parts[0], parts.Skip(1).ToList());
        }

        if (OperatingSystem.IsWindows())
        {
            var paint = FindOnPath("paintdotnet")
                        ?? FindOnPath("PaintDotNet.exe")
                        ?? FindExisting(
                            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "paint.net", "PaintDotNet.exe"),
                            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "paint.net", "PaintDotNet.exe"));
            if (paint != null)
                return new EditorInfo("Paint.NET", paint);

            var aseprite = FindOnPath("aseprite") ?? FindOnPath("Aseprite.exe");
            if (aseprite != null)
                return new EditorInfo("Aseprite", aseprite);

            var libre = FindOnPath("libresprite") ?? FindOnPath("LibreSprite.exe");
            if (libre != null)
                return new EditorInfo("LibreSprite", libre);

            var gimp = FindOnPath("gimp") ?? FindOnPath("gimp-2.10.exe") ?? FindOnPath("gimp-3.exe");
            if (gimp != null)
                return new EditorInfo("GIMP", gimp);
        }
        else
        {
            var pinta = FindOnPath("pinta");
            if (pinta != null)
                return new EditorInfo("Pinta", pinta);

            var aseprite = FindOnPath("aseprite");
            if (aseprite != null)
                return new EditorInfo("Aseprite", aseprite);

            var libre = FindOnPath("libresprite");
            if (libre != null)
                return new EditorInfo("LibreSprite", libre);

            var gimp = FindOnPath("gimp") ?? FindOnPath("gimp-2.10");
            if (gimp != null)
                return new EditorInfo("GIMP", gimp);
        }

        var fallback = OperatingSystem.IsWindows()
            ? "explorer.exe"
            : OperatingSystem.IsMacOS()
                ? "open"
                : "xdg-open";

        return new EditorInfo(
            OperatingSystem.IsWindows() ? "System default" : "System image viewer",
            FindOnPath(fallback) ?? fallback,
            isFallback: true);
    }

    public void OpenFiles(IEnumerable<string> files)
    {
        var editor = Detect();
        var existing = files
            .Where(File.Exists)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (existing.Count == 0)
            return;

        if (editor.Executable == null)
        {
            foreach (var file in existing)
                Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
            return;
        }

        if (editor.IsFallback)
        {
            foreach (var file in existing)
                Start(editor.Executable, editor.Arguments.Append(file));
            return;
        }

        if (HasFilePlaceholder(editor.Arguments))
        {
            foreach (var file in existing)
                Start(editor.Executable, ReplacePlaceholder(editor.Arguments, file));
            return;
        }

        Start(editor.Executable, editor.Arguments.Concat(existing));
    }

    public void OpenFile(string file) => OpenFiles(new[] { file });

    /// <summary>
    /// Opens a file with the desktop's default handler (useful for meta.json).
    /// </summary>
    public void OpenSystemDefault(string file)
    {
        if (!File.Exists(file))
            return;

        Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
    }

    public void Reveal(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            if (File.Exists(path))
                Start("explorer.exe", new[] { "/select," + path });
            else
                Start("explorer.exe", new[] { path });
            return;
        }

        var target = File.Exists(path) ? Path.GetDirectoryName(path) ?? path : path;
        var opener = FindOnPath("xdg-open") ?? "xdg-open";
        Start(opener, new[] { target });
    }

    private static void Start(string executable, IEnumerable<string> arguments)
    {
        var info = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
        };

        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);

        Process.Start(info);
    }

    private static bool HasFilePlaceholder(IReadOnlyList<string> arguments)
    {
        return arguments.Any(argument =>
            argument.Contains("{file}", StringComparison.OrdinalIgnoreCase));
    }

    private static IReadOnlyList<string> ReplacePlaceholder(IReadOnlyList<string> arguments, string file)
    {
        return arguments.Select(argument =>
            argument.Replace("{file}", file, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private static string? FindExisting(params string[] paths)
    {
        return paths.FirstOrDefault(File.Exists);
    }

    private static string? FindOnPath(string fileName)
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(path))
            return null;

        var extensions = OperatingSystem.IsWindows() && !Path.HasExtension(fileName)
            ? new[] { ".exe", ".cmd", ".bat" }
            : new[] { string.Empty };

        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var extension in extensions)
            {
                var candidate = Path.Combine(directory, fileName + extension);
                if (File.Exists(candidate))
                    return candidate;
            }
        }

        return null;
    }

    public static IReadOnlyList<string> SplitCommandLine(string commandLine)
    {
        var result = new List<string>();
        var current = new System.Text.StringBuilder();
        var inQuotes = false;
        var quote = '\0';

        foreach (var character in commandLine)
        {
            if (inQuotes)
            {
                if (character == quote)
                {
                    inQuotes = false;
                }
                else
                {
                    current.Append(character);
                }

                continue;
            }

            if (character is '"' or '\'')
            {
                inQuotes = true;
                quote = character;
                continue;
            }

            if (char.IsWhiteSpace(character))
            {
                if (current.Length > 0)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }

                continue;
            }

            current.Append(character);
        }

        if (current.Length > 0)
            result.Add(current.ToString());

        return result;
    }
}
