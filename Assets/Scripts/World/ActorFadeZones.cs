using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 遮挡淡出区：角色（玩家 + 敌人）走进这些区域时整体变半透明，
    /// 这样站在树冠/建筑"后面"也能看清自己。
    ///
    /// 区域来自地图 JSON 的 fadeZones（左下角 + 宽高，单位米）。
    /// 注意：这里淡的是**角色**，不是地图贴图 —— 因为树已经烘进背景图，
    /// 淡背景是做不到的，只能把角色压低透明度来"透出"树冠。
    /// </summary>
    [DefaultExecutionOrder(1600)]
    public sealed class ActorFadeZones : MonoBehaviour
    {
        /// <summary>区域内角色的透明度。</summary>
        public const float FadedAlpha = 0.5f;

        private static readonly List<Rect> zones = new List<Rect>(512);

        private static ActorFadeZones instance;

        private static readonly Dictionary<Transform, ActorAlpha> actors =
            new Dictionary<Transform, ActorAlpha>(128);

        public static bool HasZones => zones.Count > 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatic()
        {
            ClearCash();
            zones.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle()
        {
            RunLifecycle.RegisterReset(ResetStatic);
        }

        /// <summary>由 MapManager 在地图加载后调用。</summary>
        public static void Build(MapRect[] data)
        {
            RunLifecycle.EnsureRunScoped(ref instance, "[ActorFadeZones]");

            zones.Clear();

            if (data != null)
            {
                for (int i = 0; i < data.Length; i++)
                {
                    var r = data[i];

                    if (r == null) continue;

                    var rect = r.ToRect();

                    if (rect.width <= 0.01f || rect.height <= 0.01f) continue;

                    zones.Add(rect);
                }
            }

            ClearCash();

            ForceRefreshPlayer();
        }

        /// <summary>
        /// 换图后立刻把玩家恢复成不透明：
        ///  之前换图会残留半透明（ActorAlpha 的过渡还没走完就换了图）。
        /// </summary>
        public static void ForceRefreshPlayer()
        {
            var player = PlayerController.Instance;

            if (player == null) return;

            // 直接重建：ActorAlpha 会缓存子节点里的 SpriteRenderer，
            // 而主角的 Body 是 PlayerAvatar 后创建的 —— 旧缓存里没有它，
            // 于是"换图后还半透明"（缓存里的老节点被复位了，Body 没有）。
            var oldAlpha = player.GetComponent<ActorAlpha>();

            if (oldAlpha != null) Object.DestroyImmediate(oldAlpha);

            var alpha = player.gameObject.AddComponent<ActorAlpha>();

            alpha.ResetAlpha();
            alpha.SuppressUntil = Time.time + 0.4f;

            // 挂起淡出：玩家走出遮挡区之前一直保持不透明
            alpha.Suspended = true;
        }

        private void Awake()
        {
            instance = this;
        }

        private void OnDestroy()
        {
            ClearCash();
            zones.Clear();
            if (instance == this) instance = null;
        }

        private static void ClearCash()
        {
            foreach (var kv in actors)
            {
                if (kv.Value != null) kv.Value.ResetAlpha();
            }

            actors.Clear();
        }

        private void Update()
        {
            if (zones.Count == 0) return;

            // ── 玩家 ──
            var player = PlayerController.Instance;

            if (player != null)
            {
                Apply(player.transform, player.Position, player.gameObject);
            }

            // ── 敌人 ──
            var enemies = EnemyAI.Active;

            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];

                if (e == null || !e.IsAlive) continue;

                Apply(e.transform, e.Position, e.gameObject);
            }
        }

        private void Apply(Transform tr, Vector2 pos, GameObject go)
        {
            if (tr == null) return;

            if (!actors.TryGetValue(tr, out var alpha) || alpha == null || alpha.gameObject != go)
            {
                alpha = go.GetComponent<ActorAlpha>();

                if (alpha == null) alpha = go.AddComponent<ActorAlpha>();

                actors[tr] = alpha;
            }

            alpha.SetTarget(IsInside(pos) ? FadedAlpha : 1f);
        }

        /// <summary>点是否落在任意遮挡区内。</summary>
        public static bool IsInside(Vector2 p)
        {
            for (int i = 0; i < zones.Count; i++)
            {
                var r = zones[i];

                if (p.x >= r.xMin && p.x <= r.xMax && p.y >= r.yMin && p.y <= r.yMax) return true;
            }

            return false;
        }
    }

    /// <summary>把一棵子树里的所有 SpriteRenderer 一起做透明度过渡。</summary>
    [DefaultExecutionOrder(2100)]
    public sealed class ActorAlpha : MonoBehaviour
    {
        /// <summary>在这之前忽略遮挡（换图落地用）。</summary>
        public float SuppressUntil;

        /// <summary>被挂起：保持不透明，直到角色走出遮挡区才恢复淡出。</summary>
        public bool Suspended;

        private const float FadeSpeed = 6f;

        private SpriteRenderer[] renderers;
        private Color[] baseColors;
        private float target = 1f;
        private float current = 1f;

        private void EnsureCache()
        {
            if (renderers != null) return;

            renderers = GetComponentsInChildren<SpriteRenderer>(true);
            baseColors = new Color[renderers.Length];

            for (int i = 0; i < renderers.Length; i++)
            {
                baseColors[i] = renderers[i] != null ? renderers[i].color : Color.white;
            }
        }

        public void SetTarget(float alpha)
        {
            float clamped = Mathf.Clamp01(alpha);

            if (Time.time < SuppressUntil)
            {
                target = 1f;
                return;
            }

            if (Suspended)
            {
                if (clamped >= 0.99f)
                {
                    Suspended = false;
                }
                else
                {
                    target = 1f;
                    return;
                }
            }

            target = clamped;
        }

        public void ResetAlpha()
        {
            target = 1f;
            current = 1f;
            ApplyAlpha(1f);
        }

        private void OnDisable()
        {
            // 敌人回池时恢复并清空渲染器缓存，避免复用/新增子渲染器残留透明
            ResetAlpha();
            renderers = null;
            baseColors = null;
        }

        private void LateUpdate()
        {
            if (Mathf.Approximately(current, target)) return;

            current = Mathf.MoveTowards(current, target, FadeSpeed * Time.deltaTime);

            ApplyAlpha(current);
        }

        private void ApplyAlpha(float a)
        {
            EnsureCache();

            if (renderers == null) return;

            for (int i = 0; i < renderers.Length; i++)
            {
                var sr = renderers[i];

                if (sr == null) continue;

                var c = baseColors[i];
                c.a *= a;
                sr.color = c;
            }
        }
    }
}
