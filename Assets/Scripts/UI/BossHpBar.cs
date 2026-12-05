using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>屏幕上方 BOSS 长血条：名字 + 血量。</summary>
    [DefaultExecutionOrder(1750)]
    public sealed class BossHpBar : MonoBehaviour
    {
        private static BossHpBar instance;

        private GameObject root;
        private Image bar;
        private RectTransform fill;
        private Text label;
        private Text hint;

        public static void Create(Transform parent)
        {
            if (instance != null) return;

            var go = new GameObject("[BossHpBar]");
            go.transform.SetParent(parent, false);

            instance = go.AddComponent<BossHpBar>();
            instance.Build();
        }

        private void Build()
        {
            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            root = canvasGo;

            var safeRt = UiFlatKit.CreateRect(canvasGo.transform, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            var bgGo = new GameObject("Bg");
            bgGo.transform.SetParent(safeRt, false);

            bar = bgGo.AddComponent<Image>();
            bar.color = new Color(0.06f, 0.08f, 0.11f, 0.85f);
            bar.raycastTarget = false;

            var brt = bar.rectTransform;
            brt.anchorMin = new Vector2(0.5f, 1f);
            brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            // 体测横幅占屏幕顶部 -60~-210，BOSS 血条必须落在它下面
            brt.anchoredPosition = new Vector2(0f, -238f);
            brt.sizeDelta = new Vector2(900f, 34f);

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(bgGo.transform, false);

            var fillImg = fillGo.AddComponent<Image>();
            fillImg.color = new Color(0.92f, 0.28f, 0.3f, 0.95f);
            fillImg.raycastTarget = false;

            fill = fillImg.rectTransform;
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(1f, 1f);
            fill.offsetMin = new Vector2(2f, 2f);
            fill.offsetMax = new Vector2(-2f, -2f);

            label = MakeText(safeRt, 30, -196f);
            hint = MakeText(safeRt, 26, -278f);

            hint.color = new Color(1f, 0.9f, 0.55f);

            root.SetActive(false);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private static Text MakeText(Transform parent, int size, float y)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);

            var t = go.AddComponent<Text>();
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.font = UiFonts.Default;
            t.raycastTarget = false;

            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(1200f, 40f);

            return t;
        }

        private void Update()
        {
            if (root == null) return;

            EnemyAI boss = null;

            var list = EnemyAI.Active;

            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];

                if (e == null || !e.IsAlive) continue;

                if (e.Rank == EnemyRank.Boss)
                {
                    boss = e;
                    break;
                }
            }

            if (boss == null)
            {
                if (root.activeSelf) root.SetActive(false);
                return;
            }

            if (!root.activeSelf) root.SetActive(true);

            float ratio = Mathf.Clamp01(boss.HealthRatio);

            fill.anchorMax = new Vector2(ratio, 1f);

            label.text = $"{boss.DisplayName}   {(int)boss.Health} / {(int)boss.MaxHealth}";

            // 复习 BOSS 的提示语
            hint.text = boss.IsReviewBoss ? "你需要复习课本（每击杀 1 个敌人 -1% 血量）" : "";
        }
    }
}
