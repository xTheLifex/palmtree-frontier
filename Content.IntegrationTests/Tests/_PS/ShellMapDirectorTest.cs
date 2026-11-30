using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Content.Server._PS.ShellMap;
using Content.Server._PS.ShellMap.Components;
using Content.Server._NF.GC.Components;
using Content.Shared._PS.ShellMap.Components;
using Content.Shared.Clothing.Components;
using Content.Shared.Doors.Components;
using Content.Shared.Light.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Tag;
using NUnit.Framework;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Content.Server.GameTicking;
using Content.Shared.Damage.Components;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Server.Player;
using Robust.Shared.Audio;
using Robust.Shared.ContentPack;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Prototypes;
using Content.Server.Atmos.Components;
using Content.Shared.Atmos.Components;

namespace Content.IntegrationTests.Tests._PS;

/// <summary>
/// Palmtree: sanity checks for the shell-map director's map setup, waves, airlocks and HTN goals.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ShellMapDirectorTest
{
    [Test]
    public async Task ShellMapLoadsMarkersAndAirlocks()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Fresh = true });
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();

        await pair.RunTicksSync(60);
        await server.WaitIdleAsync();

        await server.WaitPost(() =>
        {
            var mapId = MapId.Nullspace;
            var grid = EntityUid.Invalid;
            var cameraCount = 0;
            var hostileCount = 0;
            var friendlyCount = 0;
            var respawnCount = 0;
            var goalCount = 0;

            var cameraQuery = entMan.AllEntityQueryEnumerator<ShellMapCameraPointComponent, TransformComponent>();
            while (cameraQuery.MoveNext(out _, out _, out var xform))
            {
                mapId = xform.MapID;
                grid = xform.GridUid ?? grid;
                cameraCount++;
            }

            Assert.That(cameraCount, Is.GreaterThanOrEqualTo(4), "shell map camera points were not loaded");
            Assert.That(mapId, Is.Not.EqualTo(MapId.Nullspace));
            Assert.That(mapId, Is.Not.EqualTo(new MapId(1)), "shell map must not claim map id 1");
            Assert.That(grid, Is.Not.EqualTo(EntityUid.Invalid));

            var markerQuery = entMan.AllEntityQueryEnumerator<ShellMapHostileSpawnMarkerComponent, TransformComponent>();
            while (markerQuery.MoveNext(out var uid, out _, out var xform))
            {
                if (xform.MapID != mapId)
                    continue;

                if (entMan.HasComponent<ShellMapFriendlySpawnMarkerComponent>(uid))
                    friendlyCount++;
                else
                    hostileCount++;
            }

            var respawnQuery = entMan.AllEntityQueryEnumerator<ShellMapFriendlyRespawnMarkerComponent, TransformComponent>();
            while (respawnQuery.MoveNext(out _, out _, out var xform))
            {
                if (xform.MapID == mapId)
                    respawnCount++;
            }

            var goalQuery = entMan.AllEntityQueryEnumerator<ShellMapNpcGoalComponent, TransformComponent>();
            while (goalQuery.MoveNext(out _, out _, out var xform))
            {
                if (xform.MapID == mapId)
                    goalCount++;
            }

            Assert.That(hostileCount, Is.EqualTo(6), "unexpected hostile marker count");
            Assert.That(friendlyCount, Is.EqualTo(13), "unexpected friendly marker count");
            Assert.That(respawnCount, Is.EqualTo(2), "unexpected friendly respawn marker count");
            Assert.That(goalCount, Is.EqualTo(4), "unexpected goal marker count");

            Assert.That(entMan.HasComponent<GridAtmosphereComponent>(grid), Is.False, "shell map still has atmos");
            Assert.That(entMan.HasComponent<GasTileOverlayComponent>(grid), Is.False, "shell map still has gas overlay");
            Assert.That(entMan.HasComponent<DeletionCensusExemptComponent>(grid), Is.True, "shell map grid is not census-exempt");

            var airlockQuery = entMan.AllEntityQueryEnumerator<AirlockComponent, TransformComponent>();
            while (airlockQuery.MoveNext(out var uid, out _, out var xform))
            {
                if (xform.MapID != mapId)
                    continue;

                Assert.That(entMan.HasComponent<ShellMapAirlockComponent>(uid), Is.True, $"{uid} is not a shell-map airlock");
                Assert.That(entMan.GetComponent<FixturesComponent>(uid).FixtureCount, Is.EqualTo(0), $"{uid} still has collision");
            }

            var turretQuery = entMan.AllEntityQueryEnumerator<MetaDataComponent, GodmodeComponent, TransformComponent>();
            var godmodeTurrets = 0;
            while (turretQuery.MoveNext(out _, out var meta, out _, out var xform))
            {
                if (xform.MapID == mapId &&
                    meta.EntityPrototype?.ID == "PSWeaponTurretLaserNodFriendlyShellMap")
                {
                    godmodeTurrets++;
                }
            }

            Assert.That(godmodeTurrets, Is.EqualTo(6), "shell-map turrets are not godmoded");

            var lightQuery = entMan.AllEntityQueryEnumerator<PoweredLightComponent, GodmodeComponent, TransformComponent>();
            var godmodeLights = 0;
            while (lightQuery.MoveNext(out _, out _, out var xform))
            {
                if (xform.MapID == mapId)
                    godmodeLights++;
            }

            Assert.That(godmodeLights, Is.GreaterThan(0), "shell-map lights are not godmoded");

            var wallQuery = entMan.AllEntityQueryEnumerator<TagComponent, GodmodeComponent, TransformComponent>();
            var tagSystem = server.System<TagSystem>();
            var godmodeWalls = 0;
            while (wallQuery.MoveNext(out var uid, out _, out _, out var xform))
            {
                if (xform.MapID == mapId && tagSystem.HasTag(uid, "Wall"))
                    godmodeWalls++;
            }

            Assert.That(godmodeWalls, Is.GreaterThan(0), "shell-map walls are not godmoded");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ShellMapHostileWavesSpawn()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Fresh = true });
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var players = server.ResolveDependency<IPlayerManager>();
        var shellMap = server.System<LobbyShellMapSystem>();

        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            var session = players.Sessions.First();
            server.EntMan.EventBus.RaiseEvent(EventSource.Local, new PlayerJoinedLobbyEvent(session));
        });

        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            var field = typeof(LobbyShellMapSystem).GetField("_hostileSpawners", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null);

            var value = field!.GetValue(shellMap);
            if (value is not System.Collections.IEnumerable spawners)
            {
                Assert.Fail("could not access hostile spawners");
                return;
            }

            foreach (var spawner in spawners)
            {
                var nextWaveAt = spawner.GetType().GetField("NextWaveAt");
                nextWaveAt?.SetValue(spawner, TimeSpan.Zero);
            }
        });

        await pair.RunTicksSync(20);

        await server.WaitAssertion(() =>
        {
            var hostiles = 0;
            var withGoals = 0;

            var query = entMan.EntityQueryEnumerator<ShellMapActorComponent, TransformComponent>();
            while (query.MoveNext(out var uid, out var actor, out var xform))
            {
                if (actor.Friendly || actor.HostileMarker == null || xform.MapID == MapId.Nullspace)
                    continue;

                hostiles++;
                if (entMan.HasComponent<ShellMapGoalComponent>(uid))
                    withGoals++;
            }

            Assert.That(hostiles, Is.InRange(12, 18), "hostile waves did not spawn 2-3 NPCs per marker");
            Assert.That(withGoals, Is.EqualTo(hostiles), "hostile wave NPCs did not all get a goal");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ShellMapAirlocksOpenForNearbyActors()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Fresh = true });
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var players = server.ResolveDependency<IPlayerManager>();

        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            var session = players.Sessions.First();
            server.EntMan.EventBus.RaiseEvent(EventSource.Local, new PlayerJoinedLobbyEvent(session));
        });

        await pair.RunTicksSync(10);

        EntityUid actor = default;
        EntityUid doorUid = default;

        await server.WaitAssertion(() =>
        {
            var query = entMan.AllEntityQueryEnumerator<ShellMapAirlockComponent, DoorComponent, TransformComponent>();
            while (query.MoveNext(out var uid, out var shell, out var door, out var xform))
            {
                if (!shell.Animate || xform.MapID == MapId.Nullspace)
                    continue;

                doorUid = uid;
                actor = entMan.SpawnEntity("ShellMapMobERT", xform.Coordinates.Offset(new Vector2(0.5f, 0f)));
                entMan.EnsureComponent<ShellMapActorComponent>(actor);
                break;
            }

            Assert.That(doorUid, Is.Not.EqualTo(EntityUid.Invalid), "no animated shell-map airlock found");
        });

        await pair.RunTicksSync(60);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.GetComponent<DoorComponent>(doorUid).State, Is.EqualTo(DoorState.Open), "shell-map airlock did not open");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ShellMapHostilePrototypesSpawn()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var mapSystem = server.System<SharedMapSystem>();
        var testMap = await pair.CreateTestMap();

        EntityUid syndicate = default;
        EntityUid energy = default;
        EntityUid xeno = default;

        await server.WaitAssertion(() =>
        {
            var grid = testMap.Grid.Owner;
            for (var x = 0; x < 3; x++)
                mapSystem.SetTile(grid, testMap.Grid.Comp, new Vector2i(x, 0), new Tile(1));

            syndicate = entMan.SpawnEntity("ShellMapMobSyndicate", new EntityCoordinates(grid, new Vector2(0.5f, 0.5f)));
            energy = entMan.SpawnEntity("ShellMapMobSyndicateEnergy", new EntityCoordinates(grid, new Vector2(1.5f, 0.5f)));
            xeno = entMan.SpawnEntity("ShellMapMobXeno", new EntityCoordinates(grid, new Vector2(2.5f, 0.5f)));

            Assert.That(entMan.HasComponent<GunComponent>(syndicate), Is.True);
            Assert.That(entMan.HasComponent<GunComponent>(energy), Is.True);
            Assert.That(entMan.HasComponent<GunComponent>(xeno), Is.False);
        });

        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.EntityExists(syndicate), Is.True);
            Assert.That(entMan.EntityExists(energy), Is.True);
            Assert.That(entMan.EntityExists(xeno), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ShellMapCivilianPrototypesSpawn()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var testMap = await pair.CreateTestMap();

        var prototypes = new[]
        {
            "ShellMapMobCivilianHuman",
            "ShellMapMobCivilianVulpkanin",
            "ShellMapMobCivilianAnthromorph",
            "ShellMapMobNfsdHuman",
            "ShellMapMobNfsdVulpkanin",
            "ShellMapMobNfsdAnthromorph",
            "ShellMapMobBeachCivilianHuman",
            "ShellMapMobBeachCivilianVulpkanin",
            "ShellMapMobBeachCivilianAnthromorph",
            "ShellMapMobBartenderHuman",
            "ShellMapMobBartenderVulpkanin",
            "ShellMapMobBartenderAnthromorph",
        };

        var spawned = new EntityUid[prototypes.Length];

        await server.WaitAssertion(() =>
        {
            var grid = testMap.Grid.Owner;
            for (var i = 0; i < prototypes.Length; i++)
                spawned[i] = entMan.SpawnEntity(prototypes[i], new EntityCoordinates(grid, new Vector2(i + 0.5f, 0.5f)));

            foreach (var uid in spawned)
            {
                Assert.That(entMan.HasComponent<LoadoutComponent>(uid), Is.True);
                Assert.That(entMan.HasComponent<MobStateComponent>(uid), Is.True);
            }
        });

        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            foreach (var uid in spawned)
                Assert.That(entMan.EntityExists(uid), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ShellMapGoalBranchMovesTheActor()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var mapSystem = server.System<SharedMapSystem>();
        var prototype = server.ResolveDependency<IPrototypeManager>();
        var resources = server.ResolveDependency<IResourceManager>();
        var testMap = await pair.CreateTestMap();

        EntityUid actor = default;

        await server.WaitAssertion(() =>
        {
            var grid = testMap.Grid.Owner;
            mapSystem.SetTile(grid, testMap.Grid.Comp, new Vector2i(0, 0), new Tile(1));
            mapSystem.SetTile(grid, testMap.Grid.Comp, new Vector2i(1, 0), new Tile(1));
            mapSystem.SetTile(grid, testMap.Grid.Comp, new Vector2i(2, 0), new Tile(1));
            mapSystem.SetTile(grid, testMap.Grid.Comp, new Vector2i(3, 0), new Tile(1));

            actor = entMan.SpawnEntity("ShellMapMobERT", new EntityCoordinates(grid, new Vector2(0.5f, 0.5f)));
            var goal = entMan.EnsureComponent<ShellMapGoalComponent>(actor);
            goal.Target = new EntityCoordinates(grid, new Vector2(3.5f, 0.5f));
            goal.Reached = false;

            Assert.That(entMan.HasComponent<ShellMapVoiceComponent>(actor), Is.True);

            var voice = entMan.GetComponent<ShellMapVoiceComponent>(actor);
            var collection = prototype.Index<SoundCollectionPrototype>(voice.Collection);
            Assert.That(collection.PickFiles, Is.Not.Empty, "shell-map ERT voice collection is empty");

            foreach (var file in collection.PickFiles)
                Assert.That(resources.ContentFileExists(file), Is.True, $"missing shell-map voice line {file}");
        });

        await pair.RunTicksSync(60);

        await server.WaitAssertion(() =>
        {
            Assert.That(server.Transform(actor).LocalPosition.X, Is.GreaterThan(0.75f), "goal HTN branch did not move the actor");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ShellMapDirectorSpawnsFriendliesWhenWatched()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Fresh = true });
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var players = server.ResolveDependency<IPlayerManager>();

        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            var session = players.Sessions.First();
            server.EntMan.EventBus.RaiseEvent(EventSource.Local, new PlayerJoinedLobbyEvent(session));
        });

        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            var friends = 0;
            var godmode = 0;
            var anchored = 0;

            var query = entMan.EntityQueryEnumerator<ShellMapActorComponent, TransformComponent>();
            while (query.MoveNext(out var uid, out var actor, out var xform))
            {
                if (!actor.Friendly || xform.MapID == MapId.Nullspace)
                    continue;

                friends++;
                if (entMan.HasComponent<GodmodeComponent>(uid))
                    godmode++;
                if (xform.Anchored)
                    anchored++;
            }

            Assert.That(friends, Is.EqualTo(13), "friendly markers did not spawn one NPC each");
            Assert.That(godmode, Is.EqualTo(6), "godmode friendly markers were not applied");
            Assert.That(anchored, Is.EqualTo(13), "static friendly NPCs were not anchored");
        });

        await pair.CleanReturnAsync();
    }
}
