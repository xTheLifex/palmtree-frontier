using Robust.Shared.Audio;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._PS.ShellMap;

/// <summary>
/// Sent to an individual lobby viewer to play a shell-map sound locally. This avoids PVS audio
/// entities so a muted viewer simply never receives the message.
/// </summary>
[Serializable, NetSerializable]
public sealed class LobbyShellMapAudioEvent : EntityEventArgs
{
    public string FileName = string.Empty;
    public NetCoordinates Coordinates;
    public AudioParams AudioParams;
}

/// <summary>
/// Tells a lobby client which camera entity to render the live shell map through. Sent when the
/// client joins the lobby, opts back in, or when the camera is (re)created.
/// </summary>
[Serializable, NetSerializable]
public sealed class LobbyShellMapStateEvent : EntityEventArgs
{
    public NetEntity Camera { get; }
    public bool Active { get; }

    /// <summary>
    /// Optional lobby music playlist for this shell-map scenario. Empty keeps the normal playlist.
    /// </summary>
    public string[] Music { get; }

    /// <summary>
    /// Presentation zoom for the shell-map camera.
    /// </summary>
    public float Zoom { get; }

    public LobbyShellMapStateEvent(NetEntity camera, bool active, string[]? music = null, float zoom = 0.25f)
    {
        Camera = camera;
        Active = active;
        Music = music ?? Array.Empty<string>();
        Zoom = zoom;
    }
}

/// <summary>
/// Requests a fade of the client's shell-map black overlay.
/// </summary>
[Serializable, NetSerializable]
public sealed class LobbyShellMapFadeEvent : EntityEventArgs
{
    public bool FadeOut { get; }
    public float Duration { get; }

    public LobbyShellMapFadeEvent(bool fadeOut, float duration)
    {
        FadeOut = fadeOut;
        Duration = duration;
    }
}

/// <summary>
/// Client preference: stop sending shell-map positional audio for this session while keeping lobby
/// music. Sent when the mute option changes and whenever the client joins the lobby.
/// </summary>
[Serializable, NetSerializable]
public sealed class LobbyShellMapMuteSoundsEvent : EntityEventArgs
{
    public bool Muted { get; }

    public LobbyShellMapMuteSoundsEvent(bool muted)
    {
        Muted = muted;
    }
}

/// <summary>
/// Client preference: stop sending shell-map PVS for this session. Sent when the client opts out or
/// back in through the client CVar.
/// </summary>
[Serializable, NetSerializable]
public sealed class LobbyShellMapOptOutEvent : EntityEventArgs
{
    public bool OptOut { get; }

    public LobbyShellMapOptOutEvent(bool optOut)
    {
        OptOut = optOut;
    }
}
