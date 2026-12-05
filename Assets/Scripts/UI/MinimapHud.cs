using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 小地图：右上角一块方形雷达，
    /// 显示玩家（白点）、普通敌人（红点）、精英（橙点）、BOSS（大红点）、传送门（蓝点）。
    /// 按地图实际尺寸等比映射，不消耗额外相机。
    /// </summary>
    [DefaultExecutionOrder(1500)]
    public sealed class MinimapHud : MonoBehaviour
    {
        private const float Size = 220f;      // 小地图边长（参考分辨率 1920×1080 下的像素）
        private const int MaxDots = 120;

        private RectTransform root;
        private RectTransform playerDot;

        private readonly Image[] dots = new Image[MaxDots];

        private readonly System.Collections.Generic.List<Image> portalDots = new System.Collections.Generic.List<Image>(8);
        private int dotCount;

        public static MinimapHud Create(Transform parent)
        {
            var go = new GameObject("[MinimapHud]");
            go.transform.SetParent(parent, false);

            var hud = go.AddComponent<MinimapHud>();
            hud.Build();

            return hud;
        }

        private void Build()
        {
            var canvasGo = new GameObject("MinimapCanvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 85;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var safeRt = UiFlatKit.CreateRect(canvasGo.transform, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            var holder = new GameObject("Minimap");
            holder.transform.SetParent(safeRt, false);

            var bg = holder.AddComponent<Image>();
            bg.sprite = SpriteFactory.Square;
            bg.color = new Color(0.04f, 0.08f, 0.12f, 0.55f);
            bg.raycastTarget = false;

            root = bg.rectTransform;
            root.anchorMin = new Vector2(1f, 1f);
            root.anchorMax = new Vector2(1f, 1f);
            root.pivot = new Vector2(1f, 1f);
            root.sizeDelta = new Vector2(Size, Size);
            root.anchoredPosition = new Vector2(-36f, -264f);

            // 边框
            var borderGo = new GameObject("Border");
            borderGo.transform.SetParent(holder.transform, false);

            var border = borderGo.AddComponent<Image>();
            border.sprite = SpriteFactory.Square;
            border.color = new Color(0.55f, 0.75f, 0.95f, 0.35f);
            border.raycastTarget = false;

            var brt = border.rectTransform;
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = new Vector2(-3f, -3f);
            brt.offsetMax = new Vector2(3f, 3f);
            brt.SetAsFirstSibling();

            // 玩家点
            playerDot = MakeDot(new Color(1f, 1f, 1f, 1f), 8f);
        }

        private RectTransform MakeDot(Color color, float size)
        {
            var go = new GameObject("Dot");
            go.transform.SetParent(root, false);

            var img = go.AddComponent<Image>();
            img.sprite = SpriteFactory.Circle;
            img.color = color;
            img.raycastTarget = false;

            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);

            return rt;
        }

        private void LateUpdate()
        {
            var map = MapManager.Instance;
            var player = PlayerController.Instance;

            if (map == null || map.CurrentMap == null || player == null) return;

            float w = map.CurrentMap.WidthMeters;
            float h = map.CurrentMap.HeightMeters;

            if (w <= 0f || h <= 0f) return;

            // 地图以原点为中心 → 归一化到 [-0.48, 0.48] 并限制在雷达框内
            Vector2 ToMap(Vector2 world)
            {
                return new Vector2(
                    Mathf.Clamp(world.x / w, -0.48f, 0.48f),
                    Mathf.Clamp(world.y / h, -0.48f, 0.48f));
            }

            playerDot.anchoredPosition = ToMap(player.Position) * Size;

            DrawPortals();

            dotCount = 0;

            var enemies = EnemyAI.Active;

            for (int i = 0; i < enemies.Count && dotCount < MaxDots; i++)
            {
                var e = enemies[i];

                if (e == null || !e.IsAlive) continue;

                Color c;
                float size;

                if (e.IsReviewBoss || (e.Config != null && e.Config.rank == EnemyRank.Boss))
                {
                    c = new Color(1f, 0.25f, 0.25f, 1f);
                    size = 12f;
                }
                else if (e.Config != null && e.Config.rank == EnemyRank.Elite)
                {
                    c = new Color(1f, 0.65f, 0.2f, 1f);
                    size = 9f;
                }
                else
                {
                    c = new Color(1f, 0.45f, 0.45f, 0.75f);
                    size = 6f;
                }

                var dot = GetDot(dotCount++);

                dot.color = c;
                dot.rectTransform.sizeDelta = new Vector2(size, size);
                dot.rectTransform.anchoredPosition = ToMap(e.Position) * Size;
                dot.gameObject.SetActive(true);
            }

            // 多余的隐藏
            for (int i = dotCount; i < MaxDots; i++)
            {
                if (dots[i] != null) dots[i].gameObject.SetActive(false);
            }
        }

        /// <summary>传送门：蓝色方块（锁住时灰色）。</summary>
        private void DrawPortals()
        {
            var mgr = MapManager.Instance;
            var map = mgr != null ? mgr.CurrentMap : null;

            int count = map != null && map.portals != null ? map.portals.Length : 0;

            while (portalDots.Count < count)
            {
                var rt = MakeDot(Color.cyan, 10f);
                rt.GetComponent<Image>().sprite = SpriteFactory.Square;
                portalDots.Add(rt.GetComponent<Image>());
            }

            for (int i = 0; i < portalDots.Count; i++)
            {
                bool use = i < count;

                portalDots[i].gameObject.SetActive(use);

                if (!use) continue;

                var portal = map.portals[i];

                var r = portal.rect;

                if (r == null)
                {
                    portalDots[i].gameObject.SetActive(false);
                    continue;
                }

                float mw = mgr.CurrentMap.WidthMeters;
                float mh = mgr.CurrentMap.HeightMeters;
                var center = r.Center;

                portalDots[i].rectTransform.anchoredPosition = new Vector2(
                    Mathf.Clamp(center.x / mw, -0.48f, 0.48f),
                    Mathf.Clamp(center.y / mh, -0.48f, 0.48f)) * Size;

                bool locked = MapManager.BossFightActive || !RunProgress.CanEnter(portal.target);

                portalDots[i].color = locked
                    ? new Color(0.7f, 0.7f, 0.7f, 0.7f)
                    : new Color(0.35f, 0.85f, 1f, 0.95f);
            }
        }

        private Image GetDot(int index)
        {
            if (dots[index] == null)
            {
                var rt = MakeDot(Color.white, 6f);
                dots[index] = rt.GetComponent<Image>();
            }

            return dots[index];
        }
    }
}
