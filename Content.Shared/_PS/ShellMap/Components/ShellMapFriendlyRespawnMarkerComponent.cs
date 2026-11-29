using Content.Shared.NPC.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._PS.ShellMap.Components;

/// <summary>
/// Marks a friendly reinforcement point. The shell-map director spawns replacements here and
/// sends them to friendly spawn markers whose NPCs are dead or missing.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapFriendlyRespawnMarkerComponent : Component
{
    /// <summary>
    /// Friendly NPC prototype spawned for reinforcements at this marker.
    /// </summary>
    [DataField("prototype")]
    public EntProtoId Prototype = "ShellMapMobERT";

    /// <summary>
    /// Faction assigned to the reinforcement.
    /// </summary>
    [DataField("faction")]
    public ProtoId<NpcFactionPrototype> Faction = "NanoTrasen";
}
