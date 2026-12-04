using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 一次性扩散环：护盾破裂、冰爆这类"某一刻炸开"的表现。
    ///
    /// 【为什么不做成挂件而是走对象池】
    /// 这类特效每次触发都要新建一个对象，如果直接 new 再 Destroy，
    /// 一局下来（尤其护盾破裂很频繁）会产生大量 GC。
    /// 所以和子弹、敌人一样，统一走 ObjectPoolManager。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BurstRing : MonoBehaviour, IPoolable
    {
        private const int SortingOrder = 350;

        private SpriteRenderer sr;

        private float lifeLeft;
        private float totalLife;
        private float startScale;
        private float endScale;
        private Color baseColor;

        /// <summary>在指定位置炸一圈</summary>
        public static void Spawn(Vector2 position, float radius, Color color, float duration = 0.35f)
        {
            var pool = ObjectPoolManager.Instance;

            BurstRing ring;

            if (pool != null)
            {
                ring = pool.Get(() => CreateEmpty(null));
            }
            else
            {
                // 没有池也不能崩：退化成本地实例（下次重开会重建池）
                ring = CreateEmpty(null);
            }

            if (ring == null) return;

            ring.transform.position = new Vector3(position.x, position.y, 0f);

            // 特效美术占位：配置里拖了图就用图，否则用程序化圆环。
            // 这是「后期换美术」的入口 —— 只需要拖图，不用改代码。
            var cfg = GameBootstrap.Instance != null ? GameBootstrap.Instance.Config : null;

            if (ring.sr != null)
            {
                ring.sr.sprite = cfg != null && cfg.vfxRingSprite != null
                    ? cfg.vfxRingSprite
                    : SpriteFactory.Ring;
            }

            ring.baseColor = color;
            ring.totalLife = Mathf.Max(0.05f, duration);
            ring.lifeLeft = ring.totalLife;

            // 从 30% 半径扩散到全尺寸，看起来像"炸开"
            ring.startScale = radius * 2f * 0.3f;
            ring.endScale = radius * 2f;

            ring.transform.localScale = Vector3.one * ring.startScale;

            if (ring.sr != null) ring.sr.color = color;

            ring.gameObject.SetActive(true);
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

        public void OnSpawned()
        {
        }

        public void OnDespawned()
        {
            lifeLeft = 0f;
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

            if (lifeLeft <= 0f)
            {
                var pool = ObjectPoolManager.Instance;

                if (pool != null) pool.Release(this);
                else gameObject.SetActive(false);
            }
        }
    }
}
