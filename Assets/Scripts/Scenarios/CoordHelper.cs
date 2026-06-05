using System;
using System.Collections;
using System.IO;
using Automation.Util;
using UnityEngine;

namespace Harness.Scenarios {
    [Serializable]
    public class PlayerCoord {
        public string uid;
        public int slot;
    }

    [Serializable]
    public class RoomCoord {
        public int roomId;
    }

    [Serializable]
    public class MapSelectCoord {
        public int selectId;
    }

    [Serializable]
    public class GuestJoinedCoord {
        public int slot;
    }

    public static class CoordHelper {
        public static void WriteJson<T>(string coordDir, string fileName, T payload) {
            string path = Path.Combine(coordDir, fileName);
            File.WriteAllText(path, JsonUtility.ToJson(payload));
        }

        public static T ReadJson<T>(string coordDir, string fileName) where T : class {
            string path = Path.Combine(coordDir, fileName);
            if (!File.Exists(path))
                throw new AutomationException("Coord file missing: " + path);
            return JsonUtility.FromJson<T>(File.ReadAllText(path));
        }

        public static IEnumerator WaitForFile(string coordDir, string fileName, float timeoutSeconds) {
            string path = Path.Combine(coordDir, fileName);
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!File.Exists(path)) {
                if (Time.realtimeSinceStartup >= deadline)
                    throw new AutomationException("Timed out waiting for coord file: " + path);
                yield return null;
            }
        }
    }
}
