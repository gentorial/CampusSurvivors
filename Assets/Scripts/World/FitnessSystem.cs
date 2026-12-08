using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 操场「体测」机制：每 10 秒抽一项，持续 15 秒，优先抽没抽过的。
    ///
    /// 三项效果：
    ///   1000 米跑  —— 角色移速 +50%，敌人移速 +20%（跑道限制等跑道图层到位再接）
    ///   仰卧起坐  —— 所有人贴图上下 q 弹，1.3 秒一周期，按脚点对齐
    ///   立定跳远  —— 所有人不再连续移动，改成朝移动方向一段段瞬移
    ///
    /// 触发时屏幕上方有一块斜切滑入的播报框。
    /// </summary>
    public sealed class FitnessSystem : MonoBehaviour
    {
        private const float Interval = 10f;
        private const float Duration = 15f;

        private struct Item
        {
            public string name;
            public string desc;
            public Color color;
        }

        private static readonly Item[] Items =
        {
            new Item
            {
                name = "1000 米跑",
                desc = "全场单位移速提升，玩家不能跑出跑道！",
                color = new Color(1f, 0.72f, 0.35f)
            },
            new Item
            {
                name = "仰卧起坐",
                desc = "所有人变Q弹！",
                color = new Color(0.55f, 0.85f, 1f)
            },
            new Item
            {
                name = "立定跳远",
                desc = "双脚立定，准备起跳！",
                color = new Color(0.72f, 1f, 0.62f)
            },
        };

        private static readonly List<int> Used = new List<int>(3);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatic()
        {
            Used.Clear();
            FitnessMods.Reset();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle()
        {
            RunLifecycle.RegisterReset(ResetStatic);
        }

        private float nextAt;
        private float endAt;
        private int active = -1;
        private bool running;

        private Canvas canvas;
        private RectTransform banner;
        private Image bannerBg;
        private Text line1;
        private Text line2;
        private Image stripe;
        private float bannerT;

        public static FitnessSystem Create(Transform parent)
        {
            var go = new GameObject("[FitnessSystem]");
            go.transform.SetParent(parent, false);

            var sys = go.AddComponent<FitnessSystem>();
            sys.Build();

            return sys;
        }

        private void Start()
        {
            nextAt = Time.time + Interval;
        }

        private bool wasOutsideFence;

        private void Update()
        {
            if (GameBootstrap.IsRestarting) return;

            if (!IsOnField())
            {
                wasOutsideFence = false;
                if (running || active >= 0) StopEvent(onField: false);

                nextAt = Mathf.Max(nextAt, Time.time + Interval);

                return;
            }

            bool outside = IsPlayerOutsideFence();
            if (FitnessMods.Teleport && outside && !wasOutsideFence)
            {
                ToastOverlay.Show("破校纪录！你直接跳出了操场护栏", 3.5f);
            }
            wasOutsideFence = outside;

            if (active < 0 && Time.time >= nextAt) StartEvent();
            else if (active >= 0 && Time.time >= endAt) StopEvent(onField: true);

            AnimateBanner();
        }

        private static bool IsPlayerOutsideFence()
        {
            var player = PlayerController.Instance;
            if (player == null || !player.IsAlive) return false;

            Vector2 pos = player.Position;
            float r = player.Radius;
            return MapManager.IsWalkable(pos, r) && !MapManager.IsReachable(pos, r);
        }

        private static bool IsOnField()
        {
            var map = MapManager.Instance;

            return map != null && map.CurrentMapId == "sports_field";
        }

        private void StartEvent()
        {
            int pick = PickIndex();

            active = pick;
            running = true;
            endAt = Time.time + Duration;
            nextAt = endAt + Interval;

            Apply(pick);
            ShowBanner(pick);
        }

        private int PickIndex()
        {
            // 优先没触发过的；全触发过就清空重来
            if (Used.Count >= Items.Length) Used.Clear();

            var pool = new List<int>();

            for (int i = 0; i < Items.Length; i++)
            {
                if (!Used.Contains(i)) pool.Add(i);
            }

            int idx = pool[Random.Range(0, pool.Count)];
            Used.Add(idx);

            return idx;
        }

        private void Apply(int index)
        {
            FitnessMods.Reset();

            switch (index)
            {
                case 0:
                    FitnessMods.PlayerSpeedMul = 1.5f;
                    FitnessMods.EnemySpeedMul = 1.2f;
                    FitnessMods.TrackLock = true;
                    TrackLapMechanic.SnapToTrack();
                    break;

                case 1:
                    FitnessMods.Squash = true;
                    AttachSquash();
                    break;

                case 2:
                    FitnessMods.Teleport = true;
                    break;
            }
        }

        private void StopEvent(bool onField = false)
        {
            bool wasTeleport = FitnessMods.Teleport;
            FitnessMods.Reset();

            active = -1;
            running = false;

            if (banner != null) banner.gameObject.SetActive(false);

            if (onField && wasTeleport && IsPlayerOutsideFence())
            {
                ToastOverlay.Show("被困在护栏外了，等待下次立定跳远自己跳回来", 4f);
            }
        }

        private void AttachSquash()
        {
            var player = PlayerController.Instance;

            if (player != null && player.transform.childCount > 0)
            {
                for (int i = 0; i < player.transform.childCount; i++)
                {
                    var child = player.transform.GetChild(i);

                    if (child.name.StartsWith("Visual") || child.name.StartsWith("Body"))
                    {
                        SquashStretch.Attach(child);
                    }
                }
            }
            // 敌人已在 EnemyAI.LateUpdate 中统一处理 FitnessMods.Squash，不再往池化敌人身上重复挂载 SquashStretch
        }

        // ════════════════════════════════════════════════════
        //  播报框
        // ════════════════════════════════════════════════════

        private void Build()
        {
            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);

            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 260;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var safeRt = UiFlatKit.CreateRect(canvasGo.transform, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            var go = new GameObject("Banner");
            go.transform.SetParent(safeRt, false);

            banner = go.AddComponent<RectTransform>();
            banner.anchorMin = new Vector2(0.5f, 1f);
            banner.anchorMax = new Vector2(0.5f, 1f);
            banner.pivot = new Vector2(0.5f, 1f);
            banner.sizeDelta = new Vector2(880f, 150f);
            banner.anchoredPosition = new Vector2(0f, -60f);

            bannerBg = go.AddComponent<Image>();
            bannerBg.color = new Color(0.05f, 0.07f, 0.12f, 0.92f);
            bannerBg.raycastTarget = false;

            // 左侧斜切高亮条：让框“有方向”
            var stripeGo = new GameObject("Stripe");
            stripeGo.transform.SetParent(go.transform, false);

            stripe = stripeGo.AddComponent<Image>();
            stripe.color = new Color(1f, 0.75f, 0.35f, 1f);
            stripe.raycastTarget = false;

            var srt = stripe.rectTransform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(0f, 1f);
            srt.pivot = new Vector2(0f, 0.5f);
            srt.sizeDelta = new Vector2(14f, 0f);
            srt.anchoredPosition = new Vector2(0f, 0f);
            srt.localRotation = Quaternion.Euler(0f, 0f, -8f);

            line1 = NewText(go.transform, "", 40, new Color(1f, 0.95f, 0.85f));
            var l1 = line1.rectTransform;
            l1.anchorMin = new Vector2(0f, 0.42f);
            l1.anchorMax = new Vector2(1f, 1f);
            l1.offsetMin = new Vector2(34f, 0f);
            l1.offsetMax = new Vector2(-20f, -10f);
            line1.alignment = TextAnchor.MiddleLeft;

            line2 = NewText(go.transform, "", 26, new Color(0.80f, 0.88f, 1f));
            var l2 = line2.rectTransform;
            l2.anchorMin = new Vector2(0f, 0f);
            l2.anchorMax = new Vector2(1f, 0.44f);
            l2.offsetMin = new Vector2(34f, 8f);
            l2.offsetMax = new Vector2(-20f, 0f);
            line2.alignment = TextAnchor.MiddleLeft;

            go.SetActive(false);
        }

        private void ShowBanner(int index)
        {
            if (banner == null) return;

            var item = Items[index];

            line1.text = "触发体测：" + item.name;
            line2.text = item.desc;

            stripe.color = item.color;
            bannerBg.color = new Color(0.05f, 0.07f, 0.12f, 0.92f);

            bannerT = 0f;
            banner.gameObject.SetActive(true);
        }

        private void AnimateBanner()
        {
            if (banner == null || !banner.gameObject.activeSelf) return;

            bannerT += Time.deltaTime;

            // 0~0.45s：从右上斜切滑入并淡入；结束时向左侧滑出
            float inT = Mathf.Clamp01(bannerT / 0.45f);
            float ease = 1f - Mathf.Pow(1f - inT, 3f);

            float life = Mathf.Clamp01((endAt - Time.time) / 0.6f);

            float slideIn = Mathf.Lerp(420f, 0f, ease);
            float slideOut = Mathf.Lerp(0f, -560f, 1f - life);

            banner.anchoredPosition = new Vector2(slideIn + slideOut, -60f);
            banner.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-6f, 0f, ease));

            var c = bannerBg.color;
            c.a = 0.92f * Mathf.Clamp01(ease * life);
            bannerBg.color = c;

            var c1 = line1.color;
            c1.a = Mathf.Clamp01(ease * life);
            line1.color = c1;

            var c2 = line2.color;
            c2.a = Mathf.Clamp01(ease * life);
            line2.color = c2;
        }

        private static Text NewText(Transform parent, string text, int size, Color color)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);

            var t = go.AddComponent<Text>();
            t.text = text;
            t.font = UiFonts.Default;
            t.fontSize = size;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;

            return t;
        }
    }
}
