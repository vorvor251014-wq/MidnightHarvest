using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// The acceptance-only QA driver must be completely inert in normal play: with MH_ACCEPTANCE
    /// unset nothing is created, no command file is read, and no state is exposed. Only when
    /// MH_ACCEPTANCE=1 is set before launch does EnsureForEnvironment create the driver.
    /// </summary>
    public class AcceptanceDriverTests
    {
        [TearDown]
        public void Cleanup()
        {
            Environment.SetEnvironmentVariable(AcceptanceDriver.EnvEnable, null);
            foreach (AcceptanceDriver driver in UnityEngine.Object.FindObjectsByType<AcceptanceDriver>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator WithoutEnvVar_DriverIsInert_NoObjectCreated()
        {
            Environment.SetEnvironmentVariable(AcceptanceDriver.EnvEnable, null);
            Assert.IsFalse(AcceptanceDriver.IsEnabledByEnvironment(), "Feature flag off by default.");
            Assert.IsNull(AcceptanceDriver.EnsureForEnvironment(), "EnsureForEnvironment creates nothing without MH_ACCEPTANCE=1.");
            yield return null;
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<AcceptanceDriver>(FindObjectsInactive.Include), "No AcceptanceDriver exists in normal play.");
        }

        [UnityTest]
        public IEnumerator WithEnvVarOne_DriverBoots_AndRespondsToPing()
        {
            Environment.SetEnvironmentVariable(AcceptanceDriver.EnvEnable, "1");
            try
            {
                Assert.IsTrue(AcceptanceDriver.IsEnabledByEnvironment());
                AcceptanceDriver driver = AcceptanceDriver.EnsureForEnvironment();
                Assert.IsNotNull(driver, "With MH_ACCEPTANCE=1 the driver is created on demand.");
                yield return null;
                Assert.AreEqual("pong", driver.ExecuteCommand("ping").Trim());
                Assert.AreEqual("UNKNOWN nope", driver.ExecuteCommand("nope").Trim());
                Assert.AreEqual("{\"error\":\"NO_PLAYER\"}", driver.ExecuteCommand("state").Trim(), "State safely reports NO_PLAYER outside a spawned player.");
                Assert.AreEqual("NO_PLAYER", driver.ExecuteCommand("teleport 1 2").Trim(), "Teleport safely reports NO_PLAYER outside a spawned player.");
                Assert.IsTrue(driver.ExecuteCommand("clear-monsters").Trim().StartsWith("CLEARED"), "clear-monsters is handled only by the acceptance driver.");
                Assert.IsTrue(driver.ExecuteCommand("heal").Trim().StartsWith("HEALED"), "heal is handled only by the acceptance driver.");
                Assert.IsTrue(driver.ExecuteCommand("revive").Trim().StartsWith("HEALED"), "revive alias.");
                Assert.AreEqual("NOT_SERVER", driver.ExecuteCommand("server-teleport client 1 0.03 2 0").Trim(), "server-teleport safely reports NOT_SERVER outside a hosted session.");
                Assert.AreEqual("USAGE server-teleport <playerId|host|client|0|1> x y z [yaw]", driver.ExecuteCommand("server-teleport client 1 2").Trim());
            }
            finally
            {
                Environment.SetEnvironmentVariable(AcceptanceDriver.EnvEnable, null);
                foreach (AcceptanceDriver driver in UnityEngine.Object.FindObjectsByType<AcceptanceDriver>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
                }
            }
        }
    }
}
