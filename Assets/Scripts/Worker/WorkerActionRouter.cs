using System;
using System.Collections;
using System.Collections.Generic;
using Automation.Protocol;
using Automation.Sessions;
using Automation.Util;
using Harness.Scenarios;
using Network.Messages;
using UnityEngine;

namespace Harness.Worker {
    public sealed class WorkerActionRouter {
        readonly GameClientSession m_client;
        readonly int m_clientId;
        bool m_shutdownRequested;

        public bool ShutdownRequested => m_shutdownRequested;

        public WorkerActionRouter(GameClientSession client, int clientId) {
            m_client = client ?? throw new ArgumentNullException(nameof(client));
            m_clientId = clientId;
        }

        public IEnumerator Execute(string action, string payloadJson, Action<object> onResult, Action<string> onError) {
            switch (Normalize(action)) {
                case "ping":
                    onResult?.Invoke(new PingResponse { ok = true, clientId = m_clientId });
                    yield break;
                case "register":
                    yield return Register(onResult, onError);
                    yield break;
                case "login":
                    yield return Login(payloadJson, onResult, onError);
                    yield break;
                case "logout":
                    yield return Logout(onResult, onError);
                    yield break;
                case "status":
                    yield return BuildStatus(onResult, onError);
                    yield break;
                case "shutdown":
                    yield return Shutdown(onResult, onError);
                    yield break;
                case "lobby-connect":
                    yield return LobbyConnect(onResult, onError);
                    yield break;
                case "list-rooms":
                    yield return ListRooms(onResult, onError);
                    yield break;
                case "create-room":
                    yield return CreateRoom(payloadJson, onResult, onError);
                    yield break;
                case "join-room":
                    yield return JoinRoom(payloadJson, onResult, onError);
                    yield break;
                case "leave-room":
                    yield return LeaveRoom(onResult, onError);
                    yield break;
                case "ready-on":
                    yield return SetReady(true, onResult, onError);
                    yield break;
                case "ready-off":
                    yield return SetReady(false, onResult, onError);
                    yield break;
                case "shop-init":
                    yield return ShopInit(onResult, onError);
                    yield break;
                case "shop-buy-first":
                    yield return ShopBuyFirst(onResult, onError);
                    yield break;
                case "map-init":
                    yield return MapInit(onResult, onError);
                    yield break;
                case "map-select":
                    yield return MapSelect(payloadJson, onResult, onError);
                    yield break;
                case "map-select-default":
                    yield return MapSelectDefault(onResult, onError);
                    yield break;
                case "wait-all-ready":
                    yield return WaitAllReady(payloadJson, onResult, onError);
                    yield break;
                case "wait-room-phase":
                    yield return WaitRoomPhase(payloadJson, onResult, onError);
                    yield break;
                case "wait-map-commit":
                    yield return WaitMapCommit(payloadJson, onResult, onError);
                    yield break;
                case "battle-ready":
                    yield return BattleReady(onResult, onError);
                    yield break;
                case "wait-battle-start":
                    yield return WaitBattleStart(onResult, onError);
                    yield break;
                case "battle-idle":
                    yield return BattleIdle(payloadJson, onResult, onError);
                    yield break;
                default:
                    onError?.Invoke("Unknown action: " + action);
                    yield break;
            }
        }

        IEnumerator Register(Action<object> onResult, Action<string> onError) {
            string uid = null;
            yield return m_client.Auth.Register(value => uid = value);
            if (string.IsNullOrEmpty(uid)) {
                onError?.Invoke("Register did not produce uid");
                yield break;
            }

            yield return m_client.Auth.Login(uid);
            onResult?.Invoke(new UidIpcResponse { uid = uid });
        }

        IEnumerator Login(string payloadJson, Action<object> onResult, Action<string> onError) {
            var payload = ParseJson<UidLoginPayload>(payloadJson);
            if (payload == null || string.IsNullOrEmpty(payload.uid)) {
                onError?.Invoke("login requires {\"uid\":\"...\"}");
                yield break;
            }

            yield return RegisterLoginScenario.LoginOnly(m_client, payload.uid);
            onResult?.Invoke(new UidIpcResponse { uid = payload.uid });
        }

        IEnumerator Logout(Action<object> onResult, Action<string> onError) {
            yield return RegisterLoginScenario.LogoutSafely(m_client);
            onResult?.Invoke(new WorkerOkResponse());
        }

        IEnumerator Shutdown(Action<object> onResult, Action<string> onError) {
            yield return RegisterLoginScenario.LogoutSafely(m_client);
            m_client.DisconnectAll();
            m_shutdownRequested = true;
            onResult?.Invoke(new ShutdownResponse { ok = true, shutdown = true });
        }

        IEnumerator LobbyConnect(Action<object> onResult, Action<string> onError) {
            yield return m_client.Lobby.EnsureLongConnection();
            onResult?.Invoke(new WorkerOkResponse());
        }

        IEnumerator ListRooms(Action<object> onResult, Action<string> onError) {
            List<RoomInfo> rooms = null;
            yield return m_client.Lobby.ListRooms(list => rooms = list);

            if (rooms == null || rooms.Count == 0) {
                onResult?.Invoke(new RoomListIpcResponse { rooms = Array.Empty<RoomListEntry>() });
                yield break;
            }

            var entries = new RoomListEntry[rooms.Count];
            for (var i = 0; i < rooms.Count; i++) {
                entries[i] = new RoomListEntry {
                    roomId = rooms[i].roomId,
                    maximumPeople = rooms[i].maximumPeople
                };
            }

            onResult?.Invoke(new RoomListIpcResponse { rooms = entries });
        }

        IEnumerator CreateRoom(string payloadJson, Action<object> onResult, Action<string> onError) {
            var payload = ParseJson<MaxPeoplePayload>(payloadJson) ?? new MaxPeoplePayload();
            int maxPeople = payload.maxPeople > 0 ? payload.maxPeople : 4;
            yield return m_client.Lobby.CreateRoom(maxPeople);
            onResult?.Invoke(new RoomIdIpcResponse { roomId = m_client.Lobby.RoomId });
        }

        IEnumerator JoinRoom(string payloadJson, Action<object> onResult, Action<string> onError) {
            var payload = ParseJson<RoomIdPayload>(payloadJson);
            if (payload == null || payload.roomId < 0) {
                onError?.Invoke("join-room requires {\"roomId\":N}");
                yield break;
            }

            yield return m_client.Lobby.JoinRoom(payload.roomId);
            onResult?.Invoke(new RoomIdIpcResponse { roomId = m_client.Lobby.RoomId });
        }

        IEnumerator LeaveRoom(Action<object> onResult, Action<string> onError) {
            yield return LobbyScenario.Leave(m_client);
            onResult?.Invoke(new WorkerOkResponse());
        }

        IEnumerator SetReady(bool ready, Action<object> onResult, Action<string> onError) {
            yield return LobbyScenario.SetReady(m_client, ready);
            onResult?.Invoke(new WorkerOkResponse());
        }

        IEnumerator ShopInit(Action<object> onResult, Action<string> onError) {
            yield return m_client.Shop.Init();
            onResult?.Invoke(new WorkerOkResponse());
        }

        IEnumerator ShopBuyFirst(Action<object> onResult, Action<string> onError) {
            yield return m_client.Shop.AutoBuyFirst();
            onResult?.Invoke(new WorkerOkResponse());
        }

        IEnumerator MapInit(Action<object> onResult, Action<string> onError) {
            if (!m_client.Lobby.IsInRoom) {
                onError?.Invoke("Not in a room");
                yield break;
            }

            yield return m_client.Map.InitMap(m_client.Lobby.RoomId);
            onResult?.Invoke(new RoomIdIpcResponse { roomId = m_client.Lobby.RoomId });
        }

        IEnumerator MapSelect(string payloadJson, Action<object> onResult, Action<string> onError) {
            var payload = ParseJson<SelectIdPayload>(payloadJson);
            if (payload == null || payload.selectId < 0) {
                onError?.Invoke("map-select requires {\"selectId\":N}");
                yield break;
            }

            yield return m_client.Map.SelectRoute(payload.selectId);
            onResult?.Invoke(new SelectIdIpcResponse {
                selectId = payload.selectId,
                roomId = m_client.Lobby.RoomId
            });
        }

        IEnumerator MapSelectDefault(Action<object> onResult, Action<string> onError) {
            yield return m_client.Map.SelectDefaultRoute();
            onResult?.Invoke(new SelectIdIpcResponse {
                selectId = m_client.Map.SelectedRouteId,
                roomId = m_client.Lobby.RoomId
            });
        }

        IEnumerator WaitAllReady(string payloadJson, Action<object> onResult, Action<string> onError) {
            yield return m_client.Lobby.WaitForAllReady();
            onResult?.Invoke(new WorkerOkResponse());
        }

        IEnumerator WaitRoomPhase(string payloadJson, Action<object> onResult, Action<string> onError) {
            var payload = ParseJson<PhaseWaitPayload>(payloadJson) ?? new PhaseWaitPayload();
            int targetPhase = ResolveRoomPhase(payload.phase);
            float deadline = Time.realtimeSinceStartup + payload.timeoutSeconds;

            while (Time.realtimeSinceStartup < deadline) {
                GetStateStatusResponse status = null;
                yield return m_client.Lobby.GetStateStatus(value => status = value);
                if (status != null && status.roomPhase >= targetPhase) {
                    onResult?.Invoke(new PhaseReachedResponse {
                        phase = payload.phase,
                        roomPhase = status.roomPhase,
                        roomId = status.roomId
                    });
                    yield break;
                }

                yield return null;
            }

            onError?.Invoke("Timed out waiting for room phase: " + payload.phase);
        }

        IEnumerator WaitMapCommit(string payloadJson, Action<object> onResult, Action<string> onError) {
            yield return m_client.Map.WaitForMapCommit();
            onResult?.Invoke(new SelectIdIpcResponse {
                selectId = m_client.Map.SelectedRouteId,
                roomId = m_client.Lobby.RoomId
            });
        }

        IEnumerator BattleReady(Action<object> onResult, Action<string> onError) {
            yield return m_client.Battle.Connect();
            yield return m_client.Battle.PlayerReady();
            onResult?.Invoke(new WorkerOkResponse());
        }

        IEnumerator WaitBattleStart(Action<object> onResult, Action<string> onError) {
            yield return m_client.Battle.WaitForBattleStart(m_client.Lobby);
            onResult?.Invoke(new WorkerOkResponse());
        }

        IEnumerator BattleIdle(string payloadJson, Action<object> onResult, Action<string> onError) {
            var payload = ParseJson<BattleIdlePayload>(payloadJson) ?? new BattleIdlePayload();
            yield return m_client.Battle.IdleUntilEnd(payload.timeoutSeconds);
            onResult?.Invoke(new WorkerOkResponse());
        }

        IEnumerator BuildStatus(Action<object> onResult, Action<string> onError) {
            var snapshot = new WorkerStateSnapshot {
                clientId = m_clientId,
                source = "local",
                phase = InferLocalPhase()
            };

            if (PlayerData.IsInit()) {
                snapshot.loggedIn = true;
                snapshot.uid = PlayerData.SInstance.basicInfo.uid;
            }

            snapshot.inRoom = m_client.Lobby.IsInRoom;
            snapshot.roomId = m_client.Lobby.RoomId;

            if (PlayerData.IsInit() && m_client.Lobby.IsInRoom) {
                GetStateStatusResponse serverStatus = null;
                yield return m_client.Lobby.GetStateStatus(value => serverStatus = value);
                if (serverStatus != null) {
                    snapshot.source = "server";
                    snapshot.online = serverStatus.online;
                    snapshot.roomId = serverStatus.roomId;
                    snapshot.roomPhase = serverStatus.roomPhase;
                    snapshot.roomMemberCount = serverStatus.roomMemberCount;
                    snapshot.allLobbyReady = serverStatus.allLobbyReady;
                    snapshot.mapNodeId = serverStatus.mapNodeId;
                    snapshot.battleTick = serverStatus.battleTick;
                    snapshot.inRoom = serverStatus.roomId >= 0;
                    snapshot.phase = MapRoomPhase(serverStatus.roomPhase);
                }
            }

            onResult?.Invoke(snapshot);
        }

        static int ResolveRoomPhase(string phaseName) {
            if (string.IsNullOrEmpty(phaseName))
                return 1;

            switch (phaseName.Trim().ToLowerInvariant()) {
                case "lobby": return 0;
                case "shop": return 1;
                case "map": return 2;
                case "battle": return 3;
                case "end": return 4;
                default:
                    if (int.TryParse(phaseName, out int numeric))
                        return numeric;
                    return 1;
            }
        }

        static string InferLocalPhase() {
            return PlayerData.IsInit() ? "lobby" : "auth";
        }

        static string MapRoomPhase(int roomPhase) {
            switch (roomPhase) {
                case 0: return "lobby";
                case 1: return "shop";
                case 2: return "map";
                case 3: return "battle";
                case 4: return "end";
                default: return "unknown";
            }
        }

        static string Normalize(string action) {
            return string.IsNullOrEmpty(action) ? string.Empty : action.Trim().ToLowerInvariant();
        }

        static T ParseJson<T>(string payloadJson) where T : class {
            if (string.IsNullOrWhiteSpace(payloadJson))
                return null;

            try {
                return JsonUtility.FromJson<T>(payloadJson);
            } catch {
                return null;
            }
        }

        [Serializable]
        sealed class PingResponse {
            public bool ok;
            public int clientId;
        }

        [Serializable]
        sealed class ShutdownResponse {
            public bool ok;
            public bool shutdown;
        }

        [Serializable]
        sealed class PhaseReachedResponse {
            public string phase;
            public int roomPhase;
            public int roomId;
        }
    }
}
