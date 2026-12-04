using System;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 代码动态生成纯白 Sprite，用 SpriteRenderer.color 染色。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么不读外部图片】
    ///  1. 美术还没出图，代码必须能独立跑
    ///  2. 外部图片会引入「引用是否绑好」这类无法在代码里验证的状态
    ///     —— 上一版项目就是死在这上面：sprite 字段是 null，代码只改颜色不赋图，
    ///        结果敌人永远隐形，而且没有任何报错。
    ///
    /// 【为什么 PPU = 32 且贴图 32×32】
    ///  这样一张精灵正好等于 1 个世界单位，
    ///  之后直接用 transform.localScale = 尺寸(米) 即可，不需要任何换算。
    ///  上一版用 4×4 @ PPU100（0.04 米），每次都要算 scale，还写错过碰撞半径。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public static class SpriteFactory
    {
        private const int Size = 32;
        private const int Ppu = 32;   // 32 像素 / 32 PPU = 1 世界单位

        private static Sprite s_square;
        private static Sprite s_circle;
        private static Sprite s_diamond;
        private static Sprite s_triangle;
        private static Sprite s_ring;

        /// <summary>正方形（玩家、方块敌人）</summary>
        public static Sprite Square
        {
            get
            {
                if (s_square == null) s_square = Build("VS_Square", (x, y) => true);
                return s_square;
            }
        }

        /// <summary>圆形（敌人、子弹）</summary>
        public static Sprite Circle
        {
            get
            {
                if (s_circle == null)
                {
                    float r = Size * 0.5f - 0.5f;
                    s_circle = Build("VS_Circle", (x, y) => Dist(x, y) <= r);
                }

                return s_circle;
            }
        }

        /// <summary>菱形（经验球）</summary>
        public static Sprite Diamond
        {
            get
            {
                if (s_diamond == null)
                {
                    float r = Size * 0.5f - 0.5f;
                    s_diamond = Build("VS_Diamond", (x, y) => Mathf.Abs(x - Size * 0.5f + 0.5f) + Mathf.Abs(y - Size * 0.5f + 0.5f) <= r);
                }

                return s_diamond;
            }
        }

        /// <summary>三角形（朝向指示，预留）</summary>
        public static Sprite Triangle
        {
            get
            {
                if (s_triangle == null)
                {
                    // 朝上的等腰三角形：越往上可以越窄
                    s_triangle = Build("VS_Triangle", (x, y) =>
                    {
                        float cx = Size * 0.5f;
                        float halfWidth = (1f - (float)y / (Size - 1)) * (Size * 0.5f - 1f);
                        return Mathf.Abs(x - cx + 0.5f) <= halfWidth;
                    });
                }

                return s_triangle;
            }
        }

        /// <summary>空心圆环（挥砍范围提示）</summary>
        public static Sprite Ring
        {
            get
            {
                if (s_ring == null)
                {
                    float outer = Size * 0.5f - 0.5f;
                    float inner = outer * 0.72f;
                    s_ring = Build("VS_Ring", (x, y) =>
                    {
                        float d = Dist(x, y);
                        return d <= outer && d >= inner;
                    });
                }

                return s_ring;
            }
        }

        /// <summary>像素到中心的距离</summary>
        private static float Dist(int x, int y)
        {
            float cx = Size * 0.5f - 0.5f;
            float cy = Size * 0.5f - 0.5f;
            float dx = x - cx;
            float dy = y - cy;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>按掩码函数生成一张纯白 Sprite</summary>
        private static Sprite Build(string name, Func<int, int, bool> mask)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = name + "_Tex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,

                // 不参与资源保存，避免污染工程
                hideFlags = HideFlags.HideAndDontSave,
            };

            var pixels = new Color32[Size * Size];

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    // 纯白 + 掩码决定透明度。染色交给 SpriteRenderer.color
                    pixels[y * Size + x] = mask(x, y)
                        ? new Color32(255, 255, 255, 255)
                        : new Color32(255, 255, 255, 0);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            var sprite = Sprite.Create(
                tex,
                new Rect(0, 0, Size, Size),
                new Vector2(0.5f, 0.5f),
                Ppu,
                0,
                SpriteMeshType.FullRect);

            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;

            return sprite;
        }

        /// <summary>
        /// 创建一个带 SpriteRenderer 的表现节点。
        ///
        /// 【逻辑与表现分离】
        ///  所有实体结构都是「根节点(逻辑) + Visual 子节点(纯表现)」。
        ///  这个方法是给 Visual 子节点用的。
        /// </summary>
        public static SpriteRenderer CreateVisual(string name, Transform parent, Sprite sprite, Color color, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;

            // 关键：不设 material。SprueRenderer 默认材质就是无光的，
            // 无论项目用内置管线还是 URP 2D 都能正常显示。
            return sr;
        }
    }
}
