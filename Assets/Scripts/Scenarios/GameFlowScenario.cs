using System;
using System.Collections;
using Automation.Sessions;
using Harness.Cli;
using UnityEngine;

namespace Harness.Scenarios {
    public static class GameFlowScenario {
        public static IEnumerator Run(GameClientSession client, HarnessCommandLine args) {
            if (!PlayerData.IsInit()) {
                string uid = null;
                yield return client.Auth.RegisterAndLogin(value => uid = value);
                Console.WriteLine("[Harness] game-flow uid=" + uid);
            }

            if (!client.Lobby.IsInRoom) {
                yield return LobbyScenario.CreateAndReady(client, args.MaxPeople);
                yield return client.Lobby.WaitForAllReady();
            }

            if (args.BuyFirst)
                yield return client.Shop.AutoBuyFirst();
            else
                yield return client.Shop.Skip();

            int roomId = client.Lobby.RoomId;
            yield return client.Map.InitMap(roomId);
            yield return client.Map.SelectDefaultRoute();
            yield return client.Map.WaitForMapCommit();
            Console.WriteLine("[Harness] map selectId=" + client.Map.SelectedRouteId);

            yield return client.Battle.Connect();
            yield return client.Battle.PlayerReady();
            yield return client.Battle.WaitForBattleStart();
            Console.WriteLine("[Harness] battle started");
            yield return client.Battle.IdleUntilEnd(args.BattleTimeoutSec);
            Console.WriteLine("[Harness] battle ended");

            yield return LobbyScenario.Leave(client);
            yield return client.Auth.Logout();
        }
    }
}
