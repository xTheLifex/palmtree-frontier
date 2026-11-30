using Robust.Shared.Prototypes;

namespace Content.Shared._PS.ShellMap.Components;

/// <summary>
/// Type of civilian population a shell-map spawn marker creates.
/// </summary>
public enum ShellMapCivilianType : byte
{
    Generic,
    NFSD,
    Beach,
}

/// <summary>
/// Team used by the beach ball game.
/// </summary>
public enum ShellMapBeachTeam : byte
{
    A,
    B,
}

/// <summary>
/// Spawns one civilian/NFSD/beach actor. Non-static actors explore the shell map; static actors
/// stay anchored and look around.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapCivilianSpawnMarkerComponent : Component
{
    [DataField]
    public ShellMapCivilianType CivilianType = ShellMapCivilianType.Generic;

    [DataField]
    public bool Static;
}

/// <summary>
/// A director-selected destination for passive shell-map civilians. The director occasionally
/// sends one wandering civilian here for a while before letting them resume random wandering.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapCivilianPointOfInterestMarkerComponent : Component
{
    [DataField]
    public TimeSpan StayTime = TimeSpan.FromSeconds(15);
}

/// <summary>
/// Marks the middle of the beach arena. Reserved for ball-game positioning.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapBeachDividerMarkerComponent : Component;

/// <summary>
/// Marks where one beach team circles during a ball game.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapBeachTeamMarkerComponent : Component
{
    [DataField]
    public ShellMapBeachTeam Team = ShellMapBeachTeam.A;
}

/// <summary>
/// Spawns one bartender for a shell-map bar.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapBartenderSpawnMarkerComponent : Component;

/// <summary>
/// Marks a chair/stool where a passive civilian can sit for a drink.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapBarCustomerMarkerComponent : Component;

/// <summary>
/// Marks the beach ball object required for a beach ball match.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapBeachBallComponent : Component;

/// <summary>
/// Sex of a nudist beach civilian spawn marker.
/// </summary>
public enum ShellMapNudistSex : byte
{
    Male,
    Female,
}

/// <summary>
/// Spawns a nudist beach civilian once the passive director handles it.
/// </summary>
/// <remarks>
/// Male plans: <c>PenisHuman</c>/<c>PenisTipknotted</c> (Vulp/Anthro) plus balls, size 1–5.
/// Female plans: <c>BreastsSplurt</c> (round pair), size 5–12.
/// </remarks>
[RegisterComponent]
public sealed partial class ShellMapNudistSpawnMarkerComponent : Component
{
    [DataField]
    public ShellMapNudistSex Sex = ShellMapNudistSex.Male;

    /// <summary>
    /// Inclusive organ-size roll for the spawn marker.
    /// </summary>
    [DataField]
    public int MinSize = 1;

    [DataField]
    public int MaxSize = 5;
}


