using System;
using Automation.Config;

namespace Harness.Cli {
    public sealed class HarnessCommandLine {
        public string Host = "127.0.0.1";
        public string Mode = "oneshot";
        public int ClientId = -1;
        public int IpcPort;
        public string Cmd;
        public string Uid;
        public int RoomId = -1;
        public int MaxPeople = 4;
        public int Players = 2;
        public int Slot;
        public string Role = "host";
        public string CoordDir;
        public bool ReadyOn = true;
        public bool BuyFirst;
        public float BattleTimeoutSec = 30f;
        public string LogFile;

        public NetworkEndpointConfig ToEndpointConfig() {
            return new NetworkEndpointConfig {
                Host = Host,
                DefaultTimeoutSeconds = 120f,
                BattleIdleTimeoutSeconds = BattleTimeoutSec
            };
        }
    }

    public static class CommandParser {
        public static HarnessCommandLine Parse(string[] args) {
            var result = new HarnessCommandLine();
            if (args == null)
                return result;

            for (var i = 0; i < args.Length; i++) {
                string arg = args[i];
                if (string.IsNullOrEmpty(arg))
                    continue;

                switch (arg) {
                    case "--host":
                        result.Host = NextValue(args, ref i, result.Host);
                        break;
                    case "--mode":
                        result.Mode = NextValue(args, ref i, result.Mode);
                        break;
                    case "--client-id":
                    case "--clientId":
                        result.ClientId = ParseInt(NextValue(args, ref i, "-1"), result.ClientId);
                        break;
                    case "--ipc-port":
                    case "--ipcPort":
                        result.IpcPort = ParseInt(NextValue(args, ref i, "0"), result.IpcPort);
                        break;
                    case "--cmd":
                        result.Cmd = NextValue(args, ref i, result.Cmd);
                        break;
                    case "--uid":
                        result.Uid = NextValue(args, ref i, result.Uid);
                        break;
                    case "--roomId":
                    case "--room-id":
                        result.RoomId = ParseInt(NextValue(args, ref i, "-1"), result.RoomId);
                        break;
                    case "--max":
                    case "--max-people":
                        result.MaxPeople = ParseInt(NextValue(args, ref i, "4"), result.MaxPeople);
                        break;
                    case "--players":
                        result.Players = ParseInt(NextValue(args, ref i, "2"), result.Players);
                        break;
                    case "--slot":
                        result.Slot = ParseInt(NextValue(args, ref i, "0"), result.Slot);
                        break;
                    case "--role":
                        result.Role = NextValue(args, ref i, result.Role);
                        break;
                    case "--coordDir":
                    case "--coord-dir":
                        result.CoordDir = NextValue(args, ref i, result.CoordDir);
                        break;
                    case "--ready-on":
                        result.ReadyOn = true;
                        break;
                    case "--ready-off":
                        result.ReadyOn = false;
                        break;
                    case "--buy-first":
                        result.BuyFirst = true;
                        break;
                    case "--battle-timeout":
                        result.BattleTimeoutSec = ParseFloat(NextValue(args, ref i, "30"), result.BattleTimeoutSec);
                        break;
                    case "--logFile":
                    case "--log-file":
                        result.LogFile = NextValue(args, ref i, result.LogFile);
                        break;
                }
            }

            return result;
        }

        static string NextValue(string[] args, ref int index, string fallback) {
            if (index + 1 >= args.Length)
                return fallback;
            index++;
            return args[index];
        }

        static int ParseInt(string value, int fallback) {
            return int.TryParse(value, out int parsed) ? parsed : fallback;
        }

        static float ParseFloat(string value, float fallback) {
            return float.TryParse(value, out float parsed) ? parsed : fallback;
        }
    }
}
