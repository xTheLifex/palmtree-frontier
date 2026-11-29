using Robust.Shared.GameObjects;
using Robust.Shared.Serialization;

namespace Content.Shared._PS.ShellMap;

/// <summary>
/// Tells a lobby client which camera entity to render the live shell map through. Sent when the
/// client joins the lobby, opts back in, or when the camera is (re)created.
/// </summary>
[Serializable, NetSerializable]
public sealed class LobbyShellMapStateEvent : EntityEventArgs
{
    public NetEntity Camera { get; }
    public bool Active { get; }

    public LobbyShellMapStateEvent(NetEntity camera, bool active)
    {
        Camera = camera;
        Active = active;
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
