using Automation.Bootstrap;
using Harness.Cli;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Harness.Bootstrap {
    /// <summary>
    /// -executeMethod runs in edit mode; NetworkManager and coroutines require play mode.
    /// Edit-mode entry sets isPlaying; this boots harness once play mode starts.
    /// </summary>
    public static class HarnessPlayModeBootstrap {
        public static bool TryEnterPlayModeForHarness(HarnessCommandLine args) {
#if UNITY_EDITOR
            if (EditorApplication.isPlaying)
                return false;

            EditorApplication.isPlaying = true;
            return true;
#else
            return false;
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void BootFromCommandLine() {
            if (Object.FindObjectOfType<HarnessHost>() != null)
                return;

            var args = CommandParser.Parse(System.Environment.GetCommandLineArgs());
            if (IsWorkerMode(args)) {
                if (args.ClientId < 0 || args.IpcPort <= 0)
                    return;

                AutomationBootstrap.Init(args.ToEndpointConfig());
                var workerGo = new GameObject("[HarnessWorker]");
                workerGo.AddComponent<HarnessHost>().BeginWorker(args);
                return;
            }

            if (string.IsNullOrEmpty(args.Cmd))
                return;

            AutomationBootstrap.Init(args.ToEndpointConfig());
            var hostGo = new GameObject("[HarnessHost]");
            hostGo.AddComponent<HarnessHost>().Begin(args);
        }

        static bool IsWorkerMode(HarnessCommandLine args) {
            return string.Equals(args.Mode, "worker", System.StringComparison.OrdinalIgnoreCase);
        }
    }
}
