namespace Content.Server._PS.ShellMap.Components;

/// <summary>
/// Marks a shell-map audio entity that has already been re-filtered for muted lobby viewers.
/// Prevents the filtering handler from recursively intercepting its own replacement.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapFilteredAudioComponent : Component;
