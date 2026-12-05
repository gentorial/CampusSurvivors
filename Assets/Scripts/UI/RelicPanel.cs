using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 圣遗物（S 橙）系统：BOSS 第三组奖励变成「三选一圣遗物」。
    ///
    /// 数值统一放在 RelicState 里，由各系统读取；
    /// 面板是橙色华丽风（旋转光环 + 呼吸描边 + 依次弹入）。
    /// </summary>
    public static class RelicState
    {
        public static float AttackPct;        // 攻击力 +80%
        public static float DefenseFlat;      // 防御 +30
        public static float CritChanceFlat;   // 暴击率 +40%
        public static float CritDamageFlat;   // 暴伤 +30%
        public static float ElementalPct;     // 元素增伤
        public static float ElementalApplyPct;// 元素附加率
        public static float CooldownScale = 1f;   // 冷却倍率（0.6 = -40%）
        public static float WeaponDamagePct;      // 武器伤害 +20%
        public static float MovePct;              // 移速 +25%
        public static float SpawnIntervalScale = 1f; // 刷怪间隔 ×0.75
        public static float HealPerKill;          // 每击杀回血
        public static float OrbitDamagePct;       // 环绕武器伤害
        public static int ExtraStrike;            // 近战/贯穿段数 +1

        public static bool Has(string id)
        {
            return owned != null && System.Array.IndexOf(owned, id) >= 0;
        }

        /// <summary>圣遗物 r07（肥宅快乐水）血量 &gt;50% 条件唯一判定入口。</summary>
        public static bool IsHighHealthBonusActive(PlayerController player)
        {
            return Has("r07") && player != null && player.MaxHealth > 0f
                && player.Health > player.MaxHealth * 0.5f;
        }

        /// <summary>当前生效的圣遗物冷却倍率（含 r07 血量 &gt;50% 动态 -30%）。</summary>
        public static float EffectiveCooldownScale(PlayerController player)
        {
            float scale = CooldownScale;
            if (IsHighHealthBonusActive(player)) scale *= 0.7f;
            return scale;
        }

        /// <summary>当前生效的圣遗物武器伤害加成（含 r07 血量 &gt;50% 动态 +20%）。</summary>
        public static float EffectiveWeaponDamagePct(PlayerController player)
        {
            return WeaponDamagePct + (IsHighHealthBonusActive(player) ? 0.2f : 0f);
        }

        private static string[] owned = new string[0];

        private static void Mark(string id)
        {
            var list = new System.Collections.Generic.List<string>(owned) { id };
            owned = list.ToArray();
        }

        public static void Reset()
        {
            AttackPct = 0f;
            DefenseFlat = 0f;
            CritChanceFlat = 0f;
            CritDamageFlat = 0f;
            ElementalPct = 0f;
            ElementalApplyPct = 0f;
            CooldownScale = 1f;
            WeaponDamagePct = 0f;
            MovePct = 0f;
            SpawnIntervalScale = 1f;
            HealPerKill = 0f;
            OrbitDamagePct = 0f;
            ExtraStrike = 0;
            owned = new string[0];
        }

        // ══════════ 9 件圣遗物 ══════════
        public sealed class Relic
        {
            public string id;
            public string name;
            public string desc;
            public string icon;
        }

        public static readonly Relic[] All =
        {
            new Relic { id = "r01", name = "导师推荐信", desc = "获得 5 次升级奖励", icon = "relic_01" },
            new Relic { id = "r02", name = "实验白大褂", desc = "防御力 +30，元素增伤 +25%", icon = "relic_02" },
            new Relic { id = "r03", name = "早八闹钟", desc = "所有武器冷却 -40%，移动速度 +25%", icon = "relic_03" },
            new Relic { id = "r04", name = "蜗壳校园卡", desc = "元素附加率 +40%，元素增伤 +25%", icon = "relic_04" },
            new Relic { id = "r05", name = "哈基米", desc = "近战/贯穿攻击段数 +1，环绕伤害 +75%", icon = "relic_05" },
            new Relic { id = "r06", name = "学长的焚决", desc = "刷怪间隔 ×0.75，每击杀回 1 血，攻击力 +80%", icon = "relic_06" },
            new Relic { id = "r07", name = "肥宅快乐水", desc = "最大生命 +50，立刻回满血；血量 >50% 时冷却 -30%、武器伤害 +20%", icon = "relic_07" },
            new Relic { id = "r08", name = "实验安全手册", desc = "元素增伤 +50%，元素附加 +30%", icon = "relic_08" },
            new Relic { id = "r09", name = "AI 助手", desc = "暴击率 +40%，暴击伤害 +30%", icon = "relic_09" },
        };

        public static void Acquire(Relic r)
        {
            if (r == null || Has(r.id)) return;

            Mark(r.id);

            var player = PlayerController.Instance;

            switch (r.id)
            {
                case "r01":
                    for (int i = 0; i < 5; i++) TalentPanel.GrantBonusChoice();
                    break;

                case "r02":
                    DefenseFlat += 30f;
                    ElementalPct += 0.25f;
                    break;

                case "r03":
                    CooldownScale *= 0.6f;
                    MovePct += 0.25f;
                    break;

                case "r04":
                    ElementalApplyPct += 0.4f;
                    ElementalPct += 0.25f;
                    break;

                case "r05":
                    ExtraStrike += 1;
                    OrbitDamagePct += 0.75f;
                    break;

                case "r06":
                    SpawnIntervalScale *= 0.75f;
                    HealPerKill += 1f;
                    AttackPct += 0.8f;
                    break;

                case "r07":
                    if (player != null)
                    {
                        player.AddMaxHealth(50f, true);
                        player.HealToFull();
                    }
                    // 血量 >50% 时的冷却 -30% 与武器伤害 +20% 分别在 WeaponController.RelicCooldownScale 与 PlayerController.AttackPower 中动态判定
                    break;

                case "r08":
                    ElementalPct += 0.5f;
                    ElementalApplyPct += 0.3f;
                    break;

                case "r09":
                    CritChanceFlat += 0.4f;
                    CritDamageFlat += 0.3f;
                    break;
            }

            MapManager.Instance?.ShowToast($"获得圣遗物：{r.name}", 3f);
        }
    }

    /// <summary>三选一圣遗物面板（橙色华丽版）。</summary>
    [DefaultExecutionOrder(1800)]
    public sealed class RelicPanel : MonoBehaviour
    {
        private static RelicPanel instance;

        public static RelicPanel Instance => instance;

        public bool IsOpen => open;

        private GameObject overlay;
        private Text hintText;
        private readonly RelicState.Relic[] picks = new RelicState.Relic[3];

        private readonly GameObject[] cards = new GameObject[3];
        private readonly Image[] glows = new Image[3];
        private readonly Text[] titles = new Text[3];
        private readonly Text[] descs = new Text[3];
        private readonly Image[] icons = new Image[3];

        private bool open;
        private float inputLockUntil;

        public static bool HasPending { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatic()
        {
            HasPending = false;
            if (instance != null && instance.open) instance.Close();
        }

        private void OnDisable()
        {
            if (open) Close();
        }

        private void OnDestroy()
        {
            if (open) Close();
            if (instance == this) instance = null;
        }

        public static void Create(Transform parent)
        {
            if (instance != null) return;

            var go = new GameObject("[RelicPanel]");
            go.transform.SetParent(parent, false);

            instance = go.AddComponent<RelicPanel>();
            instance.Build();
        }

        /// <summary>BOSS 奖励流程结束后要弹一次圣遗物三选一。</summary>
        public static void RequestAfterRewards()
        {
            HasPending = true;
        }

        /// <summary>升级面板收尾时调用：没奖励了就把圣遗物面板顶上来。</summary>
        public static void TryShowPending()
        {
            if (!HasPending || instance == null || instance.open) return;

            HasPending = false;
            instance.Open();
        }

        // ══════════ UI ══════════
        private void Build()
        {
            var canvasGo = new GameObject("RelicCanvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 160;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var bgGo = new GameObject("Overlay");
            bgGo.transform.SetParent(canvasGo.transform, false);

            var bg = bgGo.AddComponent<Image>();
            bg.sprite = SpriteFactory.Square;
            bg.color = new Color(0.06f, 0.03f, 0.02f, 0.90f);

            var bgRt = bg.rectTransform;
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            overlay = bgGo;

            var safeRt = UiFlatKit.CreateRect(overlay.transform, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            MakeText(safeRt, "圣遗物 · 三选一", 58, new Vector2(0f, 0.86f), new Vector2(1f, 0.96f),
                new Color(1f, 0.78f, 0.35f));

            hintText = MakeText(safeRt, "点击卡片 或 按 1 / 2 / 3 选择", 26,
                new Vector2(0f, 0.05f), new Vector2(1f, 0.11f), new Color(1f, 0.92f, 0.8f, 0.8f));

            var cardsArea = UiFlatKit.CreateRect(safeRt, "CardsArea");
            cardsArea.anchorMin = new Vector2(0f, 0.12f);
            cardsArea.anchorMax = new Vector2(1f, 0.85f);
            cardsArea.offsetMin = Vector2.zero;
            cardsArea.offsetMax = Vector2.zero;

            var cardsContainer = UiFlatKit.CreateRect(cardsArea, "CardsContainer");
            cardsContainer.anchorMin = new Vector2(0.5f, 0.5f);
            cardsContainer.anchorMax = new Vector2(0.5f, 0.5f);
            cardsContainer.pivot = new Vector2(0.5f, 0.5f);
            cardsContainer.sizeDelta = new Vector2(1420f, 650f);
            cardsContainer.anchoredPosition = Vector2.zero;
            UiFitBox.Attach(cardsContainer, 1420f, 650f, 24f, 12f);

            for (int i = 0; i < 3; i++) BuildCard(cardsContainer, i);

            overlay.SetActive(false);
        }

        private static Text MakeText(Transform parent, string text, int size, Vector2 min, Vector2 max, Color color)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);

            var t = go.AddComponent<Text>();
            t.text = text;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.font = UiFonts.Default;
            t.raycastTarget = false;

            var rt = t.rectTransform;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            return t;
        }

        private void BuildCard(Transform parent, int index)
        {
            var go = new GameObject("RelicCard" + index);
            go.transform.SetParent(parent, false);

            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(430f, 620f);
            rect.anchoredPosition = new Vector2((index - 1) * 480f, -20f);

            // 外发光
            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(go.transform, false);

            var glow = glowGo.AddComponent<Image>();
            glow.sprite = UiArt.Glow();
            glow.color = new Color(1f, 0.62f, 0.2f, 0.55f);
            glow.raycastTarget = false;

            var glowRt = glow.rectTransform;
            glowRt.anchorMin = Vector2.zero;
            glowRt.anchorMax = Vector2.one;
            glowRt.offsetMin = new Vector2(-70f, -70f);
            glowRt.offsetMax = new Vector2(70f, 70f);

            glows[index] = glow;

            // 卡底
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(go.transform, false);

            var body = bodyGo.AddComponent<Image>();
            body.sprite = UiArt.Rounded(28, 96);
            body.type = Image.Type.Sliced;
            body.color = new Color(0.14f, 0.09f, 0.05f, 0.95f);

            var bodyRt = body.rectTransform;
            bodyRt.anchorMin = new Vector2(0f, 0f);
            bodyRt.anchorMax = new Vector2(1f, 1f);
            bodyRt.offsetMin = Vector2.zero;
            bodyRt.offsetMax = Vector2.zero;

            // 图标
            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(go.transform, false);

            var icon = iconGo.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            var iconRt = icon.rectTransform;
            iconRt.anchorMin = new Vector2(0.5f, 0.55f);
            iconRt.anchorMax = new Vector2(0.5f, 0.55f);
            iconRt.sizeDelta = new Vector2(250f, 250f);
            iconRt.anchoredPosition = Vector2.zero;

            icons[index] = icon;

            titles[index] = MakeText(go.transform, "", 40, new Vector2(0f, 0.24f), new Vector2(1f, 0.34f),
                new Color(1f, 0.82f, 0.42f));

            descs[index] = MakeText(go.transform, "", 26, new Vector2(0f, 0.08f), new Vector2(1f, 0.24f),
                new Color(1f, 0.95f, 0.88f, 0.9f));

            var btn = bodyGo.AddComponent<Button>();
            btn.targetGraphic = body;

            int captured = index;
            btn.onClick.AddListener(() => OnCardClicked(captured));

            UiCardHoverHighlight.Attach(bodyGo, UiFlatKit.AccentGold, 3f);

            var hint = MakeText(go.transform, $"{index + 1}", 34, new Vector2(0.05f, 0.9f), new Vector2(0.2f, 0.99f),
                new Color(1f, 0.85f, 0.5f, 0.9f));

            cards[index] = go;
        }

        // ══════════ 逻辑 ══════════
        private void Open()
        {
            // 仅从尚未拥有的圣遗物里抽取，避免重复抽中吞奖励
            var pool = new System.Collections.Generic.List<RelicState.Relic>(RelicState.All.Length);

            for (int i = 0; i < RelicState.All.Length; i++)
            {
                var r = RelicState.All[i];
                if (r != null && !RelicState.Has(r.id)) pool.Add(r);
            }

            if (pool.Count == 0) return;

            open = true;

            Sfx.Play(Sfx.RewardShow);

            for (int i = 0; i < picks.Length; i++)
            {
                if (pool.Count == 0) { picks[i] = null; continue; }

                int idx = Random.Range(0, pool.Count);
                picks[i] = pool[idx];
                pool.RemoveAt(idx);
            }

            for (int i = 0; i < cards.Length; i++)
            {
                var r = picks[i];

                cards[i].SetActive(r != null);

                if (r == null) continue;

                titles[i].text = r.name;
                descs[i].text = r.desc;

                var sprite = SpriteLoader.Load("Art/Relics/" + r.icon, 100f);

                icons[i].sprite = sprite;
                icons[i].color = sprite != null ? Color.white : new Color(1f, 0.75f, 0.35f, 0.8f);
            }

            if (hintText != null)
            {
                hintText.text = MobilePlatform.IsTouchMode ? "点击卡片选择" : "点击卡片 或 按 1 / 2 / 3 选择";
            }

            overlay.SetActive(true);

            // 隔开上一张面板的按键与触控：0.35 秒内不响应 1/2/3 与点击
            inputLockUntil = Time.unscaledTime + 0.35f;

            UiModalStack.Push(this);
        }

        private void Update()
        {
            if (!open) return;

            // 华丽感：光环呼吸 + 卡片轻微浮动
            for (int i = 0; i < glows.Length; i++)
            {
                if (glows[i] == null) continue;

                float pulse = 0.45f + Mathf.Sin(Time.unscaledTime * 3.2f + i * 1.1f) * 0.18f;

                var c = glows[i].color;
                c.a = pulse;
                glows[i].color = c;

                glows[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 22f + i * 40f);

                if (cards[i] != null && cards[i].activeSelf)
                {
                    cards[i].transform.localPosition = new Vector3(
                        (i - 1) * 480f,
                        -20f + Mathf.Sin(Time.unscaledTime * 2.2f + i * 0.9f) * 8f,
                        0f);
                }
            }

            if (Time.unscaledTime < inputLockUntil) return;

            if (Input.GetKeyDown(KeyCode.Alpha1)) Choose(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) Choose(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) Choose(2);
        }

        private void OnCardClicked(int index)
        {
            if (!open || Time.unscaledTime < inputLockUntil) return;
            Choose(index);
        }

        private void Choose(int index)
        {
            if (!open) return;
            if (index < 0 || index >= picks.Length) return;
            if (picks[index] == null) return;

            Sfx.Play(Sfx.Choose);

            RelicState.Acquire(picks[index]);

            Close();
        }

        private void Close()
        {
            open = false;
            overlay.SetActive(false);

            UiModalStack.Pop(this);
        }
    }
}
