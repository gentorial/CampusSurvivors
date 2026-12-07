using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 子弹拖尾 + 命中炸开的小工具（全部走 SpriteTweenFx 对象池）。
    ///
    /// 用淡出残影而不是 TrailRenderer：完全走 SpriteRenderer 同一套排序，不会插到墙后面去。
    /// </summary>
    public static class BulletFx
    {
        private static Sprite ghostSprite;
        private static Sprite shardSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            ghostSprite = null;
            shardSprite = null;
        }

        private static Sprite GhostSprite
        {
            get
            {
                if (ghostSprite == null) ghostSprite = SpriteFactory.Circle;
                return ghostSprite;
            }
        }

        private static Sprite ShardSprite
        {
            get
            {
                if (shardSprite == null) shardSprite = Resources.Load<Sprite>("Art/Bullets/shard");
                return shardSprite != null ? shardSprite : GhostSprite;
            }
        }

        /// <summary>在当前位置留一枚淡出的拖尾残影（精简/极简模式或高负载自动跳过）。</summary>
        public static void Trail(Vector2 position, Sprite sprite, Color color, float size, int order)
        {
            if (FxKit.EffectiveQuality != VfxQuality.Full) return;
            if (SpriteTweenFx.LoadRatio >= 0.45f) return;

            var startCol = new Color(color.r, color.g, color.b, color.a * 0.42f);
            var endCol = new Color(color.r, color.g, color.b, 0f);

            SpriteTweenFx.Spawn(
                position, sprite != null ? sprite : GhostSprite,
                startCol, endCol,
                size, size * 0.55f, 0.14f,
                sortingOrder: order - 1);
        }

        /// <summary>命中时甩出几块贴图碎屑（飞散、旋转、淡出）。</summary>
        public static void Shards(Vector2 position, Color color, float size, int count = 5)
        {
            VfxQuality q = FxKit.EffectiveQuality;
            if (q == VfxQuality.Minimal || SpriteTweenFx.LoadRatio >= 0.65f) return;

            int actual = q == VfxQuality.Reduced ? Mathf.Min(2, Mathf.Max(1, count / 2)) : Mathf.Min(count, 4);
            var sprite = ShardSprite;
            var startCol = Color.Lerp(color, Color.white, 0.35f);
            var endCol = new Color(startCol.r, startCol.g, startCol.b, 0f);

            for (int i = 0; i < actual; i++)
            {
                float s = size * Random.Range(0.28f, 0.55f);
                float ang = Random.Range(0f, Mathf.PI * 2f);
                var vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(2.2f, 4.6f);

                SpriteTweenFx.Spawn(
                    position, sprite, startCol, endCol,
                    s, s, 0.24f,
                    sortingOrder: 1210,
                    velocity: vel, damping: 3.5f,
                    spinDeg: Random.Range(-720f, 720f));
            }
        }

        /// <summary>命中/消失时的一圈淡出闪光 + 少量火花。</summary>
        public static void Burst(Vector2 position, Color color, float size)
        {
            VfxQuality q = FxKit.EffectiveQuality;
            if (q == VfxQuality.Minimal) return;

            if (q == VfxQuality.Reduced)
            {
                if (SpriteTweenFx.LoadRatio < 0.50f)
                {
                    FxKit.Flash(position, Mathf.Max(0.14f, size * 0.6f), new Color(color.r, color.g, color.b, 0.30f), 0.10f);
                }
                return;
            }

            FxKit.Hit(position, color, Mathf.Max(0.45f, size * 1.1f));

            float startScale = size * 2.0f;
            var startCol = new Color(color.r, color.g, color.b, 0.45f);
            var endCol = new Color(color.r, color.g, color.b, 0f);

            SpriteTweenFx.Spawn(
                position, SpriteFactory.Ring, startCol, endCol,
                startScale, startScale * 1.9f, 0.18f,
                sortingOrder: FxKit.GroundRingOrder,
                isRing: true);
        }
    }
}
