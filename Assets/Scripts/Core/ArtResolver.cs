using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 美术解析：有自定义贴图就用，没有就退回 SpriteFactory 的程序化占位图。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么要有这一层，而不是到处写 sprite = config.sprite ?? Circle】
    ///
    ///  1. 空引用检查只写一个地方。
    ///     上一版工程就是 sprite 字段为 null，代码只改颜色不赋图，
    ///     敌人永远隐形且没有任何报错 —— 这种问题只能从源头堵住。
    ///
    ///  2. 「有图 / 没图」的视觉宽度不一样。
    ///     占位图是纯白 32×32，靠 color 染色；
    ///     真美术图自带颜色，不应该再被染色（否则会被染成一片红）。
    ///     这个差异如果散落在每个调用点，改起来必然漏。
    ///
    ///  3. 以后加「图集 / 序列帧 / 换装」只要改这一层。
    ///
    /// 【约定】
    ///  · 有贴图：不再用 tint 染色（tint 传白色，保留原图颜色）
    ///  · 无贴图：用占位图形 + tint 染色
    ///  染色逻辑统一在 Apply() 里，调用方不需要判断。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public static class ArtResolver
    {
        /// <summary>
        /// 给 SpriteRenderer 套上美术：有图用图，没图用占位。
        /// </summary>
        /// <param name="sr">目标渲染器，null 时直接返回</param>
        /// <param name="customSprite">美术贴图，可为 null</param>
        /// <param name="fallback">占位图形（Square / Circle / Diamond ...）</param>
        /// <param name="tint">占位图的颜色；有贴图时会被忽略</param>
        /// <param name="sortingOrder">渲染层级</param>
        public static void Apply(
            SpriteRenderer sr,
            Sprite customSprite,
            Sprite fallback,
            Color tint,
            int sortingOrder)
        {
            if (sr == null) return;

            bool hasArt = customSprite != null;

            // 有贴图就必须用贴图；没贴图才用占位。
            // fallback 理论上不会是 null（SpriteFactory 会兜底），
            // 但这里还是防一手：连占位都没有的话，至少别崩。
            Sprite use = hasArt ? customSprite : (fallback != null ? fallback : SpriteFactory.Square);

            sr.sprite = use;

            // 有美术图时保留原色；占位图必须染色，否则全是白的
            sr.color = hasArt ? Color.white : tint;

            sr.sortingOrder = sortingOrder;
        }

        /// <summary>
        /// 按实体的「物理尺寸（米）」设置缩放。
        ///
        /// 不管贴图是 32px 还是 512px，只要知道它代表多少米，
        /// 就按 sprite.bounds 反算出缩放 —— 美工不需要关心 PPU 对不对。
        /// 这是换美术时最容易踩的坑：图直接拖进来没调 PPU，结果大小全乱。
        /// </summary>
        public static void FitToSize(SpriteRenderer sr, float sizeMeters)
        {
            if (sr == null || sr.sprite == null) return;

            Vector2 spriteSize = sr.sprite.bounds.size;

            if (spriteSize.x <= 0.0001f || spriteSize.y <= 0.0001f) return;

            // 用两者的较大边缘做基准，保证贴图完整落在 sizeMeters 的方框里
            float scale = sizeMeters / Mathf.Max(spriteSize.x, spriteSize.y);

            sr.transform.localScale = Vector3.one * scale;
        }

        /// <summary>是否为占位美术（给编辑器自检用）</summary>
        public static bool IsPlaceholder(Sprite customSprite) => customSprite == null;
    }
}
