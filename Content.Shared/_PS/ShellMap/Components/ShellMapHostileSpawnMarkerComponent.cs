using Content.Shared.NPC.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._PS.ShellMap.Components;

/// <summary>
/// Marks a shell-map spawn point. The shell-map director spawns <see cref="Prototype"/> here and
/// respawns it after it dies. Despite the historical name, this is used by both hostile and
/// friendly spawn markers.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapHostileSpawnMarkerComponent : Component
{
    /// <summary>
    /// NPC prototype to spawn at this marker. The map can override this per marker.
    /// </summary>
    [DataField("prototype")]
    public EntProtoId Prototype = "MobXeno";

    /// <summary>
    /// Optional faction override. When set, the spawned NPC's existing factions are replaced with
    /// this one, so the same NPC prototype can be used for both sides.
    /// </summary>
    [DataField("faction")]
    public ProtoId<NpcFactionPrototype>? Faction;

    /// <summary>
    /// Historic per-actor respawn delay. The shell-map director now uses wave delays instead;
    /// this is kept so existing map overrides continue to load.
    /// </summary>
    [DataField("respawnDelay")]
    public TimeSpan RespawnDelay = TimeSpan.FromSeconds(20);

    /// <summary>
    /// If true, the spawned NPC is invulnerable. Useful for tower-defense style defenders that
    /// should keep fighting without dying.
    /// </summary>
    [DataField("godmode")]
    public bool Godmode;

    /// <summary>
    /// If true, the spawned NPC holds its position instead of advancing or retreating.
    /// </summary>
    [DataField("static")]
    public bool Static;

    /// <summary>
    /// Minimum number of NPCs spawned per wave at this marker.
    /// </summary>
    [DataField("waveMin")]
    public int WaveMin = 2;

    /// <summary>
    /// Maximum number of NPCs spawned per wave at this marker.
    /// </summary>
    [DataField("waveMax")]
    public int WaveMax = 3;

    /// <summary>
    /// How long a wave may live before its survivors are deleted and the next wave is spawned.
    /// </summary>
    [DataField("waveTimeout")]
    public TimeSpan WaveTimeout = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Minimum delay after a wave is cleared before the next wave spawns.
    /// </summary>
    [DataField("waveDelayMin")]
    public TimeSpan WaveDelayMin = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Maximum delay after a wave is cleared before the next wave spawns.
    /// </summary>
    [DataField("waveDelayMax")]
    public TimeSpan WaveDelayMax = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Minimum initial delay before this marker's first wave.
    /// </summary>
    [DataField("initialDelayMin")]
    public TimeSpan InitialDelayMin = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Maximum initial delay before this marker's first wave.
    /// </summary>
    [DataField("initialDelayMax")]
    public TimeSpan InitialDelayMax = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Optional rare prototype, e.g. an energy-weapon Syndicate variant.
    /// </summary>
    [DataField("rarePrototype")]
    public EntProtoId? RarePrototype;

    /// <summary>
    /// Chance to use <see cref="RarePrototype"/> instead of <see cref="Prototype"/>.
    /// </summary>
    [DataField("rareChance")]
    public float RareChance;
}
