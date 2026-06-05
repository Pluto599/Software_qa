using System;
using System.Collections;
using System.IO;
using Automation.Sessions;
using Harness.Cli;
using Harness.Scenarios;
using Harness.Worker;
using UnityEngine;

namespace Harness.Bootstrap {
    public class HarnessHost : MonoBehaviour {
        static HarnessHost s_active;
        bool m_done;
        int m_exitCode;

        WorkerIpcServer m_ipcServer;
        WorkerActionRouter m_router;
        GameClientSession m_workerClient;

        public static bool IsDone => s_active == null || s_active.m_done;

        public static int ExitCode => s_active?.m_exitCode ?? 0;

        public void Begin(HarnessCommandLine args) {
            if (s_active != null && s_active != this) {
                Debug.LogError("[HarnessHost] Already running.");
                return;
            }

            s_active = this;
            DontDestroyOnLoad(gameObject);
            StartCoroutine(Run(args));
        }

        public void BeginWorker(HarnessCommandLine args) {
            if (s_active != null && s_active != this) {
                Debug.LogError("[HarnessHost] Worker already running.");
                return;
            }

            s_active = this;
            DontDestroyOnLoad(gameObject);
            StartCoroutine(RunWorker(args));
        }

        IEnumerator Run(HarnessCommandLine args) {
            m_exitCode = 0;
            if (!string.IsNullOrEmpty(args.LogFile)) {
                var logDir = Path.GetDirectoryName(args.LogFile);
                if (!string.IsNullOrEmpty(logDir))
                    Directory.CreateDirectory(logDir);
            }

            yield return CliEntry.Execute(args);
            m_done = true;
            s_active = null;
            HarnessApplication.Quit(m_exitCode);
        }

        IEnumerator RunWorker(HarnessCommandLine args) {
            m_exitCode = 0;
            m_workerClient = new GameClientSession(args.ToEndpointConfig());
            m_router = new WorkerActionRouter(m_workerClient, args.ClientId);
            m_ipcServer = new WorkerIpcServer(args.IpcPort);
            m_ipcServer.Start();

            Console.WriteLine("[Worker] ready clientId=" + args.ClientId + " ipcPort=" + args.IpcPort);

            while (!m_router.ShutdownRequested) {
                if (m_ipcServer.TryDequeue(out PendingWork work)) {
                    yield return ProcessWork(work);
                    continue;
                }

                yield return null;
            }

            m_ipcServer.Dispose();
            m_workerClient.DisconnectAll();
            m_done = true;
            s_active = null;
            HarnessApplication.Quit(m_exitCode);
        }

        IEnumerator ProcessWork(PendingWork work) {
            object result = null;
            string error = null;
            bool completed = false;

            var routine = m_router.Execute(
                    work.Action,
                    work.PayloadJson,
                    value => {
                        result = value;
                        completed = true;
                    },
                    message => {
                        error = message;
                        completed = true;
                    });

            while (true) {
                try {
                    if (!routine.MoveNext())
                        break;
                } catch (Exception ex) {
                    error = ex.Message;
                    completed = true;
                    break;
                }

                yield return routine.Current;
            }

            if (!completed)
                error = "Action completed without IPC result";

            if (error != null)
                work.Respond(false, error);
            else
                work.Respond(true, ToJson(result));

            work.WaitHandle.Set();
        }

        static string ToJson(object value) {
            if (value == null)
                return "{}";

            if (value is string text)
                return text;

            return JsonUtility.ToJson(value);
        }
    }

    public static class HarnessApplication {
        public static void Quit(int exitCode) {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(exitCode);
#else
            Application.Quit(exitCode);
#endif
        }
    }
}
