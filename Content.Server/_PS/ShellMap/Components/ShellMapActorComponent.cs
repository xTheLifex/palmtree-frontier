using Robust.Shared.Utility;

namespace Content.Server._PS.ShellMap.Components;

/// <summary>
/// Server-only state for an NPC spawned by the shell-map director.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapActorComponent : Component
{
    public EntityUid SpawnMarker;

    /// <summary>
    /// The hostile marker this actor belongs to, if any.
    /// </summary>
    public EntityUid? HostileMarker;

    /// <summary>
    /// The friendly marker this actor is assigned to, if any.
    /// </summary>
    public EntityUid? FriendlyMarker;

    public bool Static;
    public bool Godmode;
    public bool Friendly;
    public bool InitialSpawn;

    /// <summary>
    /// Active-time deadline for deleting this actor after death. Zero means not scheduled.
    /// </summary>
    public TimeSpan DeleteAt;

    /// <summary>
    /// Active-time deadline for the next voice line.
    /// </summary>
    public TimeSpan NextVoiceAt;

    /// <summary>
    /// Voice-line paths this actor used most recently, oldest first. Used to avoid repeating its
    /// last two callouts.
    /// </summary>
    public List<string> RecentVoiceLines = new();

    /// <summary>
    /// Once this actor reaches its assigned marker/goal, anchor it and stop moving.
    /// </summary>
    public bool AnchorWhenReached;
    public bool AnchoredAtGoal;
}
