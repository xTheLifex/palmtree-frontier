using Content.Shared.Chat.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._PS.Speech;

/// <summary>
/// Palmtree: selects the Ace Attorney voice set used by the Objection, HoldIt and TakeThat emotes.
/// The default generic set is used when a character has not selected a lawyer voice.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class LawyerVoiceComponent : Component
{
    public static readonly ProtoId<EmoteSoundsPrototype> DefaultSounds = "LawyerVoiceGeneric";

    /// <summary>
    /// Emote sounds set containing the selected profile's lawyer emote clips.
    /// Missing clips fall back to the set's fallback sound, which is the generic voice.
    /// </summary>
    [DataField, AutoNetworkedField]
    public ProtoId<EmoteSoundsPrototype> Sounds = DefaultSounds;
}
