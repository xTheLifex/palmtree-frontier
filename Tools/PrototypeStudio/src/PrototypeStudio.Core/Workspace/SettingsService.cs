using System.Text.Json;

namespace PrototypeStudio.Core.Workspace;

public sealed class StudioSettings
{
    public string? LastWorkspace { get; set; }

    public string? ExternalEditorCommand { get; set; }

    public bool BackupsEnabled { get; set; } = true;

    public string? BackupDirectory { get; set; }

    /// <summary>
    /// Allows editing prototypes that do not carry the Prototype Studio managed marker.
    /// </summary>
    public bool AdvancedUserMode { get; set; }

    /// <summary>
    /// Pre-selects "copy textures" when creating a variant.
    /// </summary>
    public bool CopyTexturesByDefault { get; set; }
}

/// <summary>
/// Settings live outside the repository, mirroring the Mod Studio behaviour.
/// </summary>
public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public SettingsService(string? settingsPath = null)
    {
        SettingsPath = settingsPath
            ?? Environment.GetEnvironmentVariable("PROTOTYPE_STUDIO_SETTINGS_PATH")
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "PrototypeStudio",
                "settings.json");
    }

    public string SettingsPath { get; }

    public StudioSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return new StudioSettings();

            var json = File.ReadAllText(SettingsPath);
            return JsonSerializer.Deserialize<StudioSettings>(json, JsonOptions) ?? new StudioSettings();
        }
        catch
        {
            // Settings are convenience only; never prevent the editor from starting.
            return new StudioSettings();
        }
    }

    public void Save(StudioSettings settings)
    {
        try
        {
            var directory = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            var temporary = SettingsPath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(temporary, SettingsPath, overwrite: true);
        }
        catch
        {
            // Ignore settings write failures.
        }
    }

    public string GetDefaultBackupDirectory()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(local))
            local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");

        return Path.Combine(local, "PrototypeStudio", "backups");
    }
}
