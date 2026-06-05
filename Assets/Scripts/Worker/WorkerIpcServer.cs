using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Harness.Worker {
    public sealed class WorkerIpcServer : IDisposable {
        readonly int m_port;
        readonly ConcurrentQueue<PendingWork> m_queue = new ConcurrentQueue<PendingWork>();
        TcpListener m_listener;
        Thread m_acceptThread;
        volatile bool m_running;

        public WorkerIpcServer(int port) {
            m_port = port;
        }

        public bool TryDequeue(out PendingWork work) => m_queue.TryDequeue(out work);

        public void Start() {
            if (m_running)
                return;

            m_listener = new TcpListener(IPAddress.Loopback, m_port);
            m_listener.Start();
            m_running = true;
            m_acceptThread = new Thread(AcceptLoop) {
                IsBackground = true,
                Name = "WorkerIpcAccept"
            };
            m_acceptThread.Start();
            Console.WriteLine("[Worker] IPC listening on 127.0.0.1:" + m_port);
        }

        void AcceptLoop() {
            while (m_running) {
                try {
                    using (TcpClient client = m_listener.AcceptTcpClient())
                    using (NetworkStream stream = client.GetStream())
                    using (var reader = new StreamReader(stream, Encoding.UTF8, false, 1024, leaveOpen: true))
                    using (var writer = new StreamWriter(stream, Encoding.UTF8, 1024, leaveOpen: true) { AutoFlush = true }) {
                        string line = reader.ReadLine();
                        if (string.IsNullOrWhiteSpace(line))
                            continue;

                        string action;
                        string payload;
                        ParseLine(line, out action, out payload);

                        var work = new PendingWork {
                            Action = action,
                            PayloadJson = payload,
                            Respond = (ok, body) => {
                                writer.WriteLine((ok ? "OK " : "ERR ") + body);
                            }
                        };

                        m_queue.Enqueue(work);
                        work.WaitHandle.Wait(TimeSpan.FromMinutes(5));
                    }
                } catch (SocketException ex) when (!m_running) {
                    Debug.Log("[WorkerIpc] listener stopped: " + ex.Message);
                } catch (Exception ex) {
                    if (m_running)
                        Debug.LogWarning("[WorkerIpc] accept error: " + ex.Message);
                }
            }
        }

        static void ParseLine(string line, out string action, out string payload) {
            line = line.Trim();
            int space = line.IndexOf(' ');
            if (space < 0) {
                action = line;
                payload = null;
                return;
            }

            action = line.Substring(0, space).Trim();
            payload = line.Substring(space + 1).Trim();
            if (payload.Length == 0)
                payload = null;
        }

        public void Dispose() {
            m_running = false;
            try {
                m_listener?.Stop();
            } catch {
                // ignored
            }

            if (m_acceptThread != null && m_acceptThread.IsAlive)
                m_acceptThread.Join(500);
        }
    }

    public sealed class PendingWork {
        public string Action;
        public string PayloadJson;
        public Action<bool, string> Respond;
        public readonly ManualResetEventSlim WaitHandle = new ManualResetEventSlim(false);
    }
}
