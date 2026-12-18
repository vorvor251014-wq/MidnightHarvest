using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class AudioSettingsPanelTests
    {
        private GameObject _panelGo;
        private GameObject _managerGo;
        private AudioSettingsPanel _panel;
        private AudioManager _manager;

        [SetUp]
        public void SetUp()
        {
            AudioSettingsStore.ResetAll();
            PlayerPrefs.Save();
            _managerGo = new GameObject("TestAudioManager");
            _manager = _managerGo.AddComponent<AudioManager>();
            _panelGo = new GameObject("SettingsRoot");
            _panel = _panelGo.AddComponent<AudioSettingsPanel>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_panelGo != null) Object.DestroyImmediate(_panelGo);
            if (_managerGo != null) Object.DestroyImmediate(_managerGo);
            AudioSettingsStore.ResetAll();
            PlayerPrefs.Save();
        }

        private Slider RowSlider(int channel)
        {
            return _panel.transform.Find("SettingsPanel/Rows/" + AudioSettingsPanel.RowNames[channel] + "/Slider").GetComponent<Slider>();
        }

        private Text RowValue(int channel)
        {
            return _panel.transform.Find("SettingsPanel/Rows/" + AudioSettingsPanel.RowNames[channel] + "/ValueText").GetComponent<Text>();
        }

        [Test]
        public void Panel_BuildsFiveRows_WithDefaults_AndLabels()
        {
            Assert.IsFalse(_panel.IsOpen);
            Assert.IsFalse(_panelGo.transform.Find("SettingsPanel").gameObject.activeSelf);
            Assert.AreEqual("Audio Settings", _panel.transform.Find("SettingsPanel/SettingsTitleText").GetComponent<Text>().text);
            Assert.AreEqual("Reset to Defaults", _panel.transform.Find("SettingsPanel/ResetDefaultsButton/Label").GetComponent<Text>().text);
            Assert.AreEqual("Close", _panel.transform.Find("SettingsPanel/CloseButton/Label").GetComponent<Text>().text);

            float[] defaults = { AudioSettingsStore.DefaultMaster, AudioSettingsStore.DefaultMusic, AudioSettingsStore.DefaultAmbience, AudioSettingsStore.DefaultSfx, AudioSettingsStore.DefaultUi };
            string[] percents = { "80%", "60%", "50%", "80%", "70%" };
            for (int i = 0; i < 5; i++)
            {
                string row = "SettingsPanel/Rows/" + AudioSettingsPanel.RowNames[i];
                Assert.AreEqual(LobbyRules.VolumeLabels[i], _panel.transform.Find(row + "/Label").GetComponent<Text>().text);
                Assert.AreEqual(defaults[i], RowSlider(i).value, 0.0001f);
                Assert.AreEqual(percents[i], RowValue(i).text);
            }

            _panel.Open();
            Assert.IsTrue(_panel.IsOpen);
            Assert.IsTrue(_panelGo.transform.Find("SettingsPanel").gameObject.activeSelf);
            Assert.AreEqual(SfxId.UiClick, _manager.LastPlayedSfx);
        }

        [UnityTest]
        public IEnumerator SliderChange_WritesStore_RefreshesAudioManager_AndUpdatesLabel()
        {
            _panel.Open();
            yield return null;
            RowSlider(0).value = 0.25f; // Master
            Assert.AreEqual(0.25f, AudioSettingsStore.Master, 0.0001f);
            Assert.AreEqual(0.25f, _manager.MasterVolume, 0.0001f, "RefreshSettings pushes the new value to AudioManager.");
            Assert.AreEqual("25%", RowValue(0).text);

            RowSlider(1).value = 0.5f; // Music
            Assert.AreEqual(0.5f, AudioSettingsStore.Music, 0.0001f);
            Assert.AreEqual(0.5f, _manager.MusicVolume, 0.0001f);
            Assert.AreEqual("50%", RowValue(1).text);

            RowSlider(4).value = 0f; // UI
            Assert.AreEqual(0f, AudioSettingsStore.Ui, 0.0001f);
            Assert.AreEqual(0f, _manager.UiVolume, 0.0001f);
            Assert.AreEqual("0%", RowValue(4).text);

            _panel.ApplyChannel(-1, 0.5f);
            _panel.ApplyChannel(5, 0.5f);
            Assert.AreEqual(0f, AudioSettingsStore.Ui, 0.0001f, "Out-of-range channel is ignored.");
            Assert.AreEqual("50%", RowValue(1).text);
        }

        [Test]
        public void ResetToDefaults_SetsDefaultValues_KeepsKeys_AndPlaysConfirm()
        {
            for (int i = 0; i < 5; i++) LobbyRules.SetChannelVolume(i, 0.1f);
            _panel.Open();
            Assert.AreEqual(0.1f, _manager.MasterVolume, 0.0001f);

            Button reset = _panel.transform.Find("SettingsPanel/ResetDefaultsButton").GetComponent<Button>();
            reset.onClick.Invoke();

            Assert.AreEqual(AudioSettingsStore.DefaultMaster, AudioSettingsStore.Master, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultMusic, AudioSettingsStore.Music, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultAmbience, AudioSettingsStore.Ambience, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultSfx, AudioSettingsStore.Sfx, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultUi, AudioSettingsStore.Ui, 0.0001f);
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.MasterKey), "Reset to Defaults must not call AudioSettingsStore.ResetAll().");
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.MusicKey));
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.AmbienceKey));
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.SfxKey));
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.UiKey));
            Assert.AreEqual(AudioSettingsStore.DefaultMaster, _manager.MasterVolume, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultUi, _manager.UiVolume, 0.0001f);
            float[] defaults = { AudioSettingsStore.DefaultMaster, AudioSettingsStore.DefaultMusic, AudioSettingsStore.DefaultAmbience, AudioSettingsStore.DefaultSfx, AudioSettingsStore.DefaultUi };
            for (int i = 0; i < 5; i++) Assert.AreEqual(defaults[i], RowSlider(i).value, 0.0001f);
            Assert.AreEqual("80%", RowValue(0).text);
            Assert.AreEqual("70%", RowValue(4).text);
            Assert.AreEqual(SfxId.UiConfirm, _manager.LastPlayedSfx);
            Assert.IsTrue(_panel.IsOpen);
        }

        private static Vector2 ScreenPointAtLocalX(RectTransform rect, float normalizedX)
        {
            float x = rect.rect.xMin + rect.rect.width * normalizedX;
            Vector3 world = rect.TransformPoint(new Vector3(x, rect.rect.center.y, 0f));
            return RectTransformUtility.WorldToScreenPoint(null, world);
        }

        [UnityTest]
        public IEnumerator TrackClickAndDrag_SetsSliderValue_RefreshesAudioManager_AndUpdatesLabel()
        {
            _panel.Open();
            yield return null;
            Transform sliderTransform = _panel.transform.Find("SettingsPanel/Rows/MusicRow/Slider");
            Slider slider = sliderTransform.GetComponent<Slider>();
            Transform backgroundTransform = sliderTransform.Find("Background");
            Image background = backgroundTransform.GetComponent<Image>();
            Assert.IsTrue(background.raycastTarget, "Track background must receive pointer raycasts.");
            SliderTrackInput trackInput = backgroundTransform.GetComponent<SliderTrackInput>();
            Assert.IsNotNull(trackInput, "Track background needs SliderTrackInput for click/drag.");
            RectTransform rect = (RectTransform)sliderTransform;

            var down = new UnityEngine.EventSystems.PointerEventData(null)
            {
                position = ScreenPointAtLocalX(rect, 0.25f),
            };
            trackInput.OnPointerDown(down);
            Assert.AreEqual(0.25f, slider.value, 0.02f);
            Assert.AreEqual(0.25f, AudioSettingsStore.Music, 0.02f);
            Assert.AreEqual(AudioSettingsStore.Music, _manager.MusicVolume, 0.0001f, "Track click must call RefreshSettings.");
            Assert.AreEqual(LobbyRules.FormatVolumePercent(AudioSettingsStore.Music), RowValue(1).text);

            var drag = new UnityEngine.EventSystems.PointerEventData(null)
            {
                position = ScreenPointAtLocalX(rect, 1.4f),
            };
            trackInput.OnDrag(drag);
            Assert.AreEqual(1f, slider.value, 0.0001f, "Dragging past the right edge clamps to 1.");
            Assert.AreEqual(1f, AudioSettingsStore.Music, 0.0001f);
            Assert.AreEqual(1f, _manager.MusicVolume, 0.0001f);
            Assert.AreEqual("100%", RowValue(1).text);

            var left = new UnityEngine.EventSystems.PointerEventData(null)
            {
                position = ScreenPointAtLocalX(rect, -0.3f),
            };
            trackInput.OnPointerDown(left);
            Assert.AreEqual(0f, slider.value, 0.0001f, "Clicking left of the track clamps to 0.");
            Assert.AreEqual(0f, AudioSettingsStore.Music, 0.0001f);
            Assert.AreEqual(0f, _manager.MusicVolume, 0.0001f);
            Assert.AreEqual("0%", RowValue(1).text);
        }

        [UnityTest]
        public IEnumerator OpenClose_TogglesVisibility_PersistsPrefs_AndPlaysUiSounds()
        {
            _panel.Open();
            yield return null;
            RowSlider(3).value = 0.35f; // SFX
            Assert.AreEqual(0.35f, AudioSettingsStore.Sfx, 0.0001f);
            Assert.AreEqual(0.35f, _manager.SfxVolume, 0.0001f);
            Assert.AreEqual("35%", RowValue(3).text);

            Button close = _panel.transform.Find("SettingsPanel/CloseButton").GetComponent<Button>();
            close.onClick.Invoke();
            Assert.IsFalse(_panel.IsOpen);
            Assert.IsFalse(_panelGo.transform.Find("SettingsPanel").gameObject.activeSelf);
            Assert.AreEqual(SfxId.UiBack, _manager.LastPlayedSfx);
            Assert.AreEqual(0.35f, PlayerPrefs.GetFloat(AudioSettingsStore.SfxKey, -1f), 0.0001f, "Saved value stays after Close.");

            yield return new WaitForSecondsRealtime(0.1f);
            _panel.Open();
            Assert.IsTrue(_panel.IsOpen);
            Assert.AreEqual(0.35f, RowSlider(3).value, 0.0001f, "Re-opening shows the stored value.");
            Assert.AreEqual("Master", _panel.transform.Find("SettingsPanel/Rows/MasterRow/Label").GetComponent<Text>().text);
        }
    }
}
