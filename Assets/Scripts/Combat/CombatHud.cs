using UnityEngine;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>
    /// Minimal combat HUD built in code with legacy uGUI (Plan 7): player HP plus one state line
    /// (downed notice / carrying hint / looked-at monster HP) in a panel under DungeonPanel.
    /// Hidden until bound to the local player's PlayerCombat.
    /// </summary>
    public sealed class CombatHud : MonoBehaviour
    {
        public const string CanvasName = "CombatCanvas";
        public const string PanelName = "CombatPanel";
        public const string HpTextName = "HpText";
        public const string StateTextName = "StateText";

        private Font _font;
        private Canvas _canvas;
        private Text _hpText;
        private Text _stateText;
        private Image _hpFill;
        private PlayerCombat _combat;

        public PlayerCombat BoundCombat => _combat;

        public bool IsBound => _combat != null;

        public string HpText => _hpText != null ? _hpText.text : string.Empty;

        public string StateText => _stateText != null ? _stateText.text : string.Empty;

        public static string FormatHp(float hp, float maxHp)
        {
            return CombatRules.FormatHpLine(hp, maxHp);
        }

        public static string FormatMonsterTarget(string displayName, int level, float hp, float maxHp)
        {
            return MonsterRules.FormatMonsterHpLine(displayName, level, hp, maxHp);
        }

        private void Awake()
        {
            BuildUi();
            SetTexts(string.Empty, string.Empty);
            SetVisible(false);
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Bind(PlayerCombat combat)
        {
            _combat = combat;
            if (_combat == null)
            {
                Unbind();
                return;
            }

            SetVisible(true);
            Refresh();
        }

        public void Unbind()
        {
            _combat = null;
            SetTexts(string.Empty, string.Empty);
            SetVisible(false);
        }

        private void Update()
        {
            if (_combat == null)
            {
                return;
            }

            if (!_combat.IsSpawned)
            {
                Unbind();
                return;
            }

            Refresh();
        }

        private void Refresh()
        {
            if (_combat == null || _hpText == null)
            {
                return;
            }

            _hpText.text = FormatHp(_combat.Hp, _combat.MaxHp);
            _stateText.text = BuildStateText();
            if (_hpFill != null)
            {
                _hpFill.fillAmount = _combat.MaxHp > 0.0001f ? Mathf.Clamp01(_combat.Hp / _combat.MaxHp) : 0f;
            }
        }

        private string BuildStateText()
        {
            if (_combat.IsDownedLocal)
            {
                return CombatRules.DownedText;
            }

            if (_combat.IsCarryingBodyLocal)
            {
                DungeonManager manager = _combat.BoundDungeon;
                int number = manager != null ? manager.GetPlayerNumber(_combat.CarriedBodyClientIdLocal) : 0;
                return CombatRules.CarryHintText(number);
            }

            MonsterAgent target = FindLookTarget();
            if (target != null)
            {
                MonsterDefinition def = MonsterDatabase.Find(target.Kind);
                string name = def != null ? def.DisplayName : target.Kind.ToString();
                return FormatMonsterTarget(name, target.Level, target.Hp, target.MaxHp);
            }

            return string.Empty;
        }

        private MonsterAgent FindLookTarget()
        {
            Transform cam = _combat.CameraTransform;
            Vector3 camPos = cam.position;
            Vector3 camFwd = cam.forward;
            Vector3 fwdFlat = new Vector3(camFwd.x, 0f, camFwd.z);
            if (fwdFlat.sqrMagnitude < 0.0001f)
            {
                return null;
            }

            fwdFlat.Normalize();
            float cosHalf = Mathf.Cos(CombatRules.TargetLookConeDegrees * Mathf.Deg2Rad);
            DungeonManager manager = _combat.BoundDungeon;
            int localFloor = manager != null ? manager.LocalFloor : 0;
            MonsterAgent best = null;
            float bestDist = CombatRules.TargetLookRange;
            foreach (MonsterAgent monster in FindObjectsByType<MonsterAgent>(FindObjectsSortMode.None))
            {
                if (monster == null || !monster.IsAlive)
                {
                    continue;
                }

                if (localFloor != 0 && monster.Floor != localFloor)
                {
                    continue;
                }

                // Look cone is evaluated on the ground plane so pitch (aiming down at a close
                // monster) never hides its HP line.
                Vector3 to = monster.transform.position - camPos;
                Vector3 toFlat = new Vector3(to.x, 0f, to.z);
                float dist = toFlat.magnitude;
                if (dist <= 0.0001f || dist > CombatRules.TargetLookRange)
                {
                    continue;
                }

                if (Vector3.Dot(toFlat / dist, fwdFlat) < cosHalf)
                {
                    continue;
                }

                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = monster;
                }
            }

            return best;
        }

        private void SetTexts(string hp, string state)
        {
            if (_hpText != null) _hpText.text = hp ?? string.Empty;
            if (_stateText != null) _stateText.text = state ?? string.Empty;
        }

        private void SetVisible(bool visible)
        {
            if (_canvas != null)
            {
                _canvas.enabled = visible;
            }
        }

        private void BuildUi()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject(CanvasName, typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = PlayerHud.ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Owner HUD v3: the red HP bar is the bottom row of the compact 190x12 bar stack drawn
            // inside PlayerHud's visible panel_wood BarsFrame (frame spans local y 2..64 of the
            // bottom-centre 440x144 panel; HP row sits at local y=44, top edge 110 px above the
            // screen bottom). CombatPanel is a transparent carrier at the same bottom-centre anchor.
            var panelGo = new GameObject(PanelName, typeof(RectTransform));
            panelGo.transform.SetParent(canvasGo.transform, false);
            RectTransform panelRect = (RectTransform)panelGo.transform;
            panelRect.anchorMin = new Vector2(0.5f, 0f);
            panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            // Carrier top edge = 82 + 44 = 126 px above the bottom; HP top edge = 126 - 16 = 110.
            panelRect.anchoredPosition = new Vector2(0f, 82f);
            panelRect.sizeDelta = new Vector2(440f, 44f);
            Image panelImage = panelGo.AddComponent<Image>();
            panelImage.color = new Color(0f, 0f, 0f, 0.55f);

            UiTheme.AddIcon(panelGo.transform, "HpIcon", "icon_hp", 101f, 14f, 16f);
            _hpFill = UiTheme.AddBar(panelGo.transform, "HpBar", PlayerHud.CompactBarX, 16f, PlayerHud.CompactBarWidth, PlayerHud.CompactBarHeight, UiTheme.HpTint);

            _hpText = CreateText(HpTextName, panelGo.transform, 10);
            SetTopLeft((RectTransform)_hpText.transform, PlayerHud.CompactBarX, 16f, PlayerHud.CompactBarWidth, PlayerHud.CompactBarHeight);
            _hpText.fontStyle = FontStyle.Bold;
            _hpText.alignment = TextAnchor.MiddleCenter;

            _hpText.color = Color.white;

            // State line (downed / carrying / looked-at monster HP) sits just above the cluster.
            UiTheme.AddIcon(panelGo.transform, "StateIcon", "icon_special", 96f, -36f, 16f);
            _stateText = CreateText(StateTextName, panelGo.transform, 13);
            RectTransform stateRect = (RectTransform)_stateText.transform;
            stateRect.anchorMin = new Vector2(0.5f, 0f);
            stateRect.anchorMax = new Vector2(0.5f, 0f);
            stateRect.pivot = new Vector2(0.5f, 0f);
            stateRect.anchoredPosition = new Vector2(0f, 78f);
            stateRect.sizeDelta = new Vector2(440f, 20f);
            _stateText.alignment = TextAnchor.MiddleCenter;

            UiTheme.Restyle(canvasGo.transform);
            // The wood frame is PlayerPanel; keep CombatPanel as an invisible carrier so the HP
            // bar blends into the same bottom-centre stack (sprite token stays assigned).
            panelImage.color = new Color(1f, 1f, 1f, 0f);
        }

        private Text CreateText(string name, Transform parent, int fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Text text = go.AddComponent<Text>();
            text.font = _font;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Normal;
            text.text = string.Empty;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void SetTopRight(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
