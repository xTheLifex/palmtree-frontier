using System;
using System.Linq;
using System.Numerics;
using Content.Server._PS.ShellMap.Components;
using Content.Server._NF.GC.Components;
using Content.Server.Atmos.Components;
using Content.Server.Body.Components;
using Content.Server.Buckle.Systems;
using Content.Server.Decals;
using Content.Shared.Decals;
using Content.Server.GameTicking;
using Content.Server.Hands.Systems;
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
using Content.Shared.Buckle.Components;
using Content.Shared.Damage.Components;
using Content.Shared.GameTicking;
using Content.Shared.Gravity;
using Content.Shared.Hands.Components;
using Content.Shared.Maps;
using Content.Shared.Parallax;
using Content.Shared.Physics;
using Content.Shared._NF.Atmos.Components;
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
    private static readonly TimeSpan BeachMatchMin = TimeSpan.FromSeconds(40);
    private static readonly TimeSpan BeachMatchMax = TimeSpan.FromSeconds(140);
    private static readonly TimeSpan BeachCooldownMin = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan BeachCooldownMax = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan BeachThrowMin = TimeSpan.FromSeconds(1.2);
    private static readonly TimeSpan BeachThrowMax = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan BeachBallSettleDelay = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan BarDecisionMin = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan BarDecisionMax = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan BarCooldown = TimeSpan.FromSeconds(120);
    private static readonly TimeSpan BarDrinkDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan BarLeftoverDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan PointOfInterestDispatchMin = TimeSpan.FromSeconds(25);
    private static readonly TimeSpan PointOfInterestDispatchMax = TimeSpan.FromSeconds(60);

    private const float WanderRadiusMin = 5f;
    private const float WanderRadiusMax = 14f;
    private const int WanderAttempts = 12;

    private static readonly EntProtoId[] GenericCivilianPrototypes =
    {
        "ShellMapMobCivilianHuman",
        "ShellMapMobCivilianVulpkanin",
        "ShellMapMobCivilianAnthromorph",
    };

    private static readonly EntProtoId[] NfsdCivilianPrototypes =
    {
        "ShellMapMobNfsdHuman",
        "ShellMapMobNfsdVulpkanin",
        "ShellMapMobNfsdAnthromorph",
    };

    private static readonly EntProtoId[] BeachCivilianPrototypes =
    {
        "ShellMapMobBeachCivilianHuman",
        "ShellMapMobBeachCivilianVulpkanin",
        "ShellMapMobBeachCivilianAnthromorph",
    };

    private static readonly EntProtoId[] NudistMalePrototypes =
    {
        "ShellMapMobNudistMaleHuman",
        "ShellMapMobNudistMaleVulpkanin",
        "ShellMapMobNudistMaleAnthromorph",
    };

    private static readonly EntProtoId[] NudistFemalePrototypes =
    {
        "ShellMapMobNudistFemaleHuman",
        "ShellMapMobNudistFemaleVulpkanin",
        "ShellMapMobNudistFemaleAnthromorph",
    };

    private static readonly EntProtoId[] BartenderPrototypes =
    {
        "ShellMapMobBartenderHuman",
        "ShellMapMobBartenderVulpkanin",
        "ShellMapMobBartenderAnthromorph",
    };

    private static readonly EntProtoId[] BarDrinkPrototypes =
    {
        "DrinkSpaceUpGlass",
        "DrinkLemonadeGlass",
        "DrinkIcedTeaGlass",
        "DrinkCoconutWaterGlass",
    };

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
    [Dependency] private readonly TurfSystem _turf = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly SharedViewSubscriberSystem _viewSubscriber = default!;
    [Dependency] private readonly SharedDoorSystem _door = default!;
    [Dependency] private readonly FixtureSystem _fixtures = default!;
    [Dependency] private readonly AccessReaderSystem _accessReader = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly NpcFactionSystem _npcFaction = default!;
    [Dependency] private readonly BatterySystem _battery = default!;
    [Dependency] private readonly TagSystem _tag = default!;
    [Dependency] private readonly BuckleSystem _buckle = default!;
    [Dependency] private readonly HandsSystem _hands = default!;

    private readonly List<EntityUid> _cameraMarkers = new();
    private readonly List<HostileSpawner> _hostileSpawners = new();
    private readonly List<FriendlySpawner> _friendlySpawners = new();
    private readonly Dictionary<EntityUid, FriendlySpawner> _friendlyByMarker = new();
    private readonly List<EntityUid> _friendlyRespawnMarkers = new();
    private readonly List<EntityUid> _goalMarkers = new();
    private readonly List<CivilianSpawner> _civilianSpawners = new();
    private readonly List<EntityUid> _pointOfInterestMarkers = new();
    private readonly List<EntityUid> _nudistMarkers = new();
    private readonly List<BarSpot> _barSpots = new();
    private readonly List<EntityUid> _bartenderMarkers = new();
    private readonly List<EntityUid> _bartenders = new();
    private readonly List<BarLeftover> _barLeftovers = new();
    private readonly Dictionary<EntityUid, TimeSpan> _debris = new();
    private readonly HashSet<EntityUid> _initialEntities = new();
    private readonly HashSet<ICommonSession> _lobbySessions = new();
    private readonly HashSet<ICommonSession> _viewers = new();
    private readonly HashSet<ICommonSession> _optedOut = new();
    private readonly HashSet<ICommonSession> _mutedAudioSessions = new();
    private readonly List<ActiveVoice> _activeVoices = new();
    private readonly List<string> _recentVoiceLines = new();

    private ISawmill _sawmill = default!;
    private MapId _mapId = MapId.Nullspace;
    private EntityUid _mapUid;
    private EntityUid _gridUid;
    private EntityUid? _camera;
    private EntityUid? _focus;
    private EntityUid? _beachDivider;
    private EntityUid? _beachTeamA;
    private EntityUid? _beachTeamB;
    private EntityUid? _beachBall;
    private EntityUid? _beachPlayerA;
    private EntityUid? _beachPlayerB;
    private EntityUid? _beachBallHolder;
    private EntityUid? _beachBallReceiver;
    private TimeSpan _beachThrowAt;
    private TimeSpan _beachBallSettleAt;
    private bool _beachMatchActive;
    private TimeSpan _beachMatchEnd;
    private TimeSpan _nextBeachMatch;
    private TimeSpan _nextPointOfInterestAt;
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

    private sealed class CivilianSpawner
    {
        public EntityUid Marker;
        public ShellMapCivilianType Type;
        public bool Static;
        public EntityUid? Actor;
    }

    private sealed class BarSpot
    {
        public EntityUid Marker;
        public EntityUid? Chair;
        public EntityUid? Counter;
        public EntityUid? Occupant;
    }

    private sealed class BarLeftover
    {
        public EntityUid Uid;
        public TimeSpan DeleteAt;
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
        ApplyMapEnvironment();

        if (_scenario.AmbientLight is { } ambientLight)
            _map.SetAmbientLight(_mapId, ambientLight);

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

        var civilianQuery = AllEntityQuery<ShellMapCivilianSpawnMarkerComponent, TransformComponent>();
        while (civilianQuery.MoveNext(out var uid, out var marker, out var xform))
        {
            if (xform.MapID != _mapId)
                continue;

            _civilianSpawners.Add(new CivilianSpawner
            {
                Marker = uid,
                Type = marker.CivilianType,
                Static = marker.Static,
            });
        }

        var pointOfInterestQuery = AllEntityQuery<ShellMapCivilianPointOfInterestMarkerComponent, TransformComponent>();
        while (pointOfInterestQuery.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == _mapId)
                _pointOfInterestMarkers.Add(uid);
        }

        var nudistQuery = AllEntityQuery<ShellMapNudistSpawnMarkerComponent, TransformComponent>();
        while (nudistQuery.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == _mapId)
                _nudistMarkers.Add(uid);
        }

        var dividerQuery = AllEntityQuery<ShellMapBeachDividerMarkerComponent, TransformComponent>();
        while (dividerQuery.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == _mapId)
            {
                _beachDivider ??= uid;
                break;
            }
        }

        var teamQuery = AllEntityQuery<ShellMapBeachTeamMarkerComponent, TransformComponent>();
        while (teamQuery.MoveNext(out var uid, out var team, out var xform))
        {
            if (xform.MapID != _mapId)
                continue;

            if (team.Team == ShellMapBeachTeam.A)
                _beachTeamA ??= uid;
            else
                _beachTeamB ??= uid;
        }

        var bartenderQuery = AllEntityQuery<ShellMapBartenderSpawnMarkerComponent, TransformComponent>();
        while (bartenderQuery.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == _mapId)
                _bartenderMarkers.Add(uid);
        }

        var barSpotQuery = AllEntityQuery<ShellMapBarCustomerMarkerComponent, TransformComponent>();
        while (barSpotQuery.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID != _mapId)
                continue;

            var spot = new BarSpot
            {
                Marker = uid,
                Chair = FindBarChair(uid),
                Counter = FindBarCounter(uid),
            };

            if (spot.Chair == null || spot.Counter == null)
            {
                _sawmill.Warning(
                    $"Bar customer marker {ToPrettyString(uid)} could not find a nearby chair or counter.");
            }

            _barSpots.Add(spot);
        }

        var beachBallQuery = AllEntityQuery<ShellMapBeachBallComponent, TransformComponent>();
        while (beachBallQuery.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == _mapId)
            {
                _beachBall ??= uid;
                break;
            }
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
        foreach (var spawner in _civilianSpawners)
            SpawnCivilian(spawner);

        foreach (var marker in _bartenderMarkers)
            SpawnBartender(marker);

        foreach (var marker in _nudistMarkers)
            SpawnNudist(marker);

        _nextBeachMatch = _activeTime + RandomDuration(BeachMatchMin, BeachMatchMax);
        _nextPointOfInterestAt = _activeTime + RandomDuration(
            PointOfInterestDispatchMin, PointOfInterestDispatchMax);

        _sawmill.Info(
            $"Passive director started ({_civilianSpawners.Count} civilian markers, " +
            $"{_pointOfInterestMarkers.Count} point-of-interest markers, " +
            $"{_nudistMarkers.Count} nudist markers, " +
            $"{_bartenderMarkers.Count} bartender markers, " +
            $"{(_beachBall != null && _beachTeamA != null && _beachTeamB != null ? "beach ball ready" : "beach ball incomplete")}).");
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
        UpdateBeachMatch();
        UpdateBarLeftovers();
        UpdateBartenders();
        UpdatePointOfInterest();

        var query = EntityQueryEnumerator<ShellMapCivilianComponent, MobStateComponent>();
        while (query.MoveNext(out var uid, out var civilian, out var mob))
        {
            if (!IsAlive(uid, mob))
                continue;

            if (civilian.Static)
            {
                UpdateStaticCivilian(uid, civilian);
                continue;
            }

            if (civilian.BarState != ShellMapBarState.None)
            {
                UpdateBarCivilian(uid, civilian);
                continue;
            }

            if (civilian.InBeachMatch && _beachMatchActive)
            {
                UpdateBeachPlayer(uid, civilian);
                continue;
            }

            if (civilian.PointOfInterest == null &&
                _activeTime >= civilian.NextBarDecisionAt &&
                _bartenders.Count > 0)
            {
                civilian.NextBarDecisionAt = _activeTime + RandomDuration(BarDecisionMin, BarDecisionMax);

                if (_random.Prob(0.25f) && TryStartBarVisit(uid, civilian))
                    continue;
            }

            UpdateWanderingCivilian(uid, civilian);
        }
    }

    private void SpawnCivilian(CivilianSpawner spawner)
    {
        if (!_entManager.EntityExists(spawner.Marker))
            return;

        var prototypes = spawner.Type switch
        {
            ShellMapCivilianType.NFSD => NfsdCivilianPrototypes,
            ShellMapCivilianType.Beach => BeachCivilianPrototypes,
            _ => GenericCivilianPrototypes,
        };

        var coordinates = Transform(spawner.Marker).Coordinates;
        var uid = _entManager.SpawnEntity(_random.Pick(prototypes), coordinates);

        var actor = EnsureComp<ShellMapActorComponent>(uid);
        actor.Friendly = true;
        actor.Static = spawner.Static;
        actor.Godmode = true;
        actor.InitialSpawn = true;

        StripAtmos(uid);
        EnsureComp<DeletionCensusExemptComponent>(uid);
        ApplyFaction(uid, "NanoTrasen");
        ApplyActorState(uid, actor);

        var civilian = EnsureComp<ShellMapCivilianComponent>(uid);
        civilian.Type = spawner.Type;
        civilian.Static = spawner.Static;
        civilian.NextLookAt = _activeTime + RandomDuration(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(7));
        civilian.NextBarDecisionAt = _activeTime + RandomDuration(BarDecisionMin, BarDecisionMax);

        if (spawner.Static)
        {
            _transform.AnchorEntity(uid);
            actor.AnchoredAtGoal = true;
        }
        else
        {
            AssignWanderGoal(uid, civilian);
        }

        spawner.Actor = uid;
    }

    private void SpawnNudist(EntityUid marker)
    {
        if (!_entManager.EntityExists(marker) ||
            !TryComp<ShellMapNudistSpawnMarkerComponent>(marker, out var nudist))
        {
            return;
        }

        var prototypes = nudist.Sex == ShellMapNudistSex.Male
            ? NudistMalePrototypes
            : NudistFemalePrototypes;

        var uid = _entManager.SpawnEntity(_random.Pick(prototypes), Transform(marker).Coordinates);

        var actor = EnsureComp<ShellMapActorComponent>(uid);
        actor.Friendly = true;
        actor.Static = false;
        actor.Godmode = true;
        actor.InitialSpawn = true;

        StripAtmos(uid);
        EnsureComp<DeletionCensusExemptComponent>(uid);
        ApplyFaction(uid, "NanoTrasen");
        ApplyActorState(uid, actor);

        var civilian = EnsureComp<ShellMapCivilianComponent>(uid);
        civilian.Type = ShellMapCivilianType.Beach;
        civilian.Static = false;
        civilian.NextLookAt = _activeTime + RandomDuration(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(7));
        civilian.NextBarDecisionAt = _activeTime + RandomDuration(BarDecisionMin, BarDecisionMax);
        AssignWanderGoal(uid, civilian);
    }

    private void UpdateStaticCivilian(EntityUid uid, ShellMapCivilianComponent civilian)
    {
        if (_activeTime < civilian.NextLookAt)
            return;

        civilian.NextLookAt = _activeTime + RandomDuration(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(7));
        _transform.SetLocalRotation(uid, new Angle(_random.Next(4) * MathHelper.PiOver2));
    }

    private void UpdateWanderingCivilian(EntityUid uid, ShellMapCivilianComponent civilian)
    {
        if (civilian.PointOfInterest is { } pointOfInterest)
        {
            UpdatePointOfInterestVisit(uid, civilian, pointOfInterest);
            return;
        }

        if (!TryComp<ShellMapGoalComponent>(uid, out var goal) || goal.Reached)
            AssignWanderGoal(uid, civilian);
    }

    private void UpdatePointOfInterestVisit(
        EntityUid uid,
        ShellMapCivilianComponent civilian,
        EntityUid marker)
    {
        if (!_entManager.EntityExists(marker) ||
            !TryComp<ShellMapCivilianPointOfInterestMarkerComponent>(marker, out var pointOfInterest))
        {
            civilian.PointOfInterest = null;
            civilian.PoiStayUntil = TimeSpan.Zero;
            AssignWanderGoal(uid, civilian);
            return;
        }

        if (!TryComp<ShellMapGoalComponent>(uid, out var goal) || !goal.Reached)
            return;

        if (civilian.PoiStayUntil == TimeSpan.Zero)
        {
            civilian.PoiStayUntil = _activeTime + pointOfInterest.StayTime;
            return;
        }

        if (_activeTime < civilian.PoiStayUntil)
            return;

        civilian.PointOfInterest = null;
        civilian.PoiStayUntil = TimeSpan.Zero;
        AssignWanderGoal(uid, civilian);
    }

    private void UpdatePointOfInterest()
    {
        if (_activeTime < _nextPointOfInterestAt)
            return;

        _nextPointOfInterestAt = _activeTime + RandomDuration(
            PointOfInterestDispatchMin, PointOfInterestDispatchMax);

        var availableMarkers = _pointOfInterestMarkers
            .Where(_entManager.EntityExists)
            .ToList();
        if (availableMarkers.Count == 0)
            return;

        var candidates = new List<EntityUid>();
        var query = EntityQueryEnumerator<ShellMapCivilianComponent, MobStateComponent>();
        while (query.MoveNext(out var uid, out var civilian, out var mob))
        {
            if (civilian.Static ||
                civilian.PointOfInterest != null ||
                civilian.BarState != ShellMapBarState.None ||
                civilian.InBeachMatch ||
                !IsAlive(uid, mob))
            {
                continue;
            }

            candidates.Add(uid);
        }

        if (candidates.Count == 0)
            return;

        var marker = _random.Pick(availableMarkers);
        var civilianUid = _random.Pick(candidates);
        var selected = Comp<ShellMapCivilianComponent>(civilianUid);

        selected.PointOfInterest = marker;
        selected.PoiStayUntil = TimeSpan.Zero;

        var goal = EnsureComp<ShellMapGoalComponent>(civilianUid);
        goal.Target = Transform(marker).Coordinates;
        goal.Marker = marker;
        goal.Reached = false;

        _sawmill.Debug(
            $"Sending {ToPrettyString(civilianUid)} to point of interest {ToPrettyString(marker)}.");
    }

    private void AssignWanderGoal(EntityUid uid, ShellMapCivilianComponent civilian)
    {
        if (!TryGetWanderTarget(uid, out var target))
            return;

        var goal = EnsureComp<ShellMapGoalComponent>(uid);
        goal.Target = target;
        goal.Marker = null;
        goal.Reached = false;
    }

    private bool TryGetWanderTarget(EntityUid uid, out EntityCoordinates target)
    {
        target = default;

        var xform = Transform(uid);
        if (xform.GridUid is not { } gridUid ||
            !TryComp<MapGridComponent>(gridUid, out var grid) ||
            !TryComp<TransformComponent>(gridUid, out var gridXform))
        {
            return false;
        }

        var origin = _transform.GetWorldPosition(xform);
        for (var i = 0; i < WanderAttempts; i++)
        {
            var angle = _random.NextFloat(0f, MathF.PI * 2f);
            var distance = _random.NextFloat(WanderRadiusMin, WanderRadiusMax);
            var world = origin + new Vector2(MathF.Cos(angle) * distance, MathF.Sin(angle) * distance);
            var indices = _map.WorldToTile(gridUid, grid, world);

            if (!_map.TryGetTileRef(gridUid, grid, indices, out var tileRef) ||
                tileRef.Tile.IsEmpty ||
                _turf.IsSpace(tileRef) ||
                _turf.IsTileBlocked(tileRef, CollisionGroup.MobMask))
            {
                continue;
            }

            target = _transform.ToCoordinates(
                (gridUid, gridXform),
                new MapCoordinates(world, xform.MapID));
            return true;
        }

        return false;
    }

    private void UpdateBeachMatch()
    {
        if (_beachMatchActive)
        {
            if (_activeTime >= _beachMatchEnd)
            {
                EndBeachMatch();
                return;
            }

            UpdateBeachBallGame();
            return;
        }

        if (_activeTime < _nextBeachMatch)
            return;

        if (!StartBeachMatch())
            _nextBeachMatch = _activeTime + RandomDuration(BeachMatchMin, BeachMatchMax);
    }

    private bool StartBeachMatch()
    {
        if (_beachDivider == null || _beachTeamA == null || _beachTeamB == null ||
            _beachBall == null || !_entManager.EntityExists(_beachBall.Value))
        {
            return false;
        }

        var candidates = new List<(EntityUid Uid, ShellMapCivilianComponent Civilian, Vector2 Position)>();
        var query = EntityQueryEnumerator<ShellMapCivilianComponent, MobStateComponent>();
        while (query.MoveNext(out var uid, out var civilian, out var mob))
        {
            if (civilian.Type != ShellMapCivilianType.Beach ||
                civilian.Static ||
                civilian.BarState != ShellMapBarState.None ||
                civilian.PointOfInterest != null ||
                !IsAlive(uid, mob) ||
                !HasComp<HandsComponent>(uid))
            {
                continue;
            }

            candidates.Add((uid, civilian, _transform.GetWorldPosition(uid)));
        }

        if (candidates.Count < 2)
            return false;

        var teamAPosition = _transform.GetWorldPosition(_beachTeamA.Value);
        var teamBPosition = _transform.GetWorldPosition(_beachTeamB.Value);

        var teamAPlayer = candidates
            .OrderBy(player => Vector2.DistanceSquared(player.Position, teamAPosition))
            .FirstOrDefault();
        var teamBPlayer = candidates
            .Where(player => player.Uid != teamAPlayer.Uid)
            .OrderBy(player => Vector2.DistanceSquared(player.Position, teamBPosition))
            .FirstOrDefault();

        if (teamAPlayer.Uid == default || teamBPlayer.Uid == default)
            return false;

        PrepareBeachPlayer(teamAPlayer.Uid, teamAPlayer.Civilian, ShellMapBeachTeam.A);
        PrepareBeachPlayer(teamBPlayer.Uid, teamBPlayer.Civilian, ShellMapBeachTeam.B);

        _beachPlayerA = teamAPlayer.Uid;
        _beachPlayerB = teamBPlayer.Uid;
        _beachBallHolder = null;
        _beachBallReceiver = teamAPlayer.Uid;
        _beachThrowAt = TimeSpan.Zero;
        _beachBallSettleAt = TimeSpan.Zero;

        var ball = _beachBall.Value;
        _transform.SetCoordinates(ball, Transform(_beachDivider.Value).Coordinates);
        SetBeachFetchGoal(teamAPlayer.Uid, ball);
        SetBeachGoal(teamBPlayer.Uid, teamBPlayer.Civilian);

        _beachMatchActive = true;
        _beachMatchEnd = _activeTime + RandomDuration(BeachMatchMin, BeachMatchMax);
        _sawmill.Info($"Beach ball match started with {teamAPlayer.Uid} (team A) and {teamBPlayer.Uid} (team B).");
        return true;
    }

    private void PrepareBeachPlayer(EntityUid uid, ShellMapCivilianComponent civilian, ShellMapBeachTeam team)
    {
        civilian.InBeachMatch = true;
        civilian.BeachTeam = team;
        civilian.PointOfInterest = null;
        civilian.PoiStayUntil = TimeSpan.Zero;
        civilian.NextBeachMoveAt = _activeTime;
        RemComp<ShellMapGoalComponent>(uid);
    }

    private void UpdateBeachBallGame()
    {
        if (_beachBall is not { } ball ||
            !_entManager.EntityExists(ball) ||
            _beachPlayerA is not { } playerA ||
            !_entManager.EntityExists(playerA) ||
            _beachPlayerB is not { } playerB ||
            !_entManager.EntityExists(playerB))
        {
            EndBeachMatch();
            return;
        }

        if (TryGetBeachBallHolder(ball, playerA, playerB, out var holder, out var hand))
        {
            if (_beachBallHolder != holder)
            {
                _beachBallHolder = holder;
                _beachBallReceiver = null;
                _beachBallSettleAt = TimeSpan.Zero;
                _hands.TrySetActiveHand(holder, hand);
                _beachThrowAt = _activeTime + RandomDuration(BeachThrowMin, BeachThrowMax);
            }

            if (_activeTime >= _beachThrowAt)
            {
                var receiver = holder == playerA ? playerB : playerA;
                RemComp<ShellMapGoalComponent>(holder);

                if (_hands.ThrowHeldItem(holder, Transform(receiver).Coordinates))
                {
                    _beachBallHolder = null;
                    _beachBallReceiver = receiver;
                    _beachBallSettleAt = _activeTime + BeachBallSettleDelay;
                }
                else
                {
                    _beachThrowAt = _activeTime + TimeSpan.FromSeconds(1);
                }
            }

            return;
        }

        _beachBallHolder = null;
    }

    private bool TryGetBeachBallHolder(
        EntityUid ball,
        EntityUid playerA,
        EntityUid playerB,
        out EntityUid holder,
        out string? hand)
    {
        if (_hands.IsHolding(playerA, ball, out hand))
        {
            holder = playerA;
            return true;
        }

        if (_hands.IsHolding(playerB, ball, out hand))
        {
            holder = playerB;
            return true;
        }

        holder = default;
        hand = null;
        return false;
    }

    private void UpdateBeachPlayer(EntityUid uid, ShellMapCivilianComponent civilian)
    {
        if (uid == _beachBallHolder)
            return;

        if (uid == _beachBallReceiver && _beachBall is { } ball && _entManager.EntityExists(ball))
        {
            if (_activeTime < _beachBallSettleAt)
            {
                // Let the throw resolve before chasing the ball, so the receiver can catch it.
                RemComp<ShellMapGoalComponent>(uid);
                return;
            }

            if (TryComp<ShellMapGoalComponent>(uid, out var fetchGoal))
            {
                if (!fetchGoal.Reached)
                {
                    fetchGoal.Target = Transform(ball).Coordinates;
                    fetchGoal.Marker = ball;
                    return;
                }

                TryPickupBeachBall(uid, ball);
                return;
            }

            SetBeachFetchGoal(uid, ball);
            return;
        }

        if (!TryComp<ShellMapGoalComponent>(uid, out var goal) ||
            (goal.Reached && _activeTime >= civilian.NextBeachMoveAt))
        {
            SetBeachGoal(uid, civilian);
        }
    }

    private void SetBeachFetchGoal(EntityUid uid, EntityUid ball)
    {
        if (!_entManager.EntityExists(ball))
            return;

        var goal = EnsureComp<ShellMapGoalComponent>(uid);
        goal.Target = Transform(ball).Coordinates;
        goal.Marker = ball;
        goal.Reached = false;
    }

    private bool TryPickupBeachBall(EntityUid uid, EntityUid ball)
    {
        if (!_hands.TryPickupAnyHand(uid, ball, checkActionBlocker: false))
            return false;

        if (!_hands.IsHolding(uid, ball, out var hand))
            return false;

        _hands.TrySetActiveHand(uid, hand);
        _beachBallHolder = uid;
        _beachBallReceiver = null;
        _beachBallSettleAt = TimeSpan.Zero;
        _beachThrowAt = _activeTime + RandomDuration(BeachThrowMin, BeachThrowMax);
        RemComp<ShellMapGoalComponent>(uid);
        return true;
    }

    private void SetBeachGoal(EntityUid uid, ShellMapCivilianComponent civilian)
    {
        var marker = civilian.BeachTeam == ShellMapBeachTeam.A ? _beachTeamA : _beachTeamB;
        if (marker == null || !_entManager.EntityExists(marker.Value))
            return;

        var center = Transform(marker.Value).Coordinates;
        var offset = new Vector2(
            _random.NextFloat(-2f, 2f),
            _random.NextFloat(-2f, 2f));

        var goal = EnsureComp<ShellMapGoalComponent>(uid);
        goal.Target = center.Offset(offset);
        goal.Marker = marker.Value;
        goal.Reached = false;

        civilian.NextBeachMoveAt = _activeTime + RandomDuration(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5));
    }

    private void EndBeachMatch()
    {
        _beachMatchActive = false;
        _nextBeachMatch = _activeTime + RandomDuration(BeachCooldownMin, BeachCooldownMax);

        if (_beachBallHolder is { } holder &&
            _beachBall is { } ball &&
            _entManager.EntityExists(ball))
        {
            _hands.TryDrop(holder, ball);
        }

        _beachPlayerA = null;
        _beachPlayerB = null;
        _beachBallHolder = null;
        _beachBallReceiver = null;
        _beachThrowAt = TimeSpan.Zero;
        _beachBallSettleAt = TimeSpan.Zero;

        var query = EntityQueryEnumerator<ShellMapCivilianComponent>();
        while (query.MoveNext(out var uid, out var civilian))
        {
            if (!civilian.InBeachMatch)
                continue;

            civilian.InBeachMatch = false;
            civilian.PointOfInterest = null;
            civilian.PoiStayUntil = TimeSpan.Zero;
            RemComp<ShellMapGoalComponent>(uid);
        }

        _sawmill.Info("Beach ball match ended.");
    }

    private void SpawnBartender(EntityUid marker)
    {
        if (!_entManager.EntityExists(marker))
            return;

        var uid = _entManager.SpawnEntity(_random.Pick(BartenderPrototypes), Transform(marker).Coordinates);

        var actor = EnsureComp<ShellMapActorComponent>(uid);
        actor.Friendly = true;
        actor.Static = true;
        actor.Godmode = true;
        actor.InitialSpawn = true;

        StripAtmos(uid);
        EnsureComp<DeletionCensusExemptComponent>(uid);
        ApplyFaction(uid, "NanoTrasen");
        ApplyActorState(uid, actor);

        _transform.AnchorEntity(uid);
        actor.AnchoredAtGoal = true;

        var bartender = EnsureComp<ShellMapBartenderComponent>(uid);
        bartender.NextLookAt = _activeTime + RandomDuration(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(7));
        _bartenders.Add(uid);
    }

    private void UpdateBartenders()
    {
        for (var i = _bartenders.Count - 1; i >= 0; i--)
        {
            var uid = _bartenders[i];
            if (!_entManager.EntityExists(uid) || !IsAlive(uid))
            {
                _bartenders.RemoveAt(i);
                continue;
            }

            if (!TryComp<ShellMapBartenderComponent>(uid, out var bartender) ||
                _activeTime < bartender.NextLookAt)
            {
                continue;
            }

            bartender.NextLookAt = _activeTime + RandomDuration(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(7));
            _transform.SetLocalRotation(uid, new Angle(_random.Next(4) * MathHelper.PiOver2));
        }
    }

    private void UpdateBarLeftovers()
    {
        for (var i = _barLeftovers.Count - 1; i >= 0; i--)
        {
            var leftover = _barLeftovers[i];
            if (!_entManager.EntityExists(leftover.Uid))
            {
                _barLeftovers.RemoveAt(i);
                continue;
            }

            if (_activeTime < leftover.DeleteAt)
                continue;

            QueueDel(leftover.Uid);
            _barLeftovers.RemoveAt(i);
        }
    }

    private bool TryStartBarVisit(EntityUid uid, ShellMapCivilianComponent civilian)
    {
        var free = _barSpots
            .Where(spot =>
                spot.Chair is { } chair && _entManager.EntityExists(chair) &&
                spot.Counter is { } counter && _entManager.EntityExists(counter) &&
                (spot.Occupant is not { } occupant ||
                 !_entManager.EntityExists(occupant) ||
                 !_mobState.IsAlive(occupant) ||
                 (TryComp<ShellMapCivilianComponent>(occupant, out var occupantCivilian) &&
                  occupantCivilian.BarState == ShellMapBarState.None)))
            .ToList();

        if (free.Count == 0)
            return false;

        var barSpot = _random.Pick(free);
        barSpot.Occupant = uid;

        civilian.BarState = ShellMapBarState.Walking;
        civilian.BarSpotMarker = barSpot.Marker;
        civilian.BarChair = barSpot.Chair;
        civilian.BarCounter = barSpot.Counter;
        civilian.PointOfInterest = null;
        civilian.PoiStayUntil = TimeSpan.Zero;

        var goal = EnsureComp<ShellMapGoalComponent>(uid);
        goal.Target = Transform(barSpot.Chair!.Value).Coordinates;
        goal.Marker = barSpot.Marker;
        goal.Reached = false;
        return true;
    }

    private void UpdateBarCivilian(EntityUid uid, ShellMapCivilianComponent civilian)
    {
        if (civilian.BarState == ShellMapBarState.Walking)
        {
            if (!TryComp<ShellMapGoalComponent>(uid, out var goal) || !goal.Reached)
                return;

            if (civilian.BarChair is not { } chair ||
                !_entManager.EntityExists(chair) ||
                civilian.BarCounter is not { } counter ||
                !_entManager.EntityExists(counter) ||
                !_buckle.TryBuckle(uid, uid, chair))
            {
                ResetBarVisit(uid, civilian, false);
                return;
            }

            civilian.BarState = ShellMapBarState.Seated;
            civilian.BarActionAt = _activeTime + BarDrinkDelay;
            RemComp<ShellMapGoalComponent>(uid);

            var drink = _entManager.SpawnEntity(
                _random.Pick(BarDrinkPrototypes),
                Transform(counter).Coordinates);

            civilian.BarDrink = drink;
            return;
        }

        if (civilian.BarState != ShellMapBarState.Seated || _activeTime < civilian.BarActionAt)
            return;

        FinishBarVisit(uid, civilian);
    }

    private void FinishBarVisit(EntityUid uid, ShellMapCivilianComponent civilian)
    {
        if (civilian.BarDrink is { } drink && _entManager.EntityExists(drink))
            QueueDel(drink);

        if (civilian.BarCounter is { } counter && _entManager.EntityExists(counter))
        {
            var coords = Transform(counter).Coordinates;
            TrackBarLeftover(_entManager.SpawnEntity("DrinkGlass", coords));
            TrackBarLeftover(_entManager.SpawnEntity("SpaceCash", coords.Offset(new Vector2(0.15f, 0.15f))));
        }

        _buckle.TryUnbuckle(uid, uid);
        ResetBarVisit(uid, civilian, true);
    }

    private void ResetBarVisit(EntityUid uid, ShellMapCivilianComponent civilian, bool cooldown)
    {
        if (civilian.BarSpotMarker is { } marker)
        {
            var spot = _barSpots.FirstOrDefault(spot => spot.Marker == marker);
            if (spot?.Occupant == uid)
                spot.Occupant = null;
        }

        civilian.BarState = ShellMapBarState.None;
        civilian.BarSpotMarker = null;
        civilian.BarChair = null;
        civilian.BarCounter = null;
        civilian.BarDrink = null;
        civilian.BarActionAt = TimeSpan.Zero;
        civilian.NextBarDecisionAt = _activeTime + (cooldown ? BarCooldown : BarDecisionMin);
        RemComp<ShellMapGoalComponent>(uid);
    }

    private void TrackBarLeftover(EntityUid uid)
    {
        _barLeftovers.Add(new BarLeftover
        {
            Uid = uid,
            DeleteAt = _activeTime + BarLeftoverDelay,
        });
    }

    private EntityUid? FindBarChair(EntityUid marker)
    {
        var markerPosition = _transform.GetWorldPosition(marker);
        EntityUid? best = null;
        var bestDistance = 1.6f;

        var query = AllEntityQuery<StrapComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID != _mapId)
                continue;

            var distance = Vector2.Distance(_transform.GetWorldPosition(xform), markerPosition);
            if (distance >= bestDistance)
                continue;

            bestDistance = distance;
            best = uid;
        }

        return best;
    }

    private EntityUid? FindBarCounter(EntityUid marker)
    {
        var markerPosition = _transform.GetWorldPosition(marker);
        EntityUid? best = null;
        var bestDistance = 2f;

        var query = AllEntityQuery<MetaDataComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var meta, out var xform))
        {
            if (xform.MapID != _mapId || uid == marker)
                continue;

            var prototype = meta.EntityPrototype?.ID;
            var isCounter = prototype?.Contains("Counter", StringComparison.OrdinalIgnoreCase) == true ||
                            meta.EntityName.Contains("counter", StringComparison.OrdinalIgnoreCase);

            if (!isCounter)
                continue;

            var distance = Vector2.Distance(_transform.GetWorldPosition(xform), markerPosition);
            if (distance >= bestDistance)
                continue;

            bestDistance = distance;
            best = uid;
        }

        return best;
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

    /// <summary>
    /// Shell maps are self-contained lobby dioramas, not space stations. Force gravity on the map
    /// and suppress the star parallax, matching how expedition maps present their own sky.
    /// </summary>
    private void ApplyMapEnvironment()
    {
        EnsureComp<AtmosDisabledMapComponent>(_mapUid);
        RemComp<MapAtmosphereComponent>(_mapUid);
        if (_gridUid != default)
            RemComp<MapAtmosphereComponent>(_gridUid);

        var parallax = EnsureComp<ParallaxComponent>(_mapUid);
        parallax.Parallax = "Blank";
        Dirty(_mapUid, parallax);

        if (_gridUid != default)
        {
            var gravity = EnsureComp<GravityComponent>(_gridUid);
            gravity.Enabled = true;
            gravity.Inherent = true;
            Dirty(_gridUid, gravity);
        }

        var mapGravity = EnsureComp<GravityComponent>(_mapUid);
        mapGravity.Enabled = true;
        mapGravity.Inherent = true;
        Dirty(_mapUid, mapGravity);
    }

    /// <summary>
    /// Keeps every mob on the shell map exempt from the deletion census and removes all
    /// breathing/temperature components, including for NPCs placed directly on the map.
    /// </summary>
    private void ApplyMobExemptions()
    {
        var query = AllEntityQuery<MobStateComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID != _mapId)
                continue;

            EnsureComp<DeletionCensusExemptComponent>(uid);
            StripAtmos(uid);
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
        RemComp<RespiratorComponent>(uid);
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
        if (_mapId == MapId.Nullspace ||
            _viewers.Count == 0 ||
            _mutedAudioSessions.Count == 0 ||
            audio.Global)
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

        var fileName = audio.FileName;
        var audioParams = audio.Params;
        var coordinates = args.Transform.Coordinates;
        QueueDel(uid);

        if (recipients.Count == 0)
            return;

        RaiseNetworkEvent(
            new LobbyShellMapAudioEvent
            {
                FileName = fileName,
                Coordinates = GetNetCoordinates(coordinates),
                AudioParams = audioParams,
            },
            Filter.Empty().AddPlayers(recipients));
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
        _civilianSpawners.Clear();
        _pointOfInterestMarkers.Clear();
        _nudistMarkers.Clear();
        _beachDivider = null;
        _beachTeamA = null;
        _beachTeamB = null;
        _beachBall = null;
        _beachPlayerA = null;
        _beachPlayerB = null;
        _beachBallHolder = null;
        _beachBallReceiver = null;
        _beachThrowAt = TimeSpan.Zero;
        _beachBallSettleAt = TimeSpan.Zero;
        _barSpots.Clear();
        _bartenderMarkers.Clear();
        _bartenders.Clear();
        _barLeftovers.Clear();
        _beachMatchActive = false;
        _beachMatchEnd = TimeSpan.Zero;
        _nextBeachMatch = TimeSpan.Zero;
        _nextPointOfInterestAt = TimeSpan.Zero;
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
