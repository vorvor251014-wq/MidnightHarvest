using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class DayNightAtmosphereTests
    {
        private GameObject _go;
        private DayNightAtmosphere _atmosphere;
        private GameObject _lightGoA;
        private GameObject _lightGoB;
        private Color _savedAmbient;
        private Color _savedFogColor;
        private float _savedFogDensity;

        [SetUp]
        public void SetUp()
        {
            _savedAmbient = RenderSettings.ambientLight;
            _savedFogColor = RenderSettings.fogColor;
            _savedFogDensity = RenderSettings.fogDensity;
            RenderSettings.ambientLight = new Color(0.2f, 0.2f, 0.2f);
            RenderSettings.fogColor = new Color(0.1f, 0.1f, 0.1f);
            RenderSettings.fogDensity = 0.05f;

            _lightGoA = new GameObject("LightA");
            _lightGoB = new GameObject("LightB");
            Light lightA = _lightGoA.AddComponent<Light>();
            Light lightB = _lightGoB.AddComponent<Light>();
            lightA.intensity = 10f;
            lightB.intensity = 4f;

            _go = new GameObject("DayNightAtmosphere");
            _atmosphere = _go.AddComponent<DayNightAtmosphere>();
            _atmosphere.Configure(new[] { lightA, lightB }, 0.2f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_atmosphere != null) _atmosphere.RestoreBaseline();
            if (_go != null) UnityEngine.Object.Destroy(_go);
            if (_lightGoA != null) UnityEngine.Object.Destroy(_lightGoA);
            if (_lightGoB != null) UnityEngine.Object.Destroy(_lightGoB);
            RenderSettings.ambientLight = _savedAmbient;
            RenderSettings.fogColor = _savedFogColor;
            RenderSettings.fogDensity = _savedFogDensity;
            yield return null;
        }

        [Test]
        public void StateFor_ReturnsWarmDayAndDarkNightPresets()
        {
            DayNightAtmosphere.AtmosphereState day = DayNightAtmosphere.StateFor(DayNightPhase.Day);
            Assert.AreEqual(new Color(0.42f, 0.36f, 0.28f), day.Ambient);
            Assert.AreEqual(new Color(0.32f, 0.27f, 0.20f), day.FogColor);
            Assert.AreEqual(0.008f, day.FogDensity, 0.0001f);
            Assert.AreEqual(1.25f, day.LightIntensityScale, 0.0001f);

            DayNightAtmosphere.AtmosphereState night = DayNightAtmosphere.StateFor(DayNightPhase.Night);
            Assert.AreEqual(new Color(0.10f, 0.105f, 0.14f), night.Ambient);
            Assert.AreEqual(new Color(0.015f, 0.017f, 0.025f), night.FogColor);
            Assert.AreEqual(0.015f, night.FogDensity, 0.0001f);
            Assert.AreEqual(0.65f, night.LightIntensityScale, 0.0001f);
        }

        [Test]
        public void Lerp_BlendsAllFields_AndClamps()
        {
            var night = DayNightAtmosphere.StateFor(DayNightPhase.Night);
            var day = DayNightAtmosphere.StateFor(DayNightPhase.Day);
            var mid = DayNightAtmosphere.Lerp(night, day, 0.5f);
            Assert.AreEqual((0.10f + 0.42f) * 0.5f, mid.Ambient.r, 0.0001f);
            Assert.AreEqual((0.105f + 0.36f) * 0.5f, mid.Ambient.g, 0.0001f);
            Assert.AreEqual((0.14f + 0.28f) * 0.5f, mid.Ambient.b, 0.0001f);
            Assert.AreEqual((0.015f + 0.32f) * 0.5f, mid.FogColor.r, 0.0001f);
            Assert.AreEqual((0.015f + 0.008f) * 0.5f, mid.FogDensity, 0.0001f);
            Assert.AreEqual((0.65f + 1.25f) * 0.5f, mid.LightIntensityScale, 0.0001f);

            var below = DayNightAtmosphere.Lerp(night, day, -1f);
            Assert.AreEqual(night.FogDensity, below.FogDensity, 0.0001f);
            Assert.AreEqual(night.Ambient.r, below.Ambient.r, 0.0001f);
            var above = DayNightAtmosphere.Lerp(night, day, 2f);
            Assert.AreEqual(day.FogDensity, above.FogDensity, 0.0001f);
            Assert.AreEqual(day.LightIntensityScale, above.LightIntensityScale, 0.0001f);
        }

        [Test]
        public void SnapTo_AppliesAmbientFogAndLightScales()
        {
            Light lightA = _lightGoA.GetComponent<Light>();
            Light lightB = _lightGoB.GetComponent<Light>();

            _atmosphere.SnapTo(DayNightPhase.Day);
            Assert.AreEqual(1f, _atmosphere.Blend, 0.0001f);
            DayNightAtmosphere.AtmosphereState day = DayNightAtmosphere.StateFor(DayNightPhase.Day);
            Assert.AreEqual(day.Ambient.r, _atmosphere.AppliedState.Ambient.r, 0.0001f);
            Assert.AreEqual(day.FogDensity, _atmosphere.AppliedState.FogDensity, 0.0001f);
            Assert.AreEqual(day.Ambient.r, RenderSettings.ambientLight.r, 0.01f);
            Assert.AreEqual(day.FogDensity, RenderSettings.fogDensity, 0.0001f);
            Assert.AreEqual(10f * 1.25f, lightA.intensity, 0.001f);
            Assert.AreEqual(4f * 1.25f, lightB.intensity, 0.001f);

            _atmosphere.SnapTo(DayNightPhase.Night);
            Assert.AreEqual(0f, _atmosphere.Blend, 0.0001f);
            DayNightAtmosphere.AtmosphereState night = DayNightAtmosphere.StateFor(DayNightPhase.Night);
            Assert.AreEqual(night.Ambient.r, _atmosphere.AppliedState.Ambient.r, 0.0001f);
            Assert.AreEqual(night.Ambient.r, RenderSettings.ambientLight.r, 0.01f);
            Assert.AreEqual(night.FogDensity, RenderSettings.fogDensity, 0.0001f);
            Assert.AreEqual(10f * 0.65f, lightA.intensity, 0.001f);
            Assert.AreEqual(4f * 0.65f, lightB.intensity, 0.001f);
        }

        [UnityTest]
        public IEnumerator SetTarget_BlendsOverTime_AndRestoreBaselineRestoresScene()
        {
            Light lightA = _lightGoA.GetComponent<Light>();
            _atmosphere.SnapTo(DayNightPhase.Night);
            _atmosphere.SetTarget(DayNightPhase.Day);
            Assert.Less(_atmosphere.Blend, 0.5f, "Transition must not jump instantly when TransitionSeconds > 0.");
            float deadline = Time.realtimeSinceStartup + 3f;
            while (_atmosphere.Blend < 1f && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(1f, _atmosphere.Blend, 0.0001f);
            Assert.AreEqual(10f * 1.25f, lightA.intensity, 0.001f);
            Assert.AreEqual(0.42f, RenderSettings.ambientLight.r, 0.01f);

            _atmosphere.RestoreBaseline();
            Assert.AreEqual(0.2f, RenderSettings.ambientLight.r, 0.01f);
            Assert.AreEqual(0.05f, RenderSettings.fogDensity, 0.0001f);
            Assert.AreEqual(10f, lightA.intensity, 0.001f);
            Assert.AreEqual(4f, _lightGoB.GetComponent<Light>().intensity, 0.001f);
        }
    }
}
