using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class AudioSceneTests
    {
        private const ushort TestPort = 47861;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private static IEnumerator LoadCoopScene()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        private static IEnumerator StopHost(NetworkSession session, NetworkManager nm)
        {
            session.Leave();
            float deadline = Time.realtimeSinceStartup + 5f;
            while (nm.IsListening && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_HasAudioWiring_WithoutHost()
        {
            yield return LoadCoopScene();

            AudioManager manager = UnityEngine.Object.FindFirstObjectByType<AudioManager>();
            AudioDirector director = UnityEngine.Object.FindFirstObjectByType<AudioDirector>();
            AudioBootstrap bootstrap = UnityEngine.Object.FindFirstObjectByType<AudioBootstrap>();
            Assert.IsNotNull(manager, "AudioManager missing from Coop_Test.");
            Assert.IsNotNull(director, "AudioDirector missing from Coop_Test.");
            Assert.IsNotNull(bootstrap, "AudioBootstrap missing from Coop_Test.");
            Assert.AreSame(manager, bootstrap.Manager);
            Assert.AreSame(director, bootstrap.Director);
            Assert.IsTrue(manager.HasMixer, "Scene AudioManager must be wired to Resources/Audio/AudioMixer.mixer.");
            Assert.IsNotNull(manager.MixerGroupFor(SfxGroup.Sfx), "Mixer must expose the SFX bus group.");
            Assert.IsNotNull(manager.MixerGroupFor(SfxGroup.Ambience), "Mixer must expose the Ambience bus group.");
            Assert.IsNull(director.BoundCycle, "Director must stay unbound before a host starts.");
            Assert.IsNull(director.BoundFarm, "Director must stay unbound before a host starts.");
            Assert.IsFalse(director.IsAmbienceActive, "No ambience may play before the cycle exists.");
            Assert.IsNull(AudioNet.Instance, "AudioNet must not exist before a host starts.");
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_BindsDirector_SpawnsAudioNet_AdoptsSilently_ThenCleansUp()
        {
            yield return LoadCoopScene();

            AudioDirector director = UnityEngine.Object.FindFirstObjectByType<AudioDirector>();
            AudioBootstrap bootstrap = UnityEngine.Object.FindFirstObjectByType<AudioBootstrap>();
            Assert.IsNotNull(director);
            Assert.IsNotNull(bootstrap);
            NetworkManager nm = bootstrap.GetComponent<NetworkManager>();
            Assert.IsNotNull(nm);
            NetworkSession session = nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(session);

            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));
            yield return WaitUntil(() => bootstrap.ActiveCycle != null && bootstrap.ActiveCycle.IsSpawned, 5f);
            yield return WaitUntil(() => bootstrap.ActiveFarm != null && bootstrap.ActiveFarm.IsSpawned, 5f);
            yield return WaitUntil(() => bootstrap.ActiveAudioNet != null && bootstrap.ActiveAudioNet.IsSpawned, 5f);
            yield return WaitUntil(() => bootstrap.ActiveDungeon != null && bootstrap.ActiveDungeon.IsSpawned, 5f);
            yield return WaitUntil(() => director.BoundCycle == bootstrap.ActiveCycle && director.BoundFarm == bootstrap.ActiveFarm, 5f);
            yield return WaitUntil(() => director.BoundDungeon == bootstrap.ActiveDungeon, 5f);
            yield return null;

            Assert.AreSame(bootstrap.ActiveAudioNet, AudioNet.Instance, "Spawned AudioNet must register itself as the instance.");
            Assert.AreEqual(DayNightPhase.Day, director.AmbiencePhase);
            Assert.IsTrue(director.IsAmbienceActive == false, "Ambience loops are disabled by design (no background sound).");
            Assert.IsNull(director.ActiveAmbienceClip, "No ambience bed clip should be playing.");
            Assert.AreEqual(0, director.SfxRequestCount, "Initial bind must be silent (no bell/one-shot backlog).");
            Assert.IsFalse(director.InDungeon, "A fresh host starts outside the dungeon.");
            Assert.AreEqual("Day", director.ActiveSnapshotName);

            // AudioBootstrap must lazily attach the local-only denied feedback next to the local FarmInteractor.
            yield return WaitUntil(() => UnityEngine.Object.FindFirstObjectByType<FarmDeniedAudio>() != null, 5f);
            FarmDeniedAudio deniedAudio = UnityEngine.Object.FindFirstObjectByType<FarmDeniedAudio>();
            Assert.IsNotNull(deniedAudio.Interactor, "FarmDeniedAudio must reference the local FarmInteractor.");
            Assert.IsTrue(deniedAudio.Interactor.enabled, "Only the local player's FarmInteractor is active.");

            // Server-side AudioNet broadcast reaches the host client immediately.
            Assert.IsTrue(AudioNet.PlayServer(SfxId.FarmHarvest, new Vector3(1f, 0f, 1f), true));
            yield return null;
            Assert.AreEqual(1, bootstrap.ActiveAudioNet.ReceivedCount);
            Assert.AreEqual(SfxId.FarmHarvest, bootstrap.ActiveAudioNet.LastReceived);

            yield return StopHost(session, nm);
            Assert.IsNull(bootstrap.ActiveCycle);
            Assert.IsNull(bootstrap.ActiveFarm);
            Assert.IsNull(bootstrap.ActiveDungeon);
            yield return null;
            Assert.IsNull(director.BoundCycle, "Director must unbind after leaving.");
            Assert.IsNull(director.BoundFarm, "Director must unbind after leaving.");
            Assert.IsNull(director.BoundDungeon, "Director must unbind the dungeon after leaving.");
            Assert.IsFalse(director.IsAmbienceActive, "Ambience must stop after leaving.");
            Assert.IsNull(AudioNet.Instance, "AudioNet must deregister after leaving.");
        }
    }
}
