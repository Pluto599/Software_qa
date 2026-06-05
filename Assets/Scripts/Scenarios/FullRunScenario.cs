using System;
using System.Collections;
using System.IO;
using Automation.Rules;
using Automation.Sessions;
using Automation.Util;
using Harness.Cli;
using Harness.Launcher;
using UnityEngine;

namespace Harness.Scenarios {
    public static class FullRunScenario {
        public static IEnumerator RunOrchestrator(HarnessCommandLine args) {
            string coordDir = args.CoordDir;
            if (string.IsNullOrEmpty(coordDir))
                coordDir = Path.Combine(Directory.GetCurrentDirectory(), "coord", DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"));

            Directory.CreateDirectory(coordDir);
            Console.WriteLine("[Harness] coordDir=" + Path.GetFullPath(coordDir));

            var processes = new System.Collections.Generic.List<System.Diagnostics.Process>();
            try {
                for (var slot = 0; slot < args.Players; slot++) {
                    string role = slot == 0 ? "host" : "guest";
                    processes.Add(ProcessLauncher.StartPlayerSlot(args, coordDir, slot, role));
                }

                var deadline = Time.realtimeSinceStartup + args.BattleTimeoutSec + 120f;
                while (Time.realtimeSinceStartup < deadline) {
                    var allExited = true;
                    for (var i = 0; i < processes.Count; i++) {
                        if (!processes[i].HasExited)
                            allExited = false;
                    }

                    if (allExited)
                        break;

                    yield return null;
                }

                var failed = false;
                for (var i = 0; i < processes.Count; i++) {
                    var process = processes[i];
                    if (!process.HasExited) {
                        Console.Error.WriteLine("[Harness] slot " + i + " timed out");
                        failed = true;
                        try { process.Kill(); } catch { }
                        continue;
                    }

                    if (process.ExitCode != 0) {
                        Console.Error.WriteLine("[Harness] slot " + i + " exitCode=" + process.ExitCode);
                        failed = true;
                    }
                }

                if (failed)
                    throw new AutomationException("full-run failed; see slot logs");
            } finally {
                for (var i = 0; i < processes.Count; i++) {
                    processes[i].Dispose();
                }
            }

            Console.WriteLine("[Harness] full-run complete players=" + args.Players);
        }

        public static IEnumerator RunPlayerSlot(GameClientSession client, HarnessCommandLine args) {
            if (string.IsNullOrEmpty(args.CoordDir))
                throw new AutomationException("--coord-dir is required for player-slot");

            Directory.CreateDirectory(args.CoordDir);
            bool isHost = string.Equals(args.Role, "host", StringComparison.OrdinalIgnoreCase);

            string uid = null;
            yield return client.Auth.RegisterAndLogin(value => uid = value);
            CoordHelper.WriteJson(args.CoordDir, $"player_{args.Slot}.json", new PlayerCoord { uid = uid, slot = args.Slot });

            int roomId;
            if (isHost) {
                yield return client.Lobby.CreateRoom(args.MaxPeople);
                roomId = client.Lobby.RoomId;
                CoordHelper.WriteJson(args.CoordDir, "room.json", new RoomCoord { roomId = roomId });
                Console.WriteLine("[Harness] host roomId=" + roomId);

                if (args.Slot == 0) {
                    for (var guestSlot = 1; guestSlot < args.Players; guestSlot++) {
                        yield return CoordHelper.WaitForFile(args.CoordDir, $"guest_joined_{guestSlot}.json", 60f);
                    }
                }
            } else {
                yield return CoordHelper.WaitForFile(args.CoordDir, "room.json", 60f);
                roomId = CoordHelper.ReadJson<RoomCoord>(args.CoordDir, "room.json").roomId;
                yield return client.Lobby.JoinRoom(roomId);
                CoordHelper.WriteJson(args.CoordDir, $"guest_joined_{args.Slot}.json", new GuestJoinedCoord { slot = args.Slot });
                Console.WriteLine("[Harness] guest joined roomId=" + roomId);
            }

            yield return client.Lobby.SetReady(true);
            yield return client.Lobby.WaitForAllReady();

            if (args.BuyFirst)
                yield return client.Shop.AutoBuyFirst();
            else
                yield return client.Shop.Skip();

            yield return client.Map.InitMap(roomId);
            int selectId;
            if (isHost) {
                selectId = MapRouteHelper.FirstRoot(client.Map.Map);
                if (selectId < 0)
                    throw new AutomationException("Could not resolve map root");
                CoordHelper.WriteJson(args.CoordDir, "map_select.json", new MapSelectCoord { selectId = selectId });
            } else {
                yield return CoordHelper.WaitForFile(args.CoordDir, "map_select.json", 30f);
                selectId = CoordHelper.ReadJson<MapSelectCoord>(args.CoordDir, "map_select.json").selectId;
            }

            yield return client.Map.SelectRoute(selectId);
            yield return client.Map.WaitForMapCommit();

            yield return client.Battle.Connect();
            yield return client.Battle.PlayerReady();
            yield return client.Battle.WaitForBattleStart();
            yield return client.Battle.IdleUntilEnd(args.BattleTimeoutSec);

            yield return client.Lobby.LeaveRoom();
            yield return client.Auth.Logout();

            File.WriteAllText(Path.Combine(args.CoordDir, $"done_{args.Slot}"), "ok");
            Console.WriteLine("[Harness] player-slot done slot=" + args.Slot);
        }
    }
}
