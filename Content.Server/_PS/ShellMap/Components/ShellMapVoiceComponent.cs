using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._PS.ShellMap.Components;

/// <summary>
/// Gives a shell-map NPC random voice lines while it is fighting.
/// </summary>
[RegisterComponent]
public sealed partial class ShellMapVoiceComponent : Component
{
    /// <summary>
    /// Sound collection containing the voice line files.
    /// </summary>
    [DataField("collection")]
    public ProtoId<SoundCollectionPrototype> Collection = "ShellMapERTVoice";

    [DataField("volume")]
    public float Volume = -5f;

    [DataField("maxDistance")]
    public float MaxDistance = 120f;

    [DataField("referenceDistance")]
    public float ReferenceDistance = 8f;

    [DataField("rolloffFactor")]
    public float RolloffFactor = 0.6f;

    /// <summary>
    /// Minimum cooldown after a line finishes before this NPC can speak again.
    /// </summary>
    [DataField("cooldownMin")]
    public TimeSpan CooldownMin = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Maximum cooldown after a line finishes before this NPC can speak again.
    /// </summary>
    [DataField("cooldownMax")]
    public TimeSpan CooldownMax = TimeSpan.FromSeconds(10);
}
