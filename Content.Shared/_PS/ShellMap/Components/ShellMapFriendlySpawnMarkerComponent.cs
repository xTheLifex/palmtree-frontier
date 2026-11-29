namespace Content.Shared._PS.ShellMap.Components;

/// <summary>
/// Marks a one-shot friendly shell-map spawn point. The shell-map director spawns one NPC here;
/// it is not automatically respawned. Friendly reinforcements use the respawn markers instead.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapFriendlySpawnMarkerComponent : Component;
