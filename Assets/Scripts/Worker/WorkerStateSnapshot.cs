using System;

namespace Harness.Worker {
    [Serializable]
    public sealed class WorkerStateSnapshot {
        public string uid;
        public bool loggedIn;
        public bool inRoom;
        public int roomId = -1;
        public string phase = "unknown";
        public string source = "local";
        public int clientId = -1;
        public int roomPhase = -1;
        public int roomMemberCount;
        public bool allLobbyReady;
        public int mapNodeId = -1;
        public int battleTick;
        public bool online;
    }
}
