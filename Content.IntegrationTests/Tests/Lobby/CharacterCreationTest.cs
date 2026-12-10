using Content.Client.Lobby;
using Content.Server.Preferences.Managers;
using Content.Shared.CCVar;
using Content.Shared.Preferences;
using Robust.Client.State;
using Robust.Shared.Network;

namespace Content.IntegrationTests.Tests.Lobby
{
    [TestFixture]
    [TestOf(typeof(ClientPreferencesManager))]
    [TestOf(typeof(ServerPreferencesManager))]
    public sealed class CharacterCreationTest
    {
        [Test]
        public async Task CreateDeleteCreateTest()
        {
            await using var pair = await PoolManager.GetServerClient(new PoolSettings { InLobby = true });
            var server = pair.Server;
            var client = pair.Client;

            var clientNetManager = client.ResolveDependency<IClientNetManager>();
            var clientStateManager = client.ResolveDependency<IStateManager>();
            var clientPrefManager = client.ResolveDependency<IClientPreferencesManager>();

            var serverPrefManager = server.ResolveDependency<IServerPreferencesManager>();


            // Need to run them in sync to receive the messages.
            await pair.RunTicksSync(1);

            await PoolManager.WaitUntil(client, () => clientStateManager.CurrentState is LobbyState, 600);

            Assert.That(clientNetManager.ServerChannel, Is.Not.Null);

            var clientNetId = clientNetManager.ServerChannel.UserId;
            HumanoidCharacterProfile profile = null;

            await client.WaitAssertion(() =>
            {
                clientPrefManager.SelectCharacter(0);

                var clientCharacters = clientPrefManager.Preferences?.Characters;
                Assert.That(clientCharacters, Is.Not.Null);
                Assert.Multiple(() =>
                {
                    Assert.That(clientCharacters, Has.Count.EqualTo(1));

                    Assert.That(clientStateManager.CurrentState, Is.TypeOf<LobbyState>());
                });

                profile = HumanoidCharacterProfile.Random();
                clientPrefManager.CreateCharacter(profile);

                clientCharacters = clientPrefManager.Preferences?.Characters;

                Assert.That(clientCharacters, Is.Not.Null);
                Assert.That(clientCharacters, Has.Count.EqualTo(2));
                Assert.That(clientCharacters[1].MemberwiseEquals(profile));
            });

            await PoolManager.WaitUntil(server, () => serverPrefManager.GetPreferences(clientNetId).Characters.Count == 2, maxTicks: 60);

            await server.WaitAssertion(() =>
            {
                var serverCharacters = serverPrefManager.GetPreferences(clientNetId).Characters;

                Assert.That(serverCharacters, Has.Count.EqualTo(2));
                Assert.That(serverCharacters[1].MemberwiseEquals(profile));
            });

            await client.WaitAssertion(() =>
            {
                clientPrefManager.DeleteCharacter(1);

                var clientCharacters = clientPrefManager.Preferences?.Characters.Count;
                Assert.That(clientCharacters, Is.EqualTo(1));
            });

            await PoolManager.WaitUntil(server, () => serverPrefManager.GetPreferences(clientNetId).Characters.Count == 1, maxTicks: 60);

            await server.WaitAssertion(() =>
            {
                var serverCharacters = serverPrefManager.GetPreferences(clientNetId).Characters.Count;
                Assert.That(serverCharacters, Is.EqualTo(1));
            });

            await client.WaitIdleAsync();

            await client.WaitAssertion(() =>
            {
                profile = HumanoidCharacterProfile.Random();

                clientPrefManager.CreateCharacter(profile);

                var clientCharacters = clientPrefManager.Preferences?.Characters;

                Assert.That(clientCharacters, Is.Not.Null);
                Assert.That(clientCharacters, Has.Count.EqualTo(2));
                Assert.That(clientCharacters[1].MemberwiseEquals(profile));
            });

            await PoolManager.WaitUntil(server, () => serverPrefManager.GetPreferences(clientNetId).Characters.Count == 2, maxTicks: 60);

            await server.WaitAssertion(() =>
            {
                var serverCharacters = serverPrefManager.GetPreferences(clientNetId).Characters;

                Assert.That(serverCharacters, Has.Count.EqualTo(2));
                Assert.That(serverCharacters[1].MemberwiseEquals(profile));
            });
            await pair.CleanReturnAsync();
        }

        [Test]
        public async Task OverLimitCharacterTest()
        {
            // Use a fresh pair so leftover characters from earlier lobby tests cannot fill the cap.
            await using var pair = await PoolManager.GetServerClient(new PoolSettings { InLobby = true, Fresh = true });
            var server = pair.Server;
            var client = pair.Client;

            var clientNetManager = client.ResolveDependency<IClientNetManager>();
            var clientStateManager = client.ResolveDependency<IStateManager>();
            var clientPrefManager = client.ResolveDependency<IClientPreferencesManager>();
            var serverPrefManager = server.ResolveDependency<IServerPreferencesManager>();

            await pair.RunTicksSync(1);
            await PoolManager.WaitUntil(client, () => clientStateManager.CurrentState is LobbyState, 600);
            Assert.That(clientNetManager.ServerChannel, Is.Not.Null);
            var clientNetId = clientNetManager.ServerChannel.UserId;

            // Give the client enough slots for a second character, then create one.
            server.CfgMan.SetCVar(CCVars.GameMaxCharacterSlots, 2);
            await PoolManager.WaitUntil(client,
                () => clientPrefManager.Settings?.MaxCharacterSlots == 2, 60);

            await client.WaitAssertion(() => clientPrefManager.CreateCharacter(HumanoidCharacterProfile.Random()));
            await PoolManager.WaitUntil(server,
                () => serverPrefManager.GetPreferences(clientNetId).Characters.Count == 2, 60);

            await client.WaitAssertion(() => clientPrefManager.SelectCharacter(1));
            await PoolManager.WaitUntil(server,
                () => serverPrefManager.GetPreferences(clientNetId).SelectedCharacterIndex == 1, 60);

            // Lowering the cap should move the selection back into a valid slot and update the client live.
            server.CfgMan.SetCVar(CCVars.GameMaxCharacterSlots, 1);
            await PoolManager.WaitUntil(server,
                () => serverPrefManager.GetPreferences(clientNetId).SelectedCharacterIndex == 0, 60);
            await PoolManager.WaitUntil(client,
                () => clientPrefManager.Settings?.MaxCharacterSlots == 1, 60);

            Assert.Multiple(() =>
            {
                Assert.That(serverPrefManager.GetPreferences(clientNetId).SelectedCharacterIndex, Is.EqualTo(0));
                Assert.That(clientPrefManager.Settings?.MaxCharacterSlots, Is.EqualTo(1));
            });

            // Characters above the cap stay saved but must be deletable so players can clean them up.
            await client.WaitAssertion(() => clientPrefManager.DeleteCharacter(1));
            await PoolManager.WaitUntil(server,
                () => serverPrefManager.GetPreferences(clientNetId).Characters.Count == 1, 60);

            Assert.That(serverPrefManager.GetPreferences(clientNetId).Characters.ContainsKey(1), Is.False);

            await pair.CleanReturnAsync();
        }
    }
}
