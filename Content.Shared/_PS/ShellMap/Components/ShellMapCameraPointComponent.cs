namespace Content.Shared._PS.ShellMap.Components;

/// <summary>
/// Marks a camera position for the live lobby shell map. The director picks the closest marker in
/// a straight horizontal or vertical line and travels to it; diagonal markers are not connected.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapCameraPointComponent : Component
{
}
