using Content.Shared._PS.ShellMap.Components;

namespace Content.Server._PS.ShellMap.Components;

/// <summary>
/// Runtime wandering/beach-ball state for a passive shell-map civilian.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapCivilianComponent : Component
{
    public ShellMapCivilianType Type;
    public bool Static;

    /// <summary>
    /// A director-assigned point of interest. The civilian walks here, stays for the marker's
    /// configured time, then resumes random wandering.
    /// </summary>
    public EntityUid? PointOfInterest;
    public TimeSpan PoiStayUntil;

    public TimeSpan NextLookAt;

    public bool InBeachMatch;
    public ShellMapBeachTeam BeachTeam;
    public TimeSpan NextBeachMoveAt;

    public ShellMapBarState BarState;
    public EntityUid? BarSpotMarker;
    public EntityUid? BarChair;
    public EntityUid? BarCounter;
    public EntityUid? BarDrink;
    public TimeSpan BarActionAt;
    public TimeSpan NextBarDecisionAt;
}
