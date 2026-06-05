using System;

namespace Harness.Worker {
    [Serializable]
    public sealed class WorkerOkResponse {
        public bool ok = true;
    }

    [Serializable]
    public sealed class UidIpcResponse {
        public string uid;
    }

    [Serializable]
    public sealed class RoomIdIpcResponse {
        public int roomId;
    }

    [Serializable]
    public sealed class SelectIdIpcResponse {
        public int selectId;
        public int roomId;
    }

    [Serializable]
    public sealed class RoomListIpcResponse {
        public RoomListEntry[] rooms;
    }

    [Serializable]
    public sealed class RoomListEntry {
        public int roomId;
        public int maximumPeople;
    }

    [Serializable]
    public sealed class MaxPeoplePayload {
        public int maxPeople = 4;
    }

    [Serializable]
    public sealed class RoomIdPayload {
        public int roomId = -1;
    }

    [Serializable]
    public sealed class UidLoginPayload {
        public string uid;
    }

    [Serializable]
    public sealed class SelectIdPayload {
        public int selectId;
    }

    [Serializable]
    public sealed class PhaseWaitPayload {
        public string phase = "shop";
        public float timeoutSeconds = 60f;
    }

    [Serializable]
    public sealed class BattleIdlePayload {
        public float timeoutSeconds = 30f;
    }

    [Serializable]
    public sealed class TimeoutPayload {
        public float timeoutSeconds = 60f;
    }
}
