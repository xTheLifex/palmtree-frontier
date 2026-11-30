using System.Numerics;
using Content.Client.IconSmoothing;
using NUnit.Framework;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.UnitTesting;

namespace Content.IntegrationTests.Tests._PS;

[TestFixture]
public sealed class SandbagSmoothTest
{
    [Test]
    public async Task SandbagsUseConnectedCardinalStates()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var entMan = server.ResolveDependency<IEntityManager>();
        var mapSystem = server.System<SharedMapSystem>();
        var testMap = await pair.CreateTestMap();

        EntityUid[] sandbags = default!;

        await server.WaitAssertion(() =>
        {
            var grid = testMap.Grid.Owner;
            for (var x = 0; x < 3; x++)
                mapSystem.SetTile(grid, testMap.Grid.Comp, new Vector2i(x, 0), new Tile(1));

            sandbags = new[]
            {
                entMan.SpawnEntity("ShellMapDefenseSandbags", new EntityCoordinates(grid, new Vector2(0.5f, 0.5f))),
                entMan.SpawnEntity("ShellMapDefenseSandbags", new EntityCoordinates(grid, new Vector2(1.5f, 0.5f))),
                entMan.SpawnEntity("ShellMapDefenseSandbags", new EntityCoordinates(grid, new Vector2(2.5f, 0.5f))),
            };
        });

        await pair.RunTicksSync(10);

        await client.WaitAssertion(() =>
        {
            var spriteSystem = client.System<SpriteSystem>();
            var expected = new[] { "sandbags4", "sandbags12", "sandbags8" };

            for (var i = 0; i < sandbags.Length; i++)
            {
                var uid = pair.ToClientUid(sandbags[i]);
                Assert.That(client.EntMan.HasComponent<SpriteComponent>(uid), Is.True);
                Assert.That(client.EntMan.HasComponent<IconSmoothComponent>(uid), Is.True);

                var sprite = client.EntMan.GetComponent<SpriteComponent>(uid);
                var smooth = client.EntMan.GetComponent<IconSmoothComponent>(uid);
                Assert.That(smooth.Mode, Is.EqualTo(IconSmoothingMode.CardinalFlags));
                Assert.That(smooth.SmoothKey, Is.EqualTo("sandbags"));
                Assert.That(smooth.StateBase, Is.EqualTo("sandbags"));

                var state = spriteSystem.LayerGetRsiState((uid, sprite), 0);
                Assert.That(state.Name, Is.EqualTo(expected[i]));
            }
        });

        await pair.CleanReturnAsync();
    }
}
