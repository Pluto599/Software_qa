using System;
using System.Collections;
using Automation.Sessions;
using Automation.Util;
using UnityEngine;

namespace Harness.Scenarios {
    public static class RegisterLoginScenario {
        public static IEnumerator RegisterOnly(GameClientSession client) {
            string uid = null;
            yield return client.Auth.Register(value => {
                uid = value;
                Console.WriteLine(uid);
                Debug.Log("[Harness] register uid=" + uid);
            });
        }

        public static IEnumerator LoginOnly(GameClientSession client, string uid) {
            if (string.IsNullOrEmpty(uid))
                throw new AutomationException("--uid is required for login");

            yield return client.Auth.Login(uid);
            Console.WriteLine("[Harness] logged in uid=" + uid);
        }

        public static IEnumerator EnsureLoggedIn(GameClientSession client, string uid) {
            if (PlayerData.IsInit())
                yield break;

            if (!string.IsNullOrEmpty(uid)) {
                yield return client.Auth.Login(uid);
                yield break;
            }

            throw new AutomationException("Not logged in. Use --uid or run register/login first.");
        }

        public static IEnumerator LogoutSafely(GameClientSession client) {
            yield return client.LogoutSafely();
            Console.WriteLine("[Harness] logout complete");
        }
    }
}
