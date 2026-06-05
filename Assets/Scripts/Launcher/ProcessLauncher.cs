using System;
using System.Diagnostics;
using System.IO;
using Harness.Cli;
using UnityEngine;

namespace Harness.Launcher {
    public static class ProcessLauncher {
        public static Process StartWorker(HarnessCommandLine template, int clientId, int ipcPort) {
            string unityPath = ResolveUnityExecutable();
            string projectPath = ResolveProjectPath();

            string arguments = string.Join(" ",
                    "-batchmode",
                    "-nographics",
                    "-projectPath", Quote(projectPath),
                    "-executeMethod", "Harness.Cli.CliEntry.Main",
                    "--mode", "worker",
                    "--client-id", clientId.ToString(),
                    "--ipc-port", ipcPort.ToString(),
                    "--host", template.Host);

            Console.WriteLine("[Harness] spawn worker clientId=" + clientId + " ipcPort=" + ipcPort);

            var startInfo = new ProcessStartInfo {
                FileName = unityPath,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            return Process.Start(startInfo);
        }

        public static Process StartPlayerSlot(HarnessCommandLine template, string coordDir, int slot, string role) {
            string unityPath = ResolveUnityExecutable();
            string projectPath = ResolveProjectPath();

            string arguments = string.Join(" ",
                    "-batchmode",
                    "-nographics",
                    "-projectPath", Quote(projectPath),
                    "-executeMethod", "Harness.Cli.CliEntry.Main",
                    "--host", template.Host,
                    "--cmd", "player-slot",
                    "--role", role,
                    "--slot", slot.ToString(),
                    "--coord-dir", Quote(coordDir),
                    "--max", template.MaxPeople.ToString(),
                    "--players", template.Players.ToString(),
                    "--battle-timeout", template.BattleTimeoutSec.ToString("0"));

            if (template.BuyFirst)
                arguments += " --buy-first";

            string logFile = Path.Combine(coordDir, $"slot_{slot}.log");
            arguments += " --log-file " + Quote(logFile);

            Console.WriteLine("[Harness] spawn slot=" + slot + " role=" + role);

            var startInfo = new ProcessStartInfo {
                FileName = unityPath,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            return Process.Start(startInfo);
        }

        static string ResolveUnityExecutable() {
            string fromEnv = Environment.GetEnvironmentVariable("UNITY_EDITOR");
            if (!string.IsNullOrEmpty(fromEnv) && File.Exists(fromEnv))
                return fromEnv;

            string hubRoot = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    "Unity", "Hub", "Editor");
            if (Directory.Exists(hubRoot)) {
                foreach (string dir in Directory.GetDirectories(hubRoot)) {
                    string candidate = Path.Combine(dir, "Editor", "Unity.exe");
                    if (File.Exists(candidate))
                        return candidate;
                }
            }

            throw new InvalidOperationException(
                    "Unity.exe not found. Set UNITY_EDITOR to the Unity executable path.");
        }

        static string ResolveProjectPath() {
            string fromEnv = Environment.GetEnvironmentVariable("HARNESS_PROJECT_PATH");
            if (!string.IsNullOrEmpty(fromEnv))
                return Path.GetFullPath(fromEnv);

            return Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        }

        static string Quote(string value) {
            if (string.IsNullOrEmpty(value))
                return "\"\"";
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }
    }
}
