namespace Content.Server._PS.ShellMap.Components;

/// <summary>
/// Runtime bar-service state for a passive shell-map civilian.
/// </summary>
public enum ShellMapBarState : byte
{
    None,
    Walking,
    Seated,
}

/// <summary>
/// Bookkeeping for a bartender NPC.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapBartenderComponent : Component
{
    public TimeSpan NextLookAt;
}
