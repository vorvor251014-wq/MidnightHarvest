using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class DayNightBellTests
    {
        private GameObject _go;
        private DayNightBell _bell;

        private void CreateBell()
        {
            _go = new GameObject("DayNightBell");
            _go.AddComponent<AudioListener>();
            _bell = _go.AddComponent<DayNightBell>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_go != null) UnityEngine.Object.Destroy(_go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayFor_NightTransition_PlaysAndReusesNightBell()
        {
            CreateBell();
            yield return null;
            Assert.AreEqual(0, _bell.PlayCount);
            _bell.PlayFor(new DayNightChange(DayNightPhase.Day, DayNightPhase.Night, 1));
            Assert.AreEqual(1, _bell.PlayCount);
            Assert.IsNotNull(_bell.LastClip);
            Assert.AreEqual(BellTone.NightBellDurationSeconds, _bell.LastClip.length, 0.01f);
            AudioClip first = _bell.LastClip;
            _bell.PlayFor(new DayNightChange(DayNightPhase.Day, DayNightPhase.Night, 2));
            Assert.AreEqual(2, _bell.PlayCount);
            Assert.AreSame(first, _bell.LastClip, "Night bell clip must be generated once and reused.");
            Assert.IsNotNull(_go.GetComponent<AudioSource>(), "Bell must create its own AudioSource.");
        }

        [UnityTest]
        public IEnumerator PlayFor_DawnTransition_PlaysDawnChime()
        {
            CreateBell();
            yield return null;
            _bell.PlayFor(new DayNightChange(DayNightPhase.Night, DayNightPhase.Day, 2));
            Assert.AreEqual(1, _bell.PlayCount);
            Assert.IsNotNull(_bell.LastClip);
            Assert.AreEqual(BellTone.DawnChimeDurationSeconds, _bell.LastClip.length, 0.01f);
        }

        [UnityTest]
        public IEnumerator Unbind_IsSafeWhenNeverBound()
        {
            CreateBell();
            yield return null;
            Assert.DoesNotThrow(() => _bell.Unbind());
            Assert.DoesNotThrow(() => _bell.Bind(null));
            Assert.DoesNotThrow(() => _bell.Unbind());
            Assert.AreEqual(0, _bell.PlayCount);
        }
    }
}
