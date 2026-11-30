using System;
using System.Numerics;
using Content.Client.Audio;
using Content.Client.Lobby;
using Content.Shared._PS.CCVar;
using Content.Shared._PS.ShellMap;
using Content.Shared.GameTicking;
using Robust.Client.Graphics;
using Robust.Client.State;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Graphics;
using Robust.Shared.Configuration;
using Robust.Client.Player;
using Robust.Shared.GameObjects;
using Robust.Shared.Player;

namespace Content.Client._PS.ShellMap;

/// <summary>
/// Palmtree: renders the server's live lobby shell map through a <c>ScalingViewport</c>. The server
/// owns the map, NPCs and camera; the client only resolves the camera entity and animates the black
/// transition overlay. When the client opts out, the static lobby background is used instead.
/// </summary>
public sealed class LobbyShellMapSystem : EntitySystem
{
    [Dependency] private readonly IStateManager _stateManager = default!;
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly IEyeManager _eyeManager = default!;
    [Dependency] private readonly IPlayerManager _playerManager = default!;
    [Dependency] private readonly ContentAudioSystem _audio = default!;
    [Dependency] private readonly SharedAudioSystem _audioSystem = default!;

    private NetEntity? _cameraNet;
    private EntityUid? _camera;
    private string[]? _music;
    private bool _serverActive;
    private bool _active;
    private bool _joined;
    private float _fadeAlpha;
    private float _fadeTarget;
    private float _fadeSpeed = 1f;
    private IEye? _previousEye;
    private IEye? _shellMapEye;
    private float _cameraZoom = 0.25f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<LobbyShellMapStateEvent>(OnState);
        SubscribeNetworkEvent<LobbyShellMapFadeEvent>(OnFade);
        SubscribeNetworkEvent<TickerJoinLobbyEvent>(OnJoinLobby);
        SubscribeNetworkEvent<LobbyShellMapAudioEvent>(OnShellMapAudio);

        _cfg.OnValueChanged(PSCVars.LobbyShellMap, OnOptOutChanged);
        _cfg.OnValueChanged(PSCVars.LobbyShellMapMuteSounds, OnMuteSoundsChanged);
    }

    public override void Shutdown()
    {
        _cfg.UnsubValueChanged(PSCVars.LobbyShellMap, OnOptOutChanged);
        _cfg.UnsubValueChanged(PSCVars.LobbyShellMapMuteSounds, OnMuteSoundsChanged);

        // The entity manager is already tearing down here; restarting lobby music would try to
        // create a new audio entity and trip the event bus shutdown assert.
        Deactivate(restoreMusic: false);
        base.Shutdown();
    }

    private void OnJoinLobby(TickerJoinLobbyEvent ev)
    {
        _joined = true;
        _serverActive = false;
        _cameraNet = null;
        SendPreference();
    }

    private void OnOptOutChanged(bool enabled)
    {
        if (_joined)
            SendPreference();

        if (!enabled)
            Deactivate();
    }

    private void SendPreference()
    {
        RaiseNetworkEvent(new LobbyShellMapOptOutEvent(!_cfg.GetCVar(PSCVars.LobbyShellMap)));
        RaiseNetworkEvent(new LobbyShellMapMuteSoundsEvent(_cfg.GetCVar(PSCVars.LobbyShellMapMuteSounds)));
    }

    private void OnMuteSoundsChanged(bool muted)
    {
        if (_joined)
            RaiseNetworkEvent(new LobbyShellMapMuteSoundsEvent(muted));
    }

    private void OnShellMapAudio(LobbyShellMapAudioEvent ev)
    {
        if (!_cfg.GetCVar(PSCVars.LobbyShellMap))
            return;

        var coordinates = GetCoordinates(ev.Coordinates);
        _audioSystem.PlayStatic(
            new SoundPathSpecifier(ev.FileName),
            Filter.Local(),
            coordinates,
            false,
            ev.AudioParams);
    }

    private void OnState(LobbyShellMapStateEvent ev)
    {
        _serverActive = ev.Active;
        _cameraNet = ev.Active ? ev.Camera : null;
        _music = ev.Music;
        _cameraZoom = Math.Clamp(ev.Zoom, 0.05f, 2f);

        if (!ev.Active || !_cfg.GetCVar(PSCVars.LobbyShellMap))
        {
            Deactivate();
            return;
        }

        if (_active)
            _audio.SetShellMapMusic(true, _music);
    }

    private void OnFade(LobbyShellMapFadeEvent ev)
    {
        if (!_cfg.GetCVar(PSCVars.LobbyShellMap) || !_serverActive)
            return;

        _fadeTarget = ev.FadeOut ? 1f : 0f;
        _fadeSpeed = 1f / Math.Max(ev.Duration, 0.01f);
    }

    public override void FrameUpdate(float frameTime)
    {
        if (_stateManager.CurrentState is not LobbyState { Lobby: { } lobby })
        {
            if (_active || _camera != null || _previousEye != null)
                Deactivate();

            _serverActive = false;
            _cameraNet = null;
            _joined = false;
            return;
        }

        _joined = true;

        if (!_serverActive ||
            !_cfg.GetCVar(PSCVars.LobbyShellMap) ||
            _cameraNet is not { } net ||
            !TryGetEntity(net, out var cameraOpt) ||
            cameraOpt is not { } camera ||
            !TryComp<EyeComponent>(camera, out var eye) ||
            eye.Eye == null)
        {
            if (_active)
                Deactivate();

            return;
        }

        _camera = camera;

        if (!_active)
        {
            _active = true;
            _previousEye ??= _eyeManager.CurrentEye;
            _shellMapEye = eye.Eye;
            _eyeManager.CurrentEye = eye.Eye;
            _audio.SetShellMapMusic(true, _music);
            lobby.SetShellMapActive(true);
            _fadeAlpha = 0f;
            _fadeTarget = 0f;
        }
        else if (!ReferenceEquals(_eyeManager.CurrentEye, eye.Eye))
        {
            // The audio listener follows the current eye. Keep it on the shell-map camera while the
            // live viewport is visible so positional gunfire is heard instead of being muted as an
            // off-map sound.
            _shellMapEye = eye.Eye;
            _eyeManager.CurrentEye = eye.Eye;
        }

        // The camera's EyeComponent zoom is not networked, so apply the presentation zoom on the
        // client. 1.15 is a normal player's POV plus roughly 15%.
        _shellMapEye = eye.Eye;
        _eyeManager.CurrentEye.Zoom = new Vector2(_cameraZoom, _cameraZoom);
        lobby.SetShellMapEye(eye.Eye);

        _fadeAlpha = MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * frameTime);
        lobby.SetShellMapFade(_fadeAlpha);
    }

    private void Deactivate(bool restoreMusic = true)
    {
        if (_stateManager.CurrentState is LobbyState { Lobby: { } lobby })
        {
            lobby.SetShellMapActive(false);
            lobby.SetShellMapEye(null);
            lobby.SetShellMapFade(0f);
        }

        if (restoreMusic)
            _audio.SetShellMapMusic(false, null);

        // If the shell-map eye is still current when the player leaves the lobby, hand the viewport
        // back to the attached entity's own eye. The old lobby eye may be stale (or on a deleted
        // camera), which otherwise shows up as "main viewport's eye is in nullspace".
        if (_shellMapEye is { } shellMapEye &&
            ReferenceEquals(_eyeManager.CurrentEye, shellMapEye))
        {
            if (_playerManager.LocalEntity is { } local &&
                TryComp<EyeComponent>(local, out var localEye) &&
                localEye.Eye != null)
            {
                _eyeManager.CurrentEye = localEye.Eye;
            }
            else if (_playerManager.LocalEntity == null && _previousEye is { } previous)
            {
                _eyeManager.CurrentEye = previous;
            }
        }

        _previousEye = null;
        _shellMapEye = null;
        _camera = null;
        _active = false;
        _fadeAlpha = 0f;
        _fadeTarget = 0f;
    }

    private static float MoveTowards(float current, float target, float maxDelta)
    {
        if (current < target)
            return MathF.Min(current + maxDelta, target);

        return MathF.Max(current - maxDelta, target);
    }
}
