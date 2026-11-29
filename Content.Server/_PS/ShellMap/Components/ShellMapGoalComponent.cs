using Robust.Shared.Map;

namespace Content.Server._PS.ShellMap.Components;

/// <summary>
/// Server-only goal assigned to a shell-map NPC. The goal HTN branch moves the NPC here, while
/// normal combat branches still take priority when enemies are visible.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapGoalComponent : Component
{
    public EntityCoordinates Target;
    public EntityUid? Marker;
    public bool Reached;
}
