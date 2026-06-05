using System;
using System.Collections;
using Automation.Bootstrap;
using Automation.Config;
using Automation.Sessions;
using Automation.Util;
using Harness.Bootstrap;
using Harness.Launcher;
using Harness.Scenarios;
using UnityEngine;

namespace Harness.Cli {
    public static class CliEntry {
        public static void Main() {
            var args = CommandParser.Parse(Environment.GetCommandLineArgs());
            if (IsWorkerMode(args)) {
                if (args.ClientId < 0 || args.IpcPort <= 0) {
                    PrintUsage();
                    HarnessApplication.Quit(1);
                    return;
                }

                if (HarnessPlayModeBootstrap.TryEnterPlayModeForHarness(args))
                    return;
                return;
            }

            if (string.IsNullOrEmpty(args.Cmd)) {
                PrintUsage();
                HarnessApplication.Quit(1);
                return;
            }

            if (args.Players > 0 && args.MaxPeople < args.Players)
                args.MaxPeople = args.Players;

            if (HarnessPlayModeBootstrap.TryEnterPlayModeForHarness(args))
                return;
        }

        static bool IsWorkerMode(HarnessCommandLine args) {
            return string.Equals(args.Mode, "worker", StringComparison.OrdinalIgnoreCase);
        }

        public static IEnumerator Execute(HarnessCommandLine args) {
            var client = new GameClientSession(args.ToEndpointConfig());

            switch (args.Cmd) {
                case "register":
                    yield return RegisterLoginScenario.RegisterOnly(client);
                    break;
                case "login":
                    yield return RegisterLoginScenario.LoginOnly(client, args.Uid);
                    break;
                case "logout":
                    yield return RegisterLoginScenario.LogoutSafely(client);
                    break;
                case "list-rooms":
                    yield return RegisterLoginScenario.EnsureLoggedIn(client, args.Uid);
                    yield return LobbyScenario.ListRooms(client);
                    break;
                case "create-room":
                    yield return RegisterLoginScenario.EnsureLoggedIn(client, args.Uid);
                    yield return LobbyScenario.CreateRoom(client, args.MaxPeople);
                    break;
                case "join-room":
                    yield return RegisterLoginScenario.EnsureLoggedIn(client, args.Uid);
                    yield return LobbyScenario.JoinRoom(client, args.RoomId);
                    break;
                case "ready":
                    yield return RegisterLoginScenario.EnsureLoggedIn(client, args.Uid);
                    yield return LobbyScenario.SetReady(client, args.ReadyOn);
                    break;
                case "leave-room":
                    yield return RegisterLoginScenario.EnsureLoggedIn(client, args.Uid);
                    yield return LobbyScenario.Leave(client);
                    break;
                case "game-flow":
                    yield return GameFlowScenario.Run(client, args);
                    break;
                case "full-run":
                    yield return FullRunScenario.RunOrchestrator(args);
                    yield break;
                case "player-slot":
                    yield return FullRunScenario.RunPlayerSlot(client, args);
                    break;
                default:
                    throw new AutomationException("Unknown command: " + args.Cmd);
            }

            client.DisconnectAll();
        }

        static void PrintUsage() {
            const string usage = @"
Software_qa harness commands (--cmd):
  register              Register and print uid
  login --uid X         Login existing uid
  logout                Leave room (if any) and logout
  list-rooms            List lobby rooms (requires login)
  create-room --max N   Create room and print roomId
  join-room --room-id N Join room
  ready [--ready-on|--ready-off]
  leave-room            Leave current room
  game-flow             Single-player SHOP->MAP->BATTLE flow
  full-run --players N  Spawn N player-slot processes
  player-slot --role host|guest --slot N --coord-dir PATH

Worker mode (long-lived IPC process):
  --mode worker --client-id N --ipc-port P [--host 127.0.0.1]

Common flags:
  --host 127.0.0.1
  --uid <uid>
  --buy-first           Buy first shop item in game-flow
  --battle-timeout 30
";
            Console.WriteLine(usage);
        }
    }
}
