namespace Content.Server._PS.ShellMap.Components;

/// <summary>
/// Marks a shell-map airlock. These doors are cosmetic: they have no fixtures, so they never block
/// pathfinding, but they open when a mob is nearby and close when the area is clear.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapAirlockComponent : Component
{
    /// <summary>
    /// How close a mob must be for the door to open.
    /// </summary>
    [DataField("range")]
    public float Range = 1.6f;

    /// <summary>
    /// If false the door stays visually closed/locked and never animates.
    /// </summary>
    [DataField("animate")]
    public bool Animate = true;
}
