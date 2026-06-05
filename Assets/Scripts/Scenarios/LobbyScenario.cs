using System;
using System.Collections;
using Automation.Sessions;
using Automation.Util;
using Network.Messages;
using UnityEngine;

namespace Harness.Scenarios {
    public static class LobbyScenario {
        public static IEnumerator ListRooms(GameClientSession client) {
            System.Collections.Generic.List<RoomInfo> rooms = null;
            yield return client.Lobby.ListRooms(list => rooms = list);

            if (rooms == null || rooms.Count == 0) {
                Console.WriteLine("[Harness] rooms: (empty)");
                yield break;
            }

            for (var i = 0; i < rooms.Count; i++) {
                RoomInfo room = rooms[i];
                Console.WriteLine($"[Harness] roomId={room.roomId} max={room.maximumPeople}");
            }
        }

        public static IEnumerator CreateRoom(GameClientSession client, int maxPeople) {
            yield return client.Lobby.CreateRoom(maxPeople);
            Console.WriteLine("[Harness] roomId=" + client.Lobby.RoomId);
        }

        public static IEnumerator JoinRoom(GameClientSession client, int roomId) {
            if (roomId < 0)
                throw new AutomationException("--room-id is required for join-room");

            yield return client.Lobby.JoinRoom(roomId);
            Console.WriteLine("[Harness] joined roomId=" + client.Lobby.RoomId);
        }

        public static IEnumerator SetReady(GameClientSession client, bool ready) {
            if (!client.Lobby.IsInRoom)
                throw new AutomationException("Not in a room");

            yield return client.Lobby.SetReady(ready);
            yield return null;
            Console.WriteLine("[Harness] set ready=" + ready);
        }

        public static IEnumerator CreateAndReady(GameClientSession client, int maxPeople = 4) {
            yield return CreateRoom(client, maxPeople);
            yield return SetReady(client, true);
        }

        public static IEnumerator Leave(GameClientSession client) {
            if (!client.Lobby.IsInRoom)
                yield break;

            yield return client.Lobby.LeaveRoom();
            Console.WriteLine("[Harness] left room");
        }
    }
}
