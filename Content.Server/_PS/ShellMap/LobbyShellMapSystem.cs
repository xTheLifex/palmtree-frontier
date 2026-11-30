using System.Linq;
using System.Numerics;
using Content.Server._PS.ShellMap.Components;
using Content.Server._NF.GC.Components;
using Content.Server.Atmos.Components;
using Content.Server.Body.Components;
using Content.Server.Decals;
using Content.Shared.Decals;
using Content.Server.GameTicking;
using Content.Server.NPC.Components;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Temperature.Components;
using Content.Shared._PS.CCVar;
using Content.Shared._PS.ShellMap;
using Content.Shared._PS.ShellMap.Components;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Atmos.Components;
using Content.Shared.Damage.Components;
using Content.Shared.GameTicking;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Light.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Tag;
using Robust.Server.GameStates;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Server.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Configuration;
using Robust.Shared.ContentPack;
using Robust.Shared.Enums;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Log;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._PS.ShellMap;

/// <summary>
/// Palmtree: runs a prepared shell map for the lobby background. The director spawns marker-driven
/// hostile waves and friendly defenders, keeps the camera cycling through the camera points, and
/// pauses the whole map while nobody is watching. The client renders the camera through a
/// <c>ScalingViewport</c>; the server supplies PVS via a view subscriber.
/// </summary>
public sealed class LobbyShellMapSystem : EntitySystem
{
    private const string CameraPrototype = "ShellMapCamera";
    private const float FollowLerp = 6f;
    private const float CameraSegmentDuration = 30f;
    private const float FadeDuration = 0.5f;
    private const float AirlockRange = 1.6f;

    private static readonly TimeSpan DeadMobDeleteDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan FriendReinforceDelay = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan DebrisDeleteDelay = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan WaveTimeout = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan WaveDelayMin = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan WaveDelayMax = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan InitialDelayMin = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan InitialDelayMax = TimeSpan.FromSeconds(30);

    // Voice-line scheduling. Voice lines are short, so a new attempt every 1.5-3.5 seconds keeps
    // at least one speaker active without ever exceeding two overlapping units.
    private const int MaxConcurrentVoices = 2;
    private static readonly TimeSpan MaxVoiceGap = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan VoiceAttemptMin = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan VoiceAttemptMax = TimeSpan.FromSeconds(3.5);
    private static readonly TimeSpan VoiceRetryDelay = TimeSpan.FromSeconds(0.5);

    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly IResourceManager _resourceManager = default!;
    [Dependency] private readonly IPrototypeManager _prototype = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IEntityManager _entManager = default!;
    [Dependency] private readonly IPlayerManager _players = default!;
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly DecalSystem _decals = default!;
    [Dependency] private readonly MapLoaderSystem _mapLoader = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly SharedViewSubscriberSystem _viewSubscriber = default!;
    [Dependency] private readonly SharedDoorSystem _door = default!;
    [Dependency] private readonly FixtureSystem _fixtures = default!;
    [Dependency] private readonly AccessReaderSystem _accessReader = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly NpcFactionSystem _npcFaction = default!;
    [Dependency] private readonly BatterySystem _battery = default!;
    [Dependency] private readonly TagSystem _tag = default!;

    private readonly List<EntityUid> _cameraMarkers = new();
    private readonly List<HostileSpawner> _hostileSpawners = new();
    private readonly List<FriendlySpawner> _friendlySpawners = new();
    private readonly Dictionary<EntityUid, FriendlySpawner> _friendlyByMarker = new();
    private readonly List<EntityUid> _friendlyRespawnMarkers = new();
    private readonly List<EntityUid> _goalMarkers = new();
    private readonly Dictionary<EntityUid, TimeSpan> _debris = new();
    private readonly HashSet<EntityUid> _initialEntities = new();
    private readonly HashSet<ICommonSession> _lobbySessions = new();
    private readonly HashSet<ICommonSession> _viewers = new();
    private readonly HashSet<ICommonSession> _optedOut = new();
    private readonly HashSet<ICommonSession> _mutedAudioSessions = new();
    private readonly List<ActiveVoice> _activeVoices = new();
    private readonly List<string> _recentVoiceLines = new();
    private bool _filteringShellMapAudio;

    private ISawmill _sawmill = default!;
    private MapId _mapId = MapId.Nullspace;
    private EntityUid _mapUid;
    private EntityUid _gridUid;
    private EntityUid? _camera;
    private EntityUid? _focus;
    private EntityUid? _fallbackGoalMarker;
    private bool _fallbackFadePending;
    private TimeSpan _fallbackFadeEnd;
    private int _cameraIndex;
    private int _cameraNextIndex;
    private bool _cameraCycleInitialized;
    private TimeSpan _cameraSegmentStart;
    private TimeSpan _activeTime;
    private TimeSpan _nextAirlockUpdate;
    private TimeSpan _nextCleanup;
    private TimeSpan _nextDecalCleanup;
    private TimeSpan _nextVoiceAttempt;
    private TimeSpan _lastVoiceStart;
    private bool _enabled;
    private bool _loadAttempted;
    private bool _started;
    private ShellMapPrototype? _scenario;

    private sealed class HostileSpawner
    {
        public EntityUid Marker;
        public EntProtoId Prototype = default!;
        public EntProtoId? RarePrototype;
        public float RareChance;
        public ProtoId<NpcFactionPrototype>? Faction;
        public bool Godmode;
        public bool Static;
        public int WaveMin;
        public int WaveMax;
        public TimeSpan WaveTimeout;
        public TimeSpan WaveDelayMin;
        public TimeSpan WaveDelayMax;
        public TimeSpan InitialDelayMin;
        public TimeSpan InitialDelayMax;
        public readonly List<EntityUid> Wave = new();
        public TimeSpan WaveStart;
        public TimeSpan NextWaveAt;
        public bool WaveActive;
    }

    private sealed class FriendlySpawner
    {
        public EntityUid Marker;
        public EntProtoId Prototype = default!;
        public EntProtoId? RarePrototype;
        public float RareChance;
        public ProtoId<NpcFactionPrototype>? Faction;
        public bool Godmode;
        public bool Static;
        public EntityUid? Actor;
        public TimeSpan ReinforceAt;
    }

    public override void Initialize()
    {
        base.Initialize();

        _sawmill = Logger.GetSawmill("lobby.shellmap");

        SubscribeLocalEvent<PlayerJoinedLobbyEvent>(OnPlayerJoinedLobby);
        SubscribeLocalEvent<PlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestartCleanup);
        SubscribeLocalEvent<ShellMapActorComponent, MobStateChangedEvent>(OnActorMobStateChanged);
        SubscribeLocalEvent<ShellMapActorComponent, EntityTerminatingEvent>(OnActorTerminating);
        SubscribeLocalEvent<AudioComponent, EntParentChangedMessage>(OnShellMapAudioParentChanged);
        SubscribeNetworkEvent<LobbyShellMapOptOutEvent>(OnOptOut);
        SubscribeNetworkEvent<LobbyShellMapMuteSoundsEvent>(OnMuteSoundsPreference);
        _cfg.OnValueChanged(PSCVars.LobbyShellMapZoom, OnShellMapZoomChanged);

        _players.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    public override void Shutdown()
    {
        _cfg.UnsubValueChanged(PSCVars.LobbyShellMapZoom, OnShellMapZoomChanged);
        _players.PlayerStatusChanged -= OnPlayerStatusChanged;
        base.Shutdown();
    }

    public override void Update(float frameTime)
    {
        if (!_loadAttempted)
        {
            _loadAttempted = true;
            _enabled = _cfg.GetCVar(PSCVars.LobbyShellMapEnabled);

            if (_enabled)
            {
                if (TrySelectScenario(out var scenario))
                {
                    _scenario = scenario;
                    TryLoadShellMap();
                }
                else
                {
                    _enabled = false;
                }
            }
        }

        if (!_enabled)
            return;

        if (!TryGetCamera(out _))
        {
            _viewers.Clear();
            SpawnCamera();

            if (!TryGetCamera(out _))
                return;

            AddExistingLobbyViewers();
        }

        if (_mapId == MapId.Nullspace || !_map.MapExists(_mapId))
        {
            ResetMap();
            return;
        }

        // No observer: freeze the map and all shell-map timers.
        if (_viewers.Count == 0)
        {
            if (!_map.IsPaused(_mapId))
                _map.SetPaused(_mapId, true);
            return;
        }

        if (_map.IsPaused(_mapId))
            _map.SetPaused(_mapId, false);

        if (!_started)
            StartScenario();

        _activeTime += TimeSpan.FromSeconds(frameTime);

        UpdateDeadActors();

        switch (_scenario?.Director)
        {
            case ShellMapDirector.Defense:
                UpdateDefenseDirector();
                break;
            case ShellMapDirector.Passive:
                UpdatePassiveDirector();
                break;
        }

        UpdateAirlocks();
        UpdateCleanup();
        UpdateCamera(frameTime);
    }

    private bool TrySelectScenario(out ShellMapPrototype scenario)
    {
        scenario = default!;

        var scenarios = _prototype.EnumeratePrototypes<ShellMapPrototype>()
            .OrderBy(p => p.ID)
            .ToList();

        if (scenarios.Count == 0)
        {
            _sawmill.Error("No shellMap prototypes are defined.");
            return false;
        }

        var available = scenarios
            .Where(p => _resourceManager.ContentFileExists(p.MapPath))
            .ToList();

        var requested = _cfg.GetCVar(PSCVars.LobbyShellMapScenario);

        if (!string.Equals(requested, "Random", StringComparison.OrdinalIgnoreCase))
        {
            var forced = scenarios.FirstOrDefault(p =>
                string.Equals(p.ID, requested, StringComparison.OrdinalIgnoreCase));

            if (forced != null && _resourceManager.ContentFileExists(forced.MapPath))
            {
                scenario = forced;
                _sawmill.Info($"Selected forced shell map scenario '{scenario.ID}'.");
                return true;
            }

            _sawmill.Warning(
                $"Shell map scenario '{requested}' is unavailable; falling back to a random implemented scenario.");
        }

        if (available.Count == 0)
        {
            _sawmill.Error("No implemented shell map scenarios found (no map files exist).");
            return false;
        }

        scenario = _random.Pick(available);
        _sawmill.Info($"Selected random shell map scenario '{scenario.ID}'.");
        return true;
    }

    private void TryLoadShellMap()
    {
        if (_scenario == null)
        {
            _enabled = false;
            return;
        }

        var mapPath = _scenario.MapPath;

        if (!_resourceManager.ContentFileExists(mapPath))
        {
            _sawmill.Info($"Shell map scenario '{_scenario.ID}' has no map file at '{mapPath}'; live lobby background disabled.");
            _enabled = false;
            return;
        }

        var options = DeserializationOptions.Default with { InitializeMaps = true };

        // Keep the station/default map on id 1. Reserve a high id for the shell map so old systems
        // and admin commands never mistake map 1 for the lobby map.
        MapId shellMapId = default;
        for (var id = 10; id < 1000; id++)
        {
            var candidate = new MapId(id);
            if (_map.MapExists(candidate))
                continue;

            shellMapId = candidate;
            break;
        }

        if (shellMapId == default)
        {
            _sawmill.Error("Could not find a free map id (10+) for the lobby shell map.");
            _enabled = false;
            return;
        }

        if (!_mapLoader.TryLoadMapWithId(shellMapId, new ResPath(mapPath), out var map, out var grids, options) || map == null)
        {
            _sawmill.Error($"Failed to load lobby shell map '{mapPath}' (map {shellMapId}).");
            _enabled = false;
            return;
        }

        _mapUid = map.Value.Owner;
        _mapId = map.Value.Comp.MapId;
        _gridUid = grids is { Count: > 0 } ? grids.First().Owner : default;

        if (!_map.IsInitialized(_mapId))
            _map.InitializeMap(_mapUid);

        // The shell map has no atmos simulation at all. Removing these components is cheaper than
        // keeping an empty atmosphere grid and also prevents any shell-map mob from needing air.
        if (grids != null)
        {
            foreach (var grid in grids)
            {
                RemComp<GridAtmosphereComponent>(grid.Owner);
                RemComp<GasTileOverlayComponent>(grid.Owner);
            }
        }

        _map.SetPaused(_mapId, true);
        _sawmill.Info($"Loaded lobby shell map '{mapPath}' (scenario {_scenario.ID}, map {_mapId}).");

        // The NF deletion census normally only walks the default and FTL maps, but the shell map
        // must never be culled if that ever changes. Keep the grid and every mob on it exempt.
        if (_gridUid != default)
        {
            var gridExempt = EnsureComp<DeletionCensusExemptComponent>(_gridUid);
            gridExempt.PassOnGridSplit = true;
        }

        CacheMarkers();
        SetupAirlocks();
        ApplyMobExemptions();
        MakeLightsInvulnerable();
        MakeWallsIndestructible();
        SpawnCamera();
        AddExistingLobbyViewers();
    }

    private void CacheMarkers()
    {
        _cameraMarkers.Clear();
        _hostileSpawners.Clear();
        _friendlySpawners.Clear();
        _friendlyByMarker.Clear();
        _friendlyRespawnMarkers.Clear();
        _goalMarkers.Clear();

        var cameraQuery = AllEntityQuery<ShellMapCameraPointComponent, TransformComponent>();
        while (cameraQuery.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == _mapId)
                _cameraMarkers.Add(uid);
        }

        SortCameraMarkers();

        var spawnQuery = AllEntityQuery<ShellMapHostileSpawnMarkerComponent, TransformComponent>();
        while (spawnQuery.MoveNext(out var uid, out var marker, out var xform))
        {
            if (xform.MapID != _mapId)
                continue;

            if (!_prototype.HasIndex<EntityPrototype>(marker.Prototype))
            {
                _sawmill.Error($"Shell map spawn marker {ToPrettyString(uid)} has unknown prototype '{marker.Prototype}'.");
                continue;
            }

            if (HasComp<ShellMapFriendlySpawnMarkerComponent>(uid))
            {
                var friendly = new FriendlySpawner
                {
                    Marker = uid,
                    Prototype = marker.Prototype,
                    RarePrototype = marker.RarePrototype,
                    RareChance = marker.RareChance,
                    Faction = marker.Faction,
                    Godmode = marker.Godmode,
                    Static = marker.Static,
                };

                _friendlySpawners.Add(friendly);
                _friendlyByMarker[uid] = friendly;
                continue;
            }

            _hostileSpawners.Add(new HostileSpawner
            {
                Marker = uid,
                Prototype = marker.Prototype,
                RarePrototype = marker.RarePrototype,
                RareChance = marker.RareChance,
                Faction = marker.Faction,
                Godmode = marker.Godmode,
                Static = marker.Static,
                WaveMin = Math.Max(1, marker.WaveMin),
                WaveMax = Math.Max(Math.Max(1, marker.WaveMin), marker.WaveMax),
                WaveTimeout = marker.WaveTimeout > TimeSpan.Zero ? marker.WaveTimeout : WaveTimeout,
                WaveDelayMin = marker.WaveDelayMin,
                WaveDelayMax = marker.WaveDelayMax,
                InitialDelayMin = marker.InitialDelayMin,
                InitialDelayMax = marker.InitialDelayMax,
            });
        }

        var respawnQuery = AllEntityQuery<ShellMapFriendlyRespawnMarkerComponent, TransformComponent>();
        while (respawnQuery.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == _mapId)
                _friendlyRespawnMarkers.Add(uid);
        }

        var goalQuery = AllEntityQuery<ShellMapNpcGoalComponent, TransformComponent>();
        while (goalQuery.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == _mapId)
                _goalMarkers.Add(uid);
        }

        if (_gridUid == default)
        {
            var anyMarker = _cameraMarkers.FirstOrDefault();
            if (anyMarker != default)
                _gridUid = Transform(anyMarker).GridUid ?? default;
        }
    }

    private void SortCameraMarkers()
    {
        if (_cameraMarkers.Count < 2)
            return;

        var positions = _cameraMarkers.ToDictionary(x => x, x => _transform.GetWorldPosition(x));
        var remaining = _cameraMarkers.ToList();
        var start = remaining
            .OrderBy(uid => positions[uid].X)
            .ThenByDescending(uid => positions[uid].Y)
            .First();

        _cameraMarkers.Clear();
        _cameraMarkers.Add(start);
        remaining.Remove(start);

        while (remaining.Count > 0)
        {
            var last = positions[_cameraMarkers[^1]];
            var next = remaining
                .OrderBy(uid => Vector2.DistanceSquared(positions[uid], last))
                .ThenBy(uid => positions[uid].Y)
                .First();

            _cameraMarkers.Add(next);
            remaining.Remove(next);
        }
    }

    private void StartScenario()
    {
        _started = true;

        _initialEntities.Clear();
        var initialQuery = EntityQueryEnumerator<TransformComponent>();
        while (initialQuery.MoveNext(out var uid, out var xform))
        {
            if (xform.MapID == _mapId)
                _initialEntities.Add(uid);
        }

        _nextDecalCleanup = _activeTime + DebrisDeleteDelay;

        switch (_scenario?.Director)
        {
            case ShellMapDirector.Defense:
                StartDefenseDirector();
                break;
            case ShellMapDirector.Passive:
                StartPassiveDirector();
                break;
            case ShellMapDirector.None:
            default:
                _sawmill.Info($"Shell map scenario '{_scenario?.ID}' has no director.");
                break;
        }
    }

    private void StartDefenseDirector()
    {
        foreach (var spawner in _hostileSpawners)
        {
            spawner.WaveActive = false;
            spawner.NextWaveAt = _activeTime + RandomDuration(spawner.InitialDelayMin, spawner.InitialDelayMax);
        }

        foreach (var friendly in _friendlySpawners)
            SpawnInitialFriendly(friendly);

        _sawmill.Info(
            $"Defense director started ({_hostileSpawners.Count} hostile markers, {_friendlySpawners.Count} friendly markers).");
    }

    private void StartPassiveDirector()
    {
        // WIP: beach-specific passive behavior goes here once it is designed.
        _sawmill.Info($"Passive director started for shell map scenario '{_scenario?.ID}' (no behavior yet).");
    }

    private void UpdateDefenseDirector()
    {
        UpdateHostiles();
        UpdateFriendlies();
        UpdateActors();
        RefillAmmo();
        UpdateVoices();
    }

    private void UpdatePassiveDirector()
    {
        // WIP: beach-specific passive behavior goes here once it is designed.
    }

    private void UpdateHostiles()
    {
        foreach (var spawner in _hostileSpawners)
        {
            if (!_entManager.EntityExists(spawner.Marker))
                continue;

            if (!spawner.WaveActive)
            {
                if (_activeTime >= spawner.NextWaveAt)
                    SpawnWave(spawner);
                continue;
            }

            if (_activeTime >= spawner.WaveStart + spawner.WaveTimeout)
            {
                ClearWave(spawner);
                SpawnWave(spawner);
                continue;
            }

            spawner.Wave.RemoveAll(uid => !_entManager.EntityExists(uid) || !IsAlive(uid));
            if (spawner.Wave.Count > 0)
                continue;

            spawner.WaveActive = false;
            spawner.NextWaveAt = _activeTime + RandomDuration(spawner.WaveDelayMin, spawner.WaveDelayMax);
        }
    }

    private void SpawnWave(HostileSpawner spawner)
    {
        if (!_entManager.EntityExists(spawner.Marker))
            return;

        var count = _random.Next(spawner.WaveMin, spawner.WaveMax + 1);
        var markerCoords = Transform(spawner.Marker).Coordinates;

        for (var i = 0; i < count; i++)
        {
            var proto = spawner.RarePrototype is { } rareId && _random.Prob(spawner.RareChance)
                ? rareId
                : spawner.Prototype;
            var offset = new Vector2(_random.NextFloat(-0.25f, 0.25f), _random.NextFloat(-0.25f, 0.25f));
            var spawned = _entManager.SpawnEntity(proto, markerCoords.Offset(offset));

            var actor = EnsureComp<ShellMapActorComponent>(spawned);
            actor.SpawnMarker = spawner.Marker;
            actor.HostileMarker = spawner.Marker;
            actor.Static = spawner.Static;
            actor.Godmode = spawner.Godmode;
            actor.Friendly = false;

            StripAtmos(spawned);
            EnsureComp<DeletionCensusExemptComponent>(spawned);
            ApplyFaction(spawned, spawner.Faction);
            ApplyActorState(spawned, actor);
            AssignGoal(spawned, markerCoords);

            if (spawner.Static)
            {
                _transform.AnchorEntity(spawned);
                actor.AnchoredAtGoal = true;
            }

            spawner.Wave.Add(spawned);
        }

        spawner.WaveActive = true;
        spawner.WaveStart = _activeTime;
        spawner.NextWaveAt = TimeSpan.Zero;
    }

    private void ClearWave(HostileSpawner spawner)
    {
        foreach (var uid in spawner.Wave)
        {
            if (!_entManager.EntityExists(uid))
                continue;

            if (TryComp<ShellMapActorComponent>(uid, out var actor))
                actor.HostileMarker = null;

            _entManager.QueueDeleteEntity(uid);
        }

        spawner.Wave.Clear();
        spawner.WaveActive = false;
        spawner.NextWaveAt = _activeTime;
    }

    private void SpawnInitialFriendly(FriendlySpawner friendly)
    {
        if (friendly.Actor is { } existing && _entManager.EntityExists(existing))
            return;

        if (!_entManager.EntityExists(friendly.Marker))
            return;

        var spawned = SpawnFriendlyActor(friendly, Transform(friendly.Marker).Coordinates, PickFriendlyPrototype(friendly), true);
        friendly.Actor = spawned;
    }

    private EntityUid? SpawnFriendlyReplacement(FriendlySpawner friendly)
    {
        if (!_entManager.EntityExists(friendly.Marker) || _friendlyRespawnMarkers.Count == 0)
            return null;

        var respawn = GetNearestRespawn(friendly.Marker);
        if (respawn == default)
            return null;

        if (!TryComp<ShellMapFriendlyRespawnMarkerComponent>(respawn, out var respawnMarker))
            return null;

        var spawned = SpawnFriendlyActor(friendly, Transform(respawn).Coordinates, PickFriendlyPrototype(friendly), false);
        if (spawned is not { } uid)
            return null;

        var goal = EnsureComp<ShellMapGoalComponent>(uid);
        goal.Target = Transform(friendly.Marker).Coordinates;
        goal.Marker = friendly.Marker;
        goal.Reached = false;

        if (TryComp<ShellMapActorComponent>(uid, out var actor))
            actor.AnchorWhenReached = friendly.Static;

        return uid;
    }

    private EntProtoId PickFriendlyPrototype(FriendlySpawner friendly)
    {
        if (friendly.RarePrototype is { } rare && _random.Prob(friendly.RareChance))
            return rare;

        return friendly.Prototype;
    }

    private EntityUid? SpawnFriendlyActor(
        FriendlySpawner friendly,
        EntityCoordinates coords,
        EntProtoId prototype,
        bool initial)
    {
        if (!_prototype.HasIndex<EntityPrototype>(prototype))
            return null;

        var spawned = _entManager.SpawnEntity(prototype, coords);
        var actor = EnsureComp<ShellMapActorComponent>(spawned);
        actor.SpawnMarker = friendly.Marker;
        actor.FriendlyMarker = friendly.Marker;
        actor.Friendly = true;
        actor.Static = friendly.Static;
        actor.Godmode = friendly.Godmode;
        actor.InitialSpawn = initial;
        actor.AnchorWhenReached = !initial && friendly.Static;

        StripAtmos(spawned);
        EnsureComp<DeletionCensusExemptComponent>(spawned);
        ApplyFaction(spawned, friendly.Faction);
        ApplyActorState(spawned, actor);

        if (initial && friendly.Static)
        {
            _transform.AnchorEntity(spawned);
            actor.AnchoredAtGoal = true;
        }

        return spawned;
    }

    private void UpdateFriendlies()
    {
        foreach (var friendly in _friendlySpawners)
        {
            if (!_entManager.EntityExists(friendly.Marker))
                continue;

            if (friendly.Actor is { } actor && _entManager.EntityExists(actor))
            {
                if (IsAlive(actor))
                    continue;

                friendly.Actor = null;
                if (friendly.ReinforceAt == TimeSpan.Zero)
                    friendly.ReinforceAt = _activeTime + FriendReinforceDelay;
            }

            if (friendly.ReinforceAt == TimeSpan.Zero || _activeTime < friendly.ReinforceAt)
                continue;

            var replacement = SpawnFriendlyReplacement(friendly);
            if (replacement is { } uid)
            {
                friendly.Actor = uid;
                friendly.ReinforceAt = TimeSpan.Zero;
            }
            else
            {
                // No valid respawn point/prototype yet; retry a little later.
                friendly.ReinforceAt = _activeTime + TimeSpan.FromSeconds(10);
            }
        }
    }

    private void UpdateActors()
    {
        var query = EntityQueryEnumerator<ShellMapActorComponent, ShellMapGoalComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var actor, out var goal, out var xform))
        {
            if (!actor.AnchorWhenReached || !goal.Reached || actor.AnchoredAtGoal || !IsAlive(uid))
                continue;

            if (xform.Anchored)
            {
                actor.AnchoredAtGoal = true;
                continue;
            }

            if (_transform.AnchorEntity(uid))
                actor.AnchoredAtGoal = true;
        }
    }

    private void UpdateDeadActors()
    {
        if (_entManager.EntityExists(_camera) && _focus is { } focus)
        {
            if (!IsAlive(focus))
            {
                _focus = null;
                BeginFallbackFade();
            }
        }

        var query = EntityQueryEnumerator<ShellMapActorComponent, MobStateComponent>();
        while (query.MoveNext(out var uid, out var actor, out var mob))
        {
            if (IsAlive(uid, mob))
            {
                if (actor.DeleteAt != TimeSpan.Zero)
                    actor.DeleteAt = TimeSpan.Zero;
                continue;
            }

            if (actor.DeleteAt == TimeSpan.Zero)
                MarkActorDead(uid);

            if (actor.DeleteAt != TimeSpan.Zero && _activeTime >= actor.DeleteAt)
            {
                actor.DeleteAt = TimeSpan.Zero;
                _entManager.QueueDeleteEntity(uid);
            }
        }
    }

    private void UpdateCleanup()
    {
        if (_activeTime < _nextCleanup)
            return;

        _nextCleanup = _activeTime + TimeSpan.FromSeconds(1);

        if (_activeTime >= _nextDecalCleanup)
        {
            _nextDecalCleanup = _activeTime + DebrisDeleteDelay;
            CleanCombatDecals();
        }

        foreach (var uid in _debris.Keys.ToList())
        {
            if (!_entManager.EntityExists(uid))
                _debris.Remove(uid);
        }

        var query = EntityQueryEnumerator<TransformComponent>();
        while (query.MoveNext(out var uid, out var xform))
        {
            if (xform.MapID != _mapId || xform.ParentUid != _gridUid)
                continue;

            if (_initialEntities.Contains(uid) ||
                HasComp<ShellMapActorComponent>(uid) ||
                HasComp<ShellMapAirlockComponent>(uid) ||
                HasComp<ShellMapCameraPointComponent>(uid) ||
                HasComp<ShellMapNpcGoalComponent>(uid) ||
                HasComp<ShellMapHostileSpawnMarkerComponent>(uid) ||
                HasComp<ShellMapFriendlyRespawnMarkerComponent>(uid) ||
                HasComp<MobStateComponent>(uid))
            {
                continue;
            }

            if (!_debris.TryGetValue(uid, out var seenAt))
            {
                _debris[uid] = _activeTime;
                continue;
            }

            if (_activeTime - seenAt < DebrisDeleteDelay)
                continue;

            _debris.Remove(uid);
            _entManager.QueueDeleteEntity(uid);
        }
    }

    private void CleanCombatDecals()
    {
        if (_gridUid == default || !TryComp<MapGridComponent>(_gridUid, out var grid))
            return;

        var decals = _decals.GetDecalsIntersecting(_gridUid, grid.LocalAABB);
        foreach (var (id, decal) in decals)
        {
            if (!decal.Cleanable || decal.Color is not { } color)
                continue;

            // Blood is the main red combat decal on the shell map. Leave non-red dirt/graffiti alone.
            if (color.R > 0.35f && color.R > color.G * 1.4f && color.R > color.B * 1.4f)
                _decals.RemoveDecal(_gridUid, id);
        }
    }

    private sealed class ActiveVoice
    {
        public EntityUid Speaker;
        public TimeSpan EndsAt;
    }

    private void UpdateVoices()
    {
        for (var i = _activeVoices.Count - 1; i >= 0; i--)
        {
            if (_activeVoices[i].EndsAt <= _activeTime)
                _activeVoices.RemoveAt(i);
        }

        if (_viewers.Count == 0 || _activeVoices.Count >= MaxConcurrentVoices)
            return;

        // Keep at least one speaker active. The five-second fallback also covers the case where
        // the organic 1.5-3.5 second attempts were skipped because both voice slots were busy.
        var forced = _activeTime - _lastVoiceStart >= MaxVoiceGap;
        if (!forced && _activeTime < _nextVoiceAttempt)
            return;

        var candidates = new List<(EntityUid Uid, ShellMapActorComponent Actor, ShellMapVoiceComponent Voice)>();

        var query = EntityQueryEnumerator<ShellMapVoiceComponent, ShellMapActorComponent, MobStateComponent>();
        while (query.MoveNext(out var uid, out var voice, out var actor, out var mob))
        {
            if (!actor.Friendly || !IsAlive(uid, mob) || actor.NextVoiceAt > _activeTime)
                continue;

            if (!HasComp<NPCRangedCombatComponent>(uid) && !HasComp<NPCMeleeCombatComponent>(uid))
                continue;

            if (_activeVoices.Exists(active => active.Speaker == uid))
                continue;

            if (!_prototype.TryIndex(voice.Collection, out var candidateCollection) ||
                candidateCollection.PickFiles.Count == 0)
            {
                continue;
            }

            candidates.Add((uid, actor, voice));
        }

        if (candidates.Count == 0)
        {
            _nextVoiceAttempt = _activeTime + VoiceRetryDelay;
            return;
        }

        var (speaker, speakerActor, speakerVoice) = _random.Pick(candidates);
        var collection = _prototype.Index<SoundCollectionPrototype>(speakerVoice.Collection);
        var path = PickVoiceLine(speakerActor, collection);
        var key = path.ToString();
        var resolved = new ResolvedPathSpecifier(path);
        var length = _audio.GetAudioLength(resolved);

        if (length <= TimeSpan.Zero)
        {
            _nextVoiceAttempt = _activeTime + VoiceRetryDelay;
            return;
        }

        var audioParams = new AudioParams
        {
            Volume = speakerVoice.Volume,
            MaxDistance = speakerVoice.MaxDistance,
            ReferenceDistance = speakerVoice.ReferenceDistance,
            RolloffFactor = speakerVoice.RolloffFactor,
        };

        // Send explicitly to lobby viewers: they have no attached entity, so normal PVS would
        // never include the voice audio entity.
        var played = _audio.PlayEntity(
            resolved,
            Filter.Empty().AddPlayers(_viewers),
            speaker,
            false,
            audioParams);

        if (played == null)
        {
            _nextVoiceAttempt = _activeTime + VoiceRetryDelay;
            return;
        }

        speakerActor.NextVoiceAt = _activeTime + length +
                                   RandomDuration(speakerVoice.CooldownMin, speakerVoice.CooldownMax);

        speakerActor.RecentVoiceLines.Add(key);
        if (speakerActor.RecentVoiceLines.Count > 2)
            speakerActor.RecentVoiceLines.RemoveAt(0);

        _recentVoiceLines.Add(key);
        if (_recentVoiceLines.Count > 2)
            _recentVoiceLines.RemoveAt(0);

        _activeVoices.Add(new ActiveVoice
        {
            Speaker = speaker,
            EndsAt = _activeTime + length,
        });

        _lastVoiceStart = _activeTime;
        _nextVoiceAttempt = _activeTime + RandomDuration(VoiceAttemptMin, VoiceAttemptMax);
    }

    private ResPath PickVoiceLine(ShellMapActorComponent actor, SoundCollectionPrototype collection)
    {
        var lines = collection.PickFiles;

        // Prefer a line neither this actor nor the last two global callouts used. If that leaves
        // nothing, relax the global history first, then the per-actor history ("if possible").
        var filtered = lines
            .Where(path =>
            {
                var key = path.ToString();
                return !actor.RecentVoiceLines.Contains(key) && !_recentVoiceLines.Contains(key);
            })
            .ToList();

        if (filtered.Count == 0)
        {
            filtered = lines
                .Where(path => !actor.RecentVoiceLines.Contains(path.ToString()))
                .ToList();
        }

        if (filtered.Count == 0)
            filtered = lines;

        return _random.Pick(filtered);
    }

    private void RefillAmmo()
    {
        var basicQuery = EntityQueryEnumerator<ShellMapActorComponent, BasicEntityAmmoProviderComponent>();
        while (basicQuery.MoveNext(out var uid, out _, out var ammo))
        {
            if (ammo.Capacity is not { } capacity || ammo.Count >= capacity)
                continue;

            ammo.Count = capacity;
            Dirty(uid, ammo);
        }

        var batteryQuery = EntityQueryEnumerator<ShellMapActorComponent, BatteryComponent>();
        while (batteryQuery.MoveNext(out var uid, out _, out var battery))
        {
            // BatteryAmmoProviderComponent is abstract and not registered, so query the concrete
            // providers instead of the base type. SetCharge raises the event that refreshes Shots.
            if (!HasComp<HitscanBatteryAmmoProviderComponent>(uid) &&
                !HasComp<ProjectileBatteryAmmoProviderComponent>(uid))
            {
                continue;
            }

            if (battery.CurrentCharge < battery.MaxCharge)
                _battery.SetCharge(uid, battery.MaxCharge, battery);
        }
    }

    private void UpdateAirlocks()
    {
        if (_activeTime < _nextAirlockUpdate)
            return;

        _nextAirlockUpdate = _activeTime + TimeSpan.FromSeconds(0.25);

        var actorPositions = new List<Vector2>();
        var actorQuery = EntityQueryEnumerator<ShellMapActorComponent, MobStateComponent, TransformComponent>();
        while (actorQuery.MoveNext(out var uid, out _, out var mob, out var xform))
        {
            if (xform.MapID == _mapId && IsAlive(uid, mob))
                actorPositions.Add(_transform.GetWorldPosition(xform));
        }

        var query = EntityQueryEnumerator<ShellMapAirlockComponent, DoorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var shell, out var door, out var xform))
        {
            if (!shell.Animate || xform.MapID != _mapId)
                continue;

            var position = _transform.GetWorldPosition(xform);
            var rangeSq = shell.Range * shell.Range;
            var near = actorPositions.Any(other => Vector2.DistanceSquared(position, other) <= rangeSq);

            if (near && door.State is DoorState.Closed or DoorState.Closing)
                _door.TryOpen(uid, door, quiet: true);
            else if (!near && door.State is DoorState.Open or DoorState.Opening)
                _door.TryClose(uid, door);
        }
    }

    private void SetupAirlocks()
    {
        var query = AllEntityQuery<AirlockComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var airlock, out var xform))
        {
            if (xform.MapID != _mapId)
                continue;

            var shell = EnsureComp<ShellMapAirlockComponent>(uid);
            shell.Animate = !IsLockedAirlock(uid);

            if (TryComp<FixturesComponent>(uid, out var fixtures))
            {
                foreach (var fixtureId in fixtures.Fixtures.Keys.ToList())
                    _fixtures.DestroyFixture(uid, fixtureId, updates: false);
            }

            if (TryComp<AccessReaderComponent>(uid, out var access))
                _accessReader.SetActive(new Entity<AccessReaderComponent>(uid, access), false);

            if (TryComp<ApcPowerReceiverComponent>(uid, out var power))
                power.NeedsPower = false;
        }
    }

    private bool IsLockedAirlock(EntityUid uid)
    {
        var prototype = _entManager.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID;
        if (prototype != null && prototype.Contains("Locked", StringComparison.OrdinalIgnoreCase))
            return true;

        return TryComp<AccessReaderComponent>(uid, out var access) && access.AccessLists.Count > 0;
    }

    private void AssignGoal(EntityUid actor, EntityCoordinates from)
    {
        if (!TryFindNearestGoal(from, out var marker, out var coords))
            return;

        var goal = EnsureComp<ShellMapGoalComponent>(actor);
        goal.Target = coords;
        goal.Marker = marker;
        goal.Reached = false;
    }

    private bool TryFindNearestGoal(EntityCoordinates from, out EntityUid marker, out EntityCoordinates coords)
    {
        marker = default;
        coords = default;
        var best = float.MaxValue;

        foreach (var goal in _goalMarkers)
        {
            if (!_entManager.EntityExists(goal))
                continue;

            var goalCoords = Transform(goal).Coordinates;
            if (!from.TryDistance(_entManager, goalCoords, out var distance) || distance >= best)
                continue;

            best = distance;
            marker = goal;
            coords = goalCoords;
        }

        return marker != default;
    }

    private EntityUid GetNearestRespawn(EntityUid friendlyMarker)
    {
        EntityUid best = default;
        var bestDistance = float.MaxValue;
        var from = _transform.GetWorldPosition(friendlyMarker);

        foreach (var respawn in _friendlyRespawnMarkers)
        {
            if (!_entManager.EntityExists(respawn))
                continue;

            var distance = Vector2.DistanceSquared(from, _transform.GetWorldPosition(respawn));
            if (distance >= bestDistance)
                continue;

            bestDistance = distance;
            best = respawn;
        }

        return best;
    }

    private void ApplyFaction(EntityUid uid, ProtoId<NpcFactionPrototype>? faction)
    {
        if (faction is not { } factionId)
            return;

        _npcFaction.ClearFactions(uid, false);
        _npcFaction.AddFaction(uid, factionId);
    }

    private void ApplyActorState(EntityUid uid, ShellMapActorComponent actor)
    {
        if (!actor.Godmode)
            return;

        EnsureComp<GodmodeComponent>(uid);
    }

    private void ApplyMobExemptions()
    {
        var query = AllEntityQuery<MobStateComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == _mapId)
                EnsureComp<DeletionCensusExemptComponent>(uid);
        }
    }

    private void MakeLightsInvulnerable()
    {
        var powered = AllEntityQuery<PoweredLightComponent, TransformComponent>();
        while (powered.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == _mapId)
                EnsureComp<GodmodeComponent>(uid);
        }

        var bulbs = AllEntityQuery<LightBulbComponent, TransformComponent>();
        while (bulbs.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == _mapId)
                EnsureComp<GodmodeComponent>(uid);
        }

        var pointLights = AllEntityQuery<PointLightComponent, TransformComponent>();
        while (pointLights.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == _mapId)
                EnsureComp<GodmodeComponent>(uid);
        }
    }

    private void MakeWallsIndestructible()
    {
        var query = AllEntityQuery<TagComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == _mapId && _tag.HasTag(uid, "Wall"))
                EnsureComp<GodmodeComponent>(uid);
        }
    }

    private void StripAtmos(EntityUid uid)
    {
        RemComp<AtmosExposedComponent>(uid);
        RemComp<TemperatureComponent>(uid);
        RemComp<ThermalRegulatorComponent>(uid);
        RemComp<BarotraumaComponent>(uid);
        RemComp<MovedByPressureComponent>(uid);
    }

    private void UpdateCamera(float frameTime)
    {
        if (!TryGetCamera(out var camera))
            return;

        // Remove camera markers that were deleted. If the count changes, restart the loop.
        var before = _cameraMarkers.Count;
        _cameraMarkers.RemoveAll(uid => !_entManager.EntityExists(uid));
        if (_cameraMarkers.Count != before)
            _cameraCycleInitialized = false;

        if (_cameraMarkers.Count > 0)
        {
            _focus = null;
            _fallbackGoalMarker = null;
            _fallbackFadePending = false;
            UpdateCameraCycle(camera);
            return;
        }

        if (_fallbackFadePending)
        {
            if (_activeTime < _fallbackFadeEnd)
                return;

            _fallbackFadePending = false;
            PickFallbackTarget(camera);
            SendFade(false);
            return;
        }

        if (_focus is { } focus && _entManager.EntityExists(focus) && IsAlive(focus))
        {
            var target = _transform.GetWorldPosition(focus);
            var current = _transform.GetWorldPosition(camera);
            var t = 1f - MathF.Exp(-FollowLerp * frameTime);
            _transform.SetWorldPosition(camera, Vector2.Lerp(current, target, t));
            return;
        }

        if (_fallbackGoalMarker is { } goal && _entManager.EntityExists(goal))
        {
            _transform.SetWorldPosition(camera, _transform.GetWorldPosition(goal));
            return;
        }

        BeginFallbackFade();
    }

    private void UpdateCameraCycle(EntityUid camera)
    {
        if (_cameraMarkers.Count == 1)
        {
            _transform.SetWorldPosition(camera, _transform.GetWorldPosition(_cameraMarkers[0]));
            _cameraCycleInitialized = true;
            return;
        }

        if (!_cameraCycleInitialized || _cameraIndex >= _cameraMarkers.Count || _cameraNextIndex >= _cameraMarkers.Count)
        {
            _cameraIndex = 0;
            _cameraNextIndex = 1;
            _cameraSegmentStart = _activeTime;
            _cameraCycleInitialized = true;
            _transform.SetWorldPosition(camera, _transform.GetWorldPosition(_cameraMarkers[0]));
        }

        var duration = TimeSpan.FromSeconds(CameraSegmentDuration);
        var elapsed = _activeTime - _cameraSegmentStart;
        var progress = duration <= TimeSpan.Zero ? 1f : (float) (elapsed / duration);

        if (progress >= 1f)
        {
            _cameraIndex = _cameraNextIndex;
            _cameraNextIndex = (_cameraNextIndex + 1) % _cameraMarkers.Count;
            _cameraSegmentStart = _activeTime;
            progress = 0f;
        }

        var start = _transform.GetWorldPosition(_cameraMarkers[_cameraIndex]);
        var end = _transform.GetWorldPosition(_cameraMarkers[_cameraNextIndex]);
        _transform.SetWorldPosition(camera, Vector2.Lerp(start, end, Math.Clamp(progress, 0f, 1f)));
    }

    private void BeginFallbackFade()
    {
        if (_fallbackFadePending || _cameraMarkers.Count > 0)
            return;

        _fallbackFadePending = true;
        _fallbackFadeEnd = _activeTime + TimeSpan.FromSeconds(FadeDuration);
        SendFade(true);
    }

    private void PickFallbackTarget(EntityUid camera)
    {
        _fallbackGoalMarker = null;

        if (TryPickActor(friendlyOnly: true, out var friendly))
        {
            _focus = friendly;
            _transform.SetWorldPosition(camera, _transform.GetWorldPosition(friendly));
            return;
        }

        if (TryPickActor(friendlyOnly: false, out var actor))
        {
            _focus = actor;
            _transform.SetWorldPosition(camera, _transform.GetWorldPosition(actor));
            return;
        }

        _focus = null;
        if (_goalMarkers.Count > 0)
        {
            var goal = _random.Pick(_goalMarkers);
            _fallbackGoalMarker = goal;
            _transform.SetWorldPosition(camera, _transform.GetWorldPosition(goal));
            return;
        }

        _transform.SetMapCoordinates(camera, new MapCoordinates(Vector2.Zero, _mapId));
    }

    private bool TryPickActor(bool friendlyOnly, out EntityUid actor)
    {
        var candidates = new List<EntityUid>();
        var query = EntityQueryEnumerator<ShellMapActorComponent, MobStateComponent>();

        while (query.MoveNext(out var uid, out var shellActor, out var mob))
        {
            if (!IsAlive(uid, mob))
                continue;

            if (friendlyOnly && !shellActor.Friendly)
                continue;

            candidates.Add(uid);
        }

        if (candidates.Count == 0)
        {
            actor = default;
            return false;
        }

        actor = _random.Pick(candidates);
        return true;
    }

    private void SpawnCamera()
    {
        if (_mapId == MapId.Nullspace || !_map.MapExists(_mapId))
            return;

        var position = _cameraMarkers.Count > 0
            ? _transform.GetWorldPosition(_cameraMarkers[0])
            : Vector2.Zero;

        _camera = _entManager.SpawnEntity(CameraPrototype, new EntityCoordinates(_mapUid, position));
        _transform.SetMapCoordinates(_camera.Value, new MapCoordinates(position, _mapId));

        _focus = null;
        _fallbackGoalMarker = null;
        _cameraCycleInitialized = false;
    }

    private void OnActorMobStateChanged(EntityUid uid, ShellMapActorComponent component, MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Alive)
        {
            component.DeleteAt = TimeSpan.Zero;
            return;
        }

        MarkActorDead(uid);
    }

    private void OnActorTerminating(EntityUid uid, ShellMapActorComponent component, ref EntityTerminatingEvent args)
    {
        MarkActorDead(uid);
    }

    private void MarkActorDead(EntityUid uid)
    {
        if (!TryComp<ShellMapActorComponent>(uid, out var actor))
            return;

        if (actor.DeleteAt == TimeSpan.Zero)
            actor.DeleteAt = _activeTime + DeadMobDeleteDelay;

        if (actor.FriendlyMarker is { } friendlyMarker &&
            _friendlyByMarker.TryGetValue(friendlyMarker, out var friendly) &&
            friendly.Actor == uid)
        {
            friendly.Actor = null;
            friendly.ReinforceAt = _activeTime + FriendReinforceDelay;
        }

        if (_focus == uid)
        {
            _focus = null;
            BeginFallbackFade();
        }
    }

    private void OnPlayerJoinedLobby(PlayerJoinedLobbyEvent ev)
    {
        _lobbySessions.Add(ev.PlayerSession);

        if (!_optedOut.Contains(ev.PlayerSession))
            AddViewer(ev.PlayerSession);
    }

    private void OnPlayerAttached(PlayerAttachedEvent ev)
    {
        _lobbySessions.Remove(ev.Player);
        RemoveViewer(ev.Player);
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus != SessionStatus.Disconnected)
            return;

        _lobbySessions.Remove(args.Session);
        _optedOut.Remove(args.Session);
        _mutedAudioSessions.Remove(args.Session);
        RemoveViewer(args.Session, notify: false);
    }

    private void OnOptOut(LobbyShellMapOptOutEvent ev, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;

        if (ev.OptOut)
        {
            _optedOut.Add(session);
            RemoveViewer(session);
            return;
        }

        _optedOut.Remove(session);

        if (_lobbySessions.Contains(session))
            AddViewer(session);
    }

    private void OnMuteSoundsPreference(LobbyShellMapMuteSoundsEvent ev, EntitySessionEventArgs args)
    {
        if (ev.Muted)
            _mutedAudioSessions.Add(args.SenderSession);
        else
            _mutedAudioSessions.Remove(args.SenderSession);
    }

    private void OnShellMapAudioParentChanged(EntityUid uid, AudioComponent audio, ref EntParentChangedMessage args)
    {
        if (_filteringShellMapAudio ||
            _mapId == MapId.Nullspace ||
            _viewers.Count == 0 ||
            _mutedAudioSessions.Count == 0 ||
            audio.Global ||
            HasComp<ShellMapFilteredAudioComponent>(uid))
        {
            return;
        }

        if (args.Transform.MapID != _mapId)
            return;

        var recipients = _viewers
            .Where(session => !_mutedAudioSessions.Contains(session))
            .ToList();

        if (recipients.Count == _viewers.Count)
            return;

        if (recipients.Count == 0)
        {
            QueueDel(uid);
            return;
        }

        var fileName = audio.FileName;
        var audioParams = audio.Params;
        var coordinates = args.Transform.Coordinates;
        QueueDel(uid);

        _filteringShellMapAudio = true;

        try
        {
            var replacement = _audio.PlayStatic(
                new ResolvedPathSpecifier(fileName),
                Filter.Empty().AddPlayers(recipients),
                coordinates,
                false,
                audioParams);

            if (replacement != null)
                EnsureComp<ShellMapFilteredAudioComponent>(replacement.Value.Entity);
        }
        finally
        {
            _filteringShellMapAudio = false;
        }
    }

    private void AddExistingLobbyViewers()
    {
        foreach (var session in _lobbySessions)
        {
            if (!_optedOut.Contains(session))
                AddViewer(session);
        }
    }

    private void AddViewer(ICommonSession session)
    {
        if (!TryGetCamera(out var camera))
            return;

        if (!_viewers.Add(session))
            return;

        _viewSubscriber.AddViewSubscriber(camera, session);
        SendState(session);
        SendFade(session, false);
    }

    private void RemoveViewer(ICommonSession session, bool notify = true)
    {
        if (!_viewers.Remove(session))
            return;

        if (TryGetCamera(out var camera))
            _viewSubscriber.RemoveViewSubscriber(camera, session);

        // The disconnect path runs after the channel is already gone; sending the state reset
        // there only produces "message to disconnected channel" log spam.
        if (notify && session.Status != SessionStatus.Disconnected)
            RaiseNetworkEvent(new LobbyShellMapStateEvent(NetEntity.Invalid, false), session);
    }

    private void SendState(ICommonSession session)
    {
        if (!TryGetCamera(out var camera))
        {
            RaiseNetworkEvent(new LobbyShellMapStateEvent(NetEntity.Invalid, false), session);
            return;
        }

        RaiseNetworkEvent(
            new LobbyShellMapStateEvent(
                GetNetEntity(camera),
                true,
                _scenario?.Music.Select(path => path.ToString()).ToArray(),
                Math.Clamp(_cfg.GetCVar(PSCVars.LobbyShellMapZoom), 0.05f, 2f)),
            session);
    }

    private void OnShellMapZoomChanged(float zoom)
    {
        foreach (var viewer in _viewers)
            SendState(viewer);
    }

    private void SendFade(bool fadeOut)
    {
        foreach (var viewer in _viewers)
            RaiseNetworkEvent(new LobbyShellMapFadeEvent(fadeOut, FadeDuration), viewer);
    }

    private void SendFade(ICommonSession session, bool fadeOut)
    {
        if (!_viewers.Contains(session))
            return;

        RaiseNetworkEvent(new LobbyShellMapFadeEvent(fadeOut, FadeDuration), session);
    }

    private bool TryGetCamera(out EntityUid camera)
    {
        var value = _camera;

        if (value.HasValue && _entManager.EntityExists(value.Value))
        {
            camera = value.Value;
            return true;
        }

        camera = default;
        return false;
    }

    private bool IsAlive(EntityUid uid)
    {
        return TryComp<MobStateComponent>(uid, out var mob) && _mobState.IsAlive(uid, mob);
    }

    private bool IsAlive(EntityUid uid, MobStateComponent mob)
    {
        return _mobState.IsAlive(uid, mob);
    }

    private TimeSpan RandomDuration(TimeSpan min, TimeSpan max)
    {
        if (max <= min)
            return min;

        return min + TimeSpan.FromSeconds(_random.NextDouble() * (max - min).TotalSeconds);
    }

    private void OnRoundRestartCleanup(RoundRestartCleanupEvent ev)
    {
        // Each round gets a fresh scenario; Random may pick a different map, while a forced
        // scenario id loads the same one again.
        ResetMap(deleteMap: true);
    }

    private void ResetMap(bool deleteMap = false)
    {
        if (TryGetCamera(out var camera))
        {
            foreach (var viewer in _viewers)
            {
                if (viewer.Status != SessionStatus.Disconnected)
                    RaiseNetworkEvent(new LobbyShellMapStateEvent(NetEntity.Invalid, false), viewer);

                _viewSubscriber.RemoveViewSubscriber(camera, viewer);
            }
        }

        _viewers.Clear();

        if (deleteMap && _mapId != MapId.Nullspace && _map.MapExists(_mapId))
            _map.DeleteMap(_mapId);

        _camera = null;
        _focus = null;
        _fallbackGoalMarker = null;
        _fallbackFadePending = false;
        _cameraCycleInitialized = false;
        _cameraMarkers.Clear();
        _hostileSpawners.Clear();
        _friendlySpawners.Clear();
        _friendlyByMarker.Clear();
        _friendlyRespawnMarkers.Clear();
        _goalMarkers.Clear();
        _debris.Clear();
        _initialEntities.Clear();
        _activeVoices.Clear();
        _recentVoiceLines.Clear();
        _started = false;
        _activeTime = TimeSpan.Zero;
        _nextAirlockUpdate = TimeSpan.Zero;
        _nextCleanup = TimeSpan.Zero;
        _nextDecalCleanup = TimeSpan.Zero;
        _nextVoiceAttempt = TimeSpan.Zero;
        _lastVoiceStart = TimeSpan.Zero;
        _mapId = MapId.Nullspace;
        _mapUid = default;
        _gridUid = default;
        _scenario = null;
        _loadAttempted = false;
    }
}
