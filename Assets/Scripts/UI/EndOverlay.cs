using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 结束界面（死亡 / 通关）：黑色蒙版 + 三行文字，点击回到初始界面。
    ///
    /// 死亡：你已死亡 / 致命一击：XXX / 
    /// 通关：你已通关 / 用时 mm:ss（也可看击杀）/ 共击杀 N
    /// </summary>
    public sealed class EndOverlay : MonoBehaviour
    {
        private static EndOverlay instance;

        public static bool IsShowing => instance != null && instance.showing;

        private GameObject root;
        private Text line1;
        private Text line2;
        private Text line3;
        private Image mask;
        private bool showing;
        private bool isClear;
        private float shownAtUnscaledTime;

        public static void Hide()
        {
            if (instance == null) return;

            if (instance.showing)
            {
                instance.showing = false;
                UiModalStack.Pop(instance);
            }

            if (instance.root != null) instance.root.SetActive(false);
        }

        private void OnDisable()
        {
            if (showing)
            {
                showing = false;
                UiModalStack.Pop(this);
            }
        }

        private void OnDestroy()
        {
            if (showing)
            {
                showing = false;
                UiModalStack.Pop(this);
            }

            if (instance == this) instance = null;
        }

        public static void ShowDeath(string killer, float survivedSeconds, int kills)
        {
            Ensure();

            instance.Present(
                "你已死亡",
                $"致命一击：{killer}",
                "",
                new Color(0.95f, 0.35f, 0.35f),
                false);
        }

        public static void ShowClear(float seconds, int kills)
        {
            Ensure();

            int m = Mathf.FloorToInt(seconds / 60f);
            int s = Mathf.FloorToInt(seconds % 60f);

            instance.Present(
                "你已通关",
                $"用时 {m:00}:{s:00}（{seconds:0} 秒）　击杀 {kills}",
                "",
                new Color(0.55f, 0.9f, 1f),
                true);
        }

        private static void Ensure()
        {
            if (instance != null) return;

            var go = new GameObject("[EndOverlay]");
            RunLifecycle.AttachRunScoped(go);

            instance = go.AddComponent<EndOverlay>();
            instance.Build();
        }

        private void Build()
        {
            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            root = canvasGo;

            var maskGo = new GameObject("Mask");
            maskGo.transform.SetParent(canvasGo.transform, false);

            mask = maskGo.AddComponent<Image>();
            mask.color = new Color(0.02f, 0.03f, 0.05f, 0.82f);

            var mrt = mask.rectTransform;
            mrt.anchorMin = Vector2.zero;
            mrt.anchorMax = Vector2.one;
            mrt.offsetMin = Vector2.zero;
            mrt.offsetMax = Vector2.zero;

            var btn = maskGo.AddComponent<Button>();
            btn.targetGraphic = mask;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(OnClick);

            var safeRt = UiFlatKit.CreateRect(canvasGo.transform, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            line1 = MakeText(safeRt, 84, new Vector2(0f, 0.60f), new Vector2(1f, 0.72f));
            line2 = MakeText(safeRt, 44, new Vector2(0f, 0.50f), new Vector2(1f, 0.58f));
            line3 = MakeText(safeRt, 30, new Vector2(0f, 0.36f), new Vector2(1f, 0.44f));
            line3.color = new Color(0.85f, 0.92f, 1f, 0.72f);

            root.SetActive(false);
        }

        private static Text MakeText(Transform parent, int size, Vector2 min, Vector2 max)
        {
            var go = new GameObject("Line");
            go.transform.SetParent(parent, false);

            var t = go.AddComponent<Text>();
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.font = UiFonts.Default;
            t.raycastTarget = false;

            var rt = t.rectTransform;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            return t;
        }

        private void Present(string a, string b, string c, Color accent, bool clear)
        {
            showing = true;
            isClear = clear;
            shownAtUnscaledTime = Time.unscaledTime;

            Sfx.Play(isClear ? Sfx.Victory : Sfx.Defeat);

            line1.text = a;
            line1.color = accent;

            line2.text = b;
            line3.text = string.IsNullOrEmpty(c)
                ? (MobilePlatform.IsTouchMode ? "点击任意位置返回主菜单" : "点击任意位置 或 按 R 返回主菜单")
                : c;

            root.SetActive(true);

            UiModalStack.Push(this);

            PlayEndFx(clear);
        }

        /// <summary>死亡：整屏泛红 + 收缩；通关：金色礼花从底部喷出。</summary>
        private void PlayEndFx(bool clear)
        {
            if (mask != null)
            {
                mask.color = clear
                    ? new Color(0.06f, 0.10f, 0.16f, 0.86f)
                    : new Color(0.42f, 0.05f, 0.05f, 0.90f);
            }

            if (clear)
            {
                for (int i = 0; i < 26; i++)
                {
                    var at = new Vector2(Random.Range(-0.4f, 0.4f) * Screen.width, -Screen.height * 0.1f);

                    FxKit.Sparks(
                        Camera.main != null
                            ? (Vector2)Camera.main.ScreenToWorldPoint(new Vector3(at.x + Screen.width * 0.5f, 0f, 10f))
                            : Vector2.zero,
                        6, 6f,
                        new Color(1f, 0.85f, 0.35f), new Color(1f, 0.55f, 0.2f),
                        0.18f, 0.9f, new Vector2(0f, 1f), 35f);
                }
            }
            else
            {
                var p0 = Camera.main != null
                    ? (Vector2)Camera.main.ScreenToWorldPoint(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 10f))
                    : Vector2.zero;

                FxKit.Explosion(p0, 2.4f, new Color(0.9f, 0.2f, 0.2f), new Color(0.4f, 0.05f, 0.05f));
            }
        }

        private void OnClick()
        {
            if (!showing) return;
            if (Time.unscaledTime - shownAtUnscaledTime < 0.45f) return;

            showing = false;
            root.SetActive(false);
            UiModalStack.Pop(this);

            // 回到初始界面 = 重开一局（菜单会重新弹出来）
            GameBootstrap.Instance?.Restart();
        }
    }
}
