using Content.Server.Chat.Systems;
using Content.Server.Speech.EntitySystems;
using Content.Server.Speech.Muting;
using Content.Shared._PS.Speech;
using Robust.Shared.Prototypes;

namespace Content.Server._PS.Speech;

/// <summary>
/// Palmtree: plays the Ace Attorney Objection/HoldIt/TakeThat callouts using the entity's selected
/// lawyer voice. Handles entities without a VocalComponent too, so admin-controlled simple animals
/// with their own dog/bird voice sets can use the emotes.
/// </summary>
public sealed partial class LawyerVoiceSystem : EntitySystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    private static readonly HashSet<string> LawyerEmotes =
    [
        "Objection",
        "HoldIt",
        "TakeThat",
    ];

    public override void Initialize()
    {
        base.Initialize();

        // Run after mute checks, but before the normal vocal/mumble handlers so the selected
        // profile wins over the old sex-only collections.
        SubscribeLocalEvent<LawyerVoiceComponent, EmoteEvent>(
            OnEmote,
            before: [typeof(MumbleAccentSystem), typeof(VocalSystem)],
            after: [typeof(MutingSystem)]);
    }

    private void OnEmote(EntityUid uid, LawyerVoiceComponent component, ref EmoteEvent args)
    {
        if (args.Handled || !LawyerEmotes.Contains(args.Emote.ID))
            return;

        if (!_prototype.TryIndex(component.Sounds, out var sounds))
            return;

        if (_chat.TryPlayEmoteSound(uid, sounds, args.Emote))
            args.Handled = true;
    }
}
