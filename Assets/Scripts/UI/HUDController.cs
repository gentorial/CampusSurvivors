using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 局内 HUD：血条（含反色数值与自燃/涅槃状态）、护盾条、时间、击杀数、波次进度与经验条。
    /// 仅订阅 GameEvents，不直接持有玩家引用。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HUDController : MonoBehaviour
    {
        private Text hpText;
        private Text hpTextInvert;
        private Text levelText;
        private Text timeText;
        private Text killText;
        private Text statusText;
        private Text shieldText;
        private Image shieldFill;
        private GameObject shieldBarRoot;

        private Image hpFill;
        private RectTransform hpFillMask;
        private Image xpFill;

        // ════════════════════════════════════════════════════
        //  构建
        // ════════════════════════════════════════════════════

        public static HUDController Create(Transform parent)
        {
            var go = new GameObject("[HUD]");
            go.transform.SetParent(parent, false);

            var hud = go.AddComponent<HUDController>();
            hud.BuildUI();
            return hud;
        }

        private void BuildUI()
        {
            var root = UiFlatKit.CreateOverlayCanvas(transform, "Canvas", 0);

            // ── 左上：血条（数值居中嵌在血条内，按填充边界做深浅反色）──
            BuildHpBar(root);

            // ── 血条下方：护盾条（没点霜甲时整条隐藏）──
            shieldText = UiFlatKit.CreateAnchoredText(
                root, "ShieldText", "", 28, new Color(0.62f, 0.88f, 1f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0.55f, 1f),
                new Vector2(40f, -172f), new Vector2(0f, -146f));

            shieldFill = CreateBar(root, "ShieldBar", new Color(0.45f, 0.82f, 1f),
                new Vector2(0f, 1f), new Vector2(0.55f, 1f),
                new Vector2(40f, -200f), new Vector2(-40f, -178f));

            shieldBarRoot = shieldFill != null && shieldFill.transform.parent != null && shieldFill.transform.parent.parent != null
                ? shieldFill.transform.parent.parent.gameObject
                : (shieldFill != null ? shieldFill.transform.parent.gameObject : null);

            // ── 右上：计时 + 击杀 ──
            timeText = UiFlatKit.CreateAnchoredText(
                root, "TimeText", "00:00", 40, Color.white, TextAnchor.MiddleRight,
                new Vector2(0.55f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -100f), new Vector2(-40f, -48f));

            killText = UiFlatKit.CreateAnchoredText(
                root, "KillText", "击杀 0", 34, new Color(1f, 0.9f, 0.6f), TextAnchor.MiddleRight,
                new Vector2(0.55f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -140f), new Vector2(-40f, -96f));

            // ── 顶部正中：波次 / BOSS 状态 ──
            statusText = UiFlatKit.CreateAnchoredText(
                root, "StatusText", "", 32, new Color(1f, 0.62f, 0.62f, 0.95f), TextAnchor.MiddleCenter,
                new Vector2(0.20f, 1f), new Vector2(0.80f, 1f),
                new Vector2(0f, -46f), new Vector2(0f, -8f));

            // ── 底部：经验条 ──
            xpFill = CreateBar(root, "XpBar", new Color(1f, 0.85f, 0.30f),
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(40f, 40f), new Vector2(-40f, 66f));

            levelText = UiFlatKit.CreateAnchoredText(
                root, "LevelText", "Lv.1", 34, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 72f), new Vector2(0f, 120f));
        }

        private void BuildHpBar(Transform parent)
        {
            var barColor = new Color(0.90f, 0.28f, 0.30f, 1f);
            var darkColor = new Color(0.05f, 0.07f, 0.13f, 1f);
            var trackColor = new Color(0.05f, 0.07f, 0.13f, 0.96f);

            var bg = CreateImage(parent, "HpBarBg", new Color(0.05f, 0.07f, 0.13f, 0.88f),
                new Vector2(0f, 1f), new Vector2(0.55f, 1f),
                new Vector2(40f, -140f), new Vector2(-40f, -102f), false);

            CreateImage(bg.transform, "HpBarEdge", new Color(0.45f, 0.62f, 0.85f, 0.55f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);

            var inner = CreateImage(bg.transform, "HpBarInner", trackColor,
                Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f), false);

            hpText = UiFlatKit.CreateAnchoredText(
                inner.transform, "HpText", "100 / 100", 26, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var maskGo = new GameObject("HpBarMask", typeof(RectTransform));
            maskGo.transform.SetParent(inner.transform, false);
            maskGo.AddComponent<RectMask2D>();

            hpFillMask = maskGo.GetComponent<RectTransform>();
            UiFlatKit.Stretch(hpFillMask);
            hpFillMask.pivot = new Vector2(0f, 0.5f);

            hpFill = CreateImage(hpFillMask, "HpBarFill", barColor,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);

            CreateImage(hpFillMask, "HpBarGloss", new Color(1f, 1f, 1f, 0.18f),
                new Vector2(0f, 0.55f), Vector2.one, Vector2.zero, Vector2.zero, false);

            hpTextInvert = UiFlatKit.CreateAnchoredText(
                hpFillMask, "HpTextInvert", "100 / 100", 26, darkColor, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            hpTextInvert.rectTransform.pivot = new Vector2(0f, 0.5f);
        }

        private static Image CreateBar(
            Transform parent, string name, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var bg = CreateImage(parent, name + "Bg", new Color(0.05f, 0.07f, 0.13f, 0.88f),
                anchorMin, anchorMax, offsetMin, offsetMax, false);

            CreateImage(bg.transform, name + "Edge", new Color(0.45f, 0.62f, 0.85f, 0.55f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);

            var inner = CreateImage(bg.transform, name + "Inner", UiFlatKit.ClearFill,
                Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f), false);

            var fill = CreateImage(inner.transform, name + "Fill", color,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);

            CreateImage(fill.transform, name + "Gloss", new Color(1f, 1f, 1f, 0.18f),
                new Vector2(0f, 0.55f), Vector2.one, Vector2.zero, Vector2.zero, false);

            return fill;
        }

        private static Image CreateImage(
            Transform parent, string name, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, bool filled)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();
            img.color = color;
            img.sprite = SpriteFactory.Square;
            img.type = Image.Type.Simple;
            img.raycastTarget = false;

            if (filled)
            {
                img.type = Image.Type.Filled;
                img.fillMethod = Image.FillMethod.Horizontal;
                img.fillOrigin = (int)Image.OriginHorizontal.Left;
                img.fillAmount = 1f;
            }

            UiFlatKit.SetAnchoredRect(img.rectTransform, anchorMin, anchorMax, offsetMin, offsetMax);
            return img;
        }

        // ════════════════════════════════════════════════════
        //  事件订阅与回调
        // ════════════════════════════════════════════════════

        private void OnEnable()
        {
            GameEvents.HealthChanged += OnHealthChanged;
            GameEvents.ShieldChanged += OnShieldChanged;
            GameEvents.ExperienceChanged += OnExperienceChanged;
            GameEvents.LevelUp += OnLevelUp;
            GameEvents.KillCountChanged += OnKillCountChanged;
            GameEvents.ElapsedTimeChanged += OnElapsedTimeChanged;
            GameEvents.RunStatusChanged += OnRunStatusChanged;
        }

        private void OnDisable()
        {
            GameEvents.HealthChanged -= OnHealthChanged;
            GameEvents.ShieldChanged -= OnShieldChanged;
            GameEvents.ExperienceChanged -= OnExperienceChanged;
            GameEvents.LevelUp -= OnLevelUp;
            GameEvents.KillCountChanged -= OnKillCountChanged;
            GameEvents.ElapsedTimeChanged -= OnElapsedTimeChanged;
            GameEvents.RunStatusChanged -= OnRunStatusChanged;
        }

        private void Start()
        {
            var p = PlayerController.Instance;
            if (p != null) p.BroadcastAll();
            else SetHpDisplay("-", 0f);
        }

        private void OnHealthChanged(float current, float max)
        {
            string label = $"{Mathf.CeilToInt(Mathf.Max(0f, current))} / {Mathf.CeilToInt(Mathf.Max(0f, max))}";

            var player = PlayerController.Instance;
            bool burning = player != null && player.IsBurningState;
            bool nirvana = TalentState.Current != null && TalentState.Current.HasPhoenixCap;
            if (burning && nirvana) label += "  自燃·涅槃";
            else if (burning) label += "  自燃";
            else if (nirvana) label += "  涅槃";

            float ratio = max > 0.01f ? Mathf.Clamp01(current / max) : 0f;
            SetHpDisplay(label, ratio);
        }

        private void SetHpDisplay(string label, float ratio)
        {
            if (hpText != null) hpText.text = label;
            if (hpTextInvert != null) hpTextInvert.text = label;

            ratio = Mathf.Clamp01(ratio);
            bool hasFill = ratio > 0.001f;

            if (hpFillMask != null)
            {
                if (hpFillMask.gameObject.activeSelf != hasFill)
                {
                    hpFillMask.gameObject.SetActive(hasFill);
                }

                if (hasFill)
                {
                    hpFillMask.anchorMax = new Vector2(ratio, 1f);
                    hpFillMask.offsetMin = Vector2.zero;
                    hpFillMask.offsetMax = Vector2.zero;
                }
            }

            if (hpTextInvert != null && hasFill)
            {
                var trt = hpTextInvert.rectTransform;
                trt.anchorMax = new Vector2(1f / ratio, 1f);
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;
            }
        }

        private void OnShieldChanged(float current, float max)
        {
            bool hasShield = max > 0.01f;

            if (shieldBarRoot != null) shieldBarRoot.SetActive(hasShield);

            if (shieldText != null)
            {
                shieldText.text = hasShield ? $"霜甲 {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}" : "";
            }

            if (shieldFill != null && hasShield)
            {
                shieldFill.fillAmount = Mathf.Clamp01(current / max);
            }
        }

        private void OnExperienceChanged(float intoLevel, int level, float xpToNext)
        {
            if (xpFill != null)
            {
                xpFill.fillAmount = xpToNext > 0.01f ? Mathf.Clamp01(intoLevel / xpToNext) : 0f;
            }

            if (levelText != null)
            {
                levelText.text = $"Lv.{level}   {Mathf.FloorToInt(intoLevel)} / {Mathf.CeilToInt(xpToNext)}";
            }
        }

        private void OnLevelUp(int newLevel, float intoLevel, float xpToNext)
        {
            if (levelText != null)
            {
                levelText.color = new Color(1f, 0.95f, 0.4f);
                CancelInvoke(nameof(RestoreLevelColor));
                Invoke(nameof(RestoreLevelColor), 0.35f);
            }

            Debug.Log($"[升级] 等级 {newLevel}（下一级需要 {xpToNext:0.#} 经验）");
        }

        private void RestoreLevelColor()
        {
            if (levelText != null) levelText.color = Color.white;
        }

        private void OnKillCountChanged(int kills, int alive)
        {
            if (killText != null) killText.text = $"击杀 {kills}   场上 {alive}";
        }

        private void OnElapsedTimeChanged(float seconds)
        {
            if (timeText == null) return;

            int m = Mathf.FloorToInt(seconds / 60f);
            int s = Mathf.FloorToInt(seconds % 60f);
            timeText.text = $"{m:00}:{s:00}";
        }

        private void OnRunStatusChanged(string status)
        {
            if (statusText != null) statusText.text = status;
        }
    }
}
