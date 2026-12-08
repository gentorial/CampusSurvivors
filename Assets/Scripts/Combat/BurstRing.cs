using System;
using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 一次性扩散环：毒状态、感电等地面短促扩散表现（下沉至 GroundLayer、带同屏硬上限与 O(1) 活跃回收）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BurstRing : MonoBehaviour, IPoolable
    {
        private const int SortingOrder = 138;

        private static readonly List<BurstRing> Active = new List<BurstRing>(32);
        private static readonly Func<BurstRing> Factory = () => CreateEmpty(null);

        public static int ActiveCount => Active.Count;

        private static int MaxActive
        {
            get
            {
                switch (FxKit.EffectiveQuality)
                {
                    case VfxQuality.Minimal: return 0;
                    case VfxQuality.Reduced: return 12;
                    default: return 24;
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Active.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle()
        {
            RunLifecycle.RegisterReset(RecycleAllActive);
            RunLifecycle.RegisterTransientCleaner(RecycleAllActive);
        }

        public static void RecycleAllActive()
        {
            while (Active.Count > 0)
            {
                int last = Active.Count - 1;
                var ring = Active[last];
                if (ring != null) ring.Recycle();
                else Active.RemoveAt(last);
            }
        }

        private SpriteRenderer sr;
        private int activeIndex = -1;

        private float lifeLeft;
        private float totalLife;
        private float startScale;
        private float endScale;
        private Color baseColor;

        /// <summary>在指定位置炸一圈（受特效档位与同屏硬上限保护）</summary>
        public static void Spawn(Vector2 position, float radius, Color color, float duration = 0.35f)
        {
            int cap = MaxActive;
            if (cap <= 0 || Active.Count >= cap) return;

            var pool = ObjectPoolManager.Instance;

            BurstRing ring;

            if (pool != null)
            {
                ring = pool.Get(Factory);
            }
            else
            {
                ring = CreateEmpty(null);
            }

            if (ring == null) return;

            ring.transform.position = new Vector3(position.x, position.y, 0f);

            var cfg = GameBootstrap.Instance != null ? GameBootstrap.Instance.Config : null;

            if (ring.sr != null)
            {
                ring.sr.sprite = cfg != null && cfg.vfxRingSprite != null
                    ? cfg.vfxRingSprite
                    : SpriteFactory.Ring;
                ring.sr.sortingOrder = SortingOrder;
            }

            float alphaScale = FxKit.ComputeGroundRingAlphaScale(FxKit.EffectiveQuality, Active.Count, cap);
            var tinted = new Color(color.r, color.g, color.b, color.a * alphaScale);

            ring.baseColor = tinted;
            ring.totalLife = Mathf.Max(0.05f, FxKit.EffectiveQuality == VfxQuality.Reduced ? duration * 0.72f : duration);
            ring.lifeLeft = ring.totalLife;

            ring.startScale = radius * 2f * 0.3f;
            ring.endScale = radius * 2f;

            ring.transform.localScale = Vector3.one * ring.startScale;

            if (ring.sr != null) ring.sr.color = tinted;

            ring.gameObject.SetActive(true);
            ring.RegisterActive();
        }

        private static BurstRing CreateEmpty(Transform parent)
        {
            var go = new GameObject("BurstRing");
            go.transform.SetParent(parent, false);

            var ring = go.AddComponent<BurstRing>();

            ring.sr = SpriteFactory.CreateVisual("Visual", go.transform, SpriteFactory.Ring,
                Color.white, SortingOrder);

            go.SetActive(false);

            return ring;
        }

        private void RegisterActive()
        {
            if (activeIndex >= 0) return;
            activeIndex = Active.Count;
            Active.Add(this);
        }

        private void UnregisterActive()
        {
            if (activeIndex < 0) return;
            int idx = activeIndex;
            activeIndex = -1;
            int last = Active.Count - 1;
            if (idx != last)
            {
                var moved = Active[last];
                Active[idx] = moved;
                if (moved != null) moved.activeIndex = idx;
            }
            Active.RemoveAt(last);
        }

        public void OnSpawned()
        {
        }

        public void OnDespawned()
        {
            UnregisterActive();
            lifeLeft = 0f;
        }

        private void OnDestroy()
        {
            UnregisterActive();
        }

        private void Recycle()
        {
            UnregisterActive();
            lifeLeft = 0f;

            var pool = ObjectPoolManager.Instance;
            if (pool != null) pool.Release(this);
            else gameObject.SetActive(false);
        }

        private void Update()
        {
            if (lifeLeft <= 0f) return;

            lifeLeft -= Time.deltaTime;

            float t = totalLife > 0f ? 1f - Mathf.Clamp01(lifeLeft / totalLife) : 1f;

            // 半径用 ease-out：一开始冲得快，收尾很慢，观感上更像冲击波
            float eased = 1f - (1f - t) * (1f - t);

            transform.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, eased);

            if (sr != null)
            {
                var c = baseColor;
                c.a = baseColor.a * (1f - t);
                sr.color = c;
            }

            if (lifeLeft <= 0f) Recycle();
        }
    }
}
