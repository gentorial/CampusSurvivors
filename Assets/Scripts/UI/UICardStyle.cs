using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>卡片档次：决定底色、描边和文字颜色。</summary>
    public enum CardTier
    {
        Normal = 0,   // 普通：白
        Rare = 1,     // 稀有：绿
        Epic = 2,     // 史诗：紫
        Legendary = 3,// 传说：金
        Core = 4,     // 核心：各自主题背景（冰霜/火焰/雷电/剧毒）
    }

    /// <summary>
    /// 三选一卡片的统一视觉：底色 / 主题花纹 / 描边 / 文字配色。
    ///
    /// 底色规则（用户指定）：
    ///   普通 = 白，稀有 = 绿，史诗 = 紫，核心 = 各核心自己的主题底图
    ///   （冰核心 = 雪花，火焰 = 火苗，雷电 = 电弧，剧毒 = 气泡）。
    ///
    /// 花纹是**程序化画出来的贴图**，不占美术资源：
    ///   每张卡一个 128×128 的底，四边描边、四角切角、再撒主题图案。
    ///   同一 (档次, 主题) 只生成一次，缓存在字典里。
    /// </summary>
    public static class UICardStyle
    {
        private const int Size = 128;

        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(16);

        public static CardTier FromShop(ShopRarity rarity)
        {
            switch (rarity)
            {
                case ShopRarity.Rare: return CardTier.Rare;
                case ShopRarity.Epic: return CardTier.Epic;
                case ShopRarity.Legendary: return CardTier.Legendary;
                default: return CardTier.Normal;
            }
        }

        /// <summary>底色调（花纹和描边会在它基础上加深/提亮）</summary>
        public static Color BaseColor(CardTier tier)
        {
            switch (tier)
            {
                case CardTier.Rare: return new Color(0.13f, 0.34f, 0.22f, 1f);
                case CardTier.Epic: return new Color(0.26f, 0.15f, 0.40f, 1f);
                case CardTier.Legendary: return new Color(0.40f, 0.27f, 0.08f, 1f);
                case CardTier.Core: return new Color(0.10f, 0.13f, 0.20f, 1f);
                default: return new Color(0.90f, 0.91f, 0.94f, 1f);
            }
        }

        public static Color EdgeColor(CardTier tier)
        {
            switch (tier)
            {
                case CardTier.Rare: return new Color(0.45f, 0.95f, 0.60f, 1f);
                case CardTier.Epic: return new Color(0.74f, 0.52f, 1f, 1f);
                case CardTier.Legendary: return new Color(1f, 0.80f, 0.35f, 1f);
                case CardTier.Core: return new Color(0.70f, 0.86f, 1f, 1f);
                default: return new Color(0.55f, 0.58f, 0.66f, 1f);
            }
        }

        /// <summary>卡片文字主色：白底用深色，深底用浅色</summary>
        public static Color TitleColor(CardTier tier)
        {
            // 卡面文字一律压在深色蒙版上，所以统一用高亮白，保证任何卡面都清楚
            return new Color(1f, 1f, 1f, 1f);
        }

        public static Color BodyColor(CardTier tier)
        {
            switch (tier)
            {
                case CardTier.Normal: return new Color(0.93f, 0.96f, 1f, 1f);
                case CardTier.Rare: return new Color(0.80f, 1f, 0.86f, 1f);
                case CardTier.Epic: return new Color(0.91f, 0.86f, 1f, 1f);
                case CardTier.Legendary: return new Color(1f, 0.93f, 0.72f, 1f);
                default: return new Color(0.88f, 0.95f, 1f, 1f);
            }
        }

        /// <summary>核心主题：按名字/类型关键字猜，猜不到就通用。</summary>
        public static string ThemeOf(string name, ElementType element)
        {
            string n = name ?? string.Empty;

            if (n.Contains("冰") || n.Contains("霜") || n.Contains("雪") || element == ElementType.Frost)
                return "frost";

            if (n.Contains("火") || n.Contains("焰") || n.Contains("燃") || element == ElementType.Fire)
                return "fire";

            if (n.Contains("电") || n.Contains("雷") || element == ElementType.Electric)
                return "electric";

            if (n.Contains("毒") || element == ElementType.Poison)
                return "poison";

            return "arcane";
        }

        /// <summary>拿到（或生成）这张卡的底图。</summary>
        public static Sprite Background(CardTier tier, string theme)
        {
            string key = tier + ":" + (theme ?? "");

            Sprite cached;

            if (Cache.TryGetValue(key, out cached) && cached != null) return cached;

            var sprite = Build(tier, theme);

            Cache[key] = sprite;

            return sprite;
        }

        private static Sprite Build(CardTier tier, string theme)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color baseCol = BaseColor(tier);
            Color edge = EdgeColor(tier);

            var px = new Color[Size * Size];

            // 竖向渐变：上亮下暗，卡看起来是立着的
            for (int y = 0; y < Size; y++)
            {
                float t = y / (float)(Size - 1);
                var c = Color.Lerp(baseCol * 0.82f, baseCol * 1.10f, t);

                for (int x = 0; x < Size; x++) px[y * Size + x] = c;
            }

            // 主题花纹
            if (tier == CardTier.Core) PaintTheme(px, theme);

            // 四周描边 + 四角切角
            for (int i = 0; i < Size; i++)
            {
                Set(px, i, 0, edge);
                Set(px, i, 1, edge);
                Set(px, i, Size - 1, edge);
                Set(px, i, Size - 2, edge);
                Set(px, 0, i, edge);
                Set(px, 1, i, edge);
                Set(px, Size - 1, i, edge);
                Set(px, Size - 2, i, edge);
            }

            for (int k = 0; k < 8; k++)
            {
                for (int i = 0; i < 8 - k; i++)
                {
                    Set(px, i, k, Color.clear);
                    Set(px, Size - 1 - i, k, Color.clear);
                    Set(px, i, Size - 1 - k, Color.clear);
                    Set(px, Size - 1 - i, Size - 1 - k, Color.clear);
                }
            }

            tex.SetPixels(px);
            tex.Apply();

            return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }

        // ── 主题花纹 ──────────────────────────────────────────────

        private static void PaintTheme(Color[] px, string theme)
        {
            switch (theme)
            {
                case "frost": PaintFrost(px); break;
                case "fire": PaintFire(px); break;
                case "electric": PaintElectric(px); break;
                case "poison": PaintPoison(px); break;
                default: PaintArcane(px); break;
            }
        }

        private static void PaintFrost(Color[] px)
        {
            var line = new Color(0.62f, 0.90f, 1f, 0.55f);

            // 六角雪花：三根过中心的轴 + 每臂两片小枝
            for (int a = 0; a < 3; a++)
            {
                float ang = Mathf.PI / 3f * a;

                for (int r = 6; r < 60; r++)
                {
                    for (int w = -1; w <= 1; w++)
                    {
                        int x = 64 + Mathf.RoundToInt(Mathf.Cos(ang) * r - Mathf.Sin(ang) * w * 2f);
                        int y = 64 + Mathf.RoundToInt(Mathf.Sin(ang) * r + Mathf.Cos(ang) * w * 2f);
                        Blend(px, x, y, line);
                    }

                    if (r % 16 == 0)
                    {
                        for (int s = -1; s <= 1; s += 2)
                        {
                            float ba = ang + s * 0.6f;

                            for (int k = 3; k < 10; k++)
                            {
                                int x = 64 + Mathf.RoundToInt(Mathf.Cos(ang) * r + Mathf.Cos(ba) * k);
                                int y = 64 + Mathf.RoundToInt(Mathf.Sin(ang) * r + Mathf.Sin(ba) * k);
                                Blend(px, x, y, line);
                            }
                        }
                    }
                }
            }

            // 散点雪粒
            var dot = new Color(0.85f, 0.96f, 1f, 0.35f);
            Vector2[] dots =
            {
                new Vector2(24, 96), new Vector2(104, 90), new Vector2(30, 34),
                new Vector2(96, 36), new Vector2(66, 108), new Vector2(52, 20),
            };

            for (int i = 0; i < dots.Length; i++)
            {
                for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    if (Mathf.Abs(dx) + Mathf.Abs(dy) <= 2)
                        Blend(px, (int)dots[i].x + dx, (int)dots[i].y + dy, dot);
            }
        }

        private static void PaintFire(Color[] px)
        {
            var outer = new Color(1f, 0.45f, 0.15f, 0.45f);
            var inner = new Color(1f, 0.80f, 0.30f, 0.55f);

            // 三束火苗：底宽顶尖
            for (int f = 0; f < 3; f++)
            {
                int cx = 40 + f * 24;

                for (int y = 8; y < 104; y++)
                {
                    float t = (y - 8) / 96f;
                    int half = Mathf.RoundToInt(26f * (1f - t) * (0.75f + 0.25f * Mathf.Sin(t * 9f + f)));

                    for (int x = cx - half; x <= cx + half; x++)
                        Blend(px, x, y, outer);

                    if (t < 0.55f)
                    {
                        int hi = Mathf.Max(1, half - 6);

                        for (int x = cx - hi; x <= cx + hi; x++)
                            Blend(px, x, y, inner);
                    }
                }
            }
        }

        private static void PaintElectric(Color[] px)
        {
            var bolt = new Color(1f, 0.95f, 0.45f, 0.55f);

            // 两条折线电弧
            int[] seq = { 0, 18, -14, 16, -10, 12 };

            for (int b = 0; b < 2; b++)
            {
                int x = 34 + b * 56;

                for (int y = 70; y < 116; y++)
                {
                    Blend(px, x, y, bolt);
                    Blend(px, x + 1, y, bolt);
                }

                for (int i = 0; i < seq.Length; i++)
                {
                    int y0 = 70 - i * 12;

                    for (int k = 0; k < 12; k++)
                    {
                        int xx = x + Mathf.RoundToInt(seq[i] * k / 12f);
                        Blend(px, xx, y0 - k, bolt);
                        Blend(px, xx + 1, y0 - k, bolt);
                    }

                    x += seq[i];
                }
            }
        }

        private static void PaintPoison(Color[] px)
        {
            var ring = new Color(0.62f, 0.95f, 0.42f, 0.45f);
            var core = new Color(0.78f, 1f, 0.55f, 0.30f);

            Vector2[] bubbles =
            {
                new Vector2(38, 40), new Vector2(64, 74), new Vector2(92, 44),
                new Vector2(50, 100), new Vector2(84, 96), new Vector2(24, 76),
            };

            for (int i = 0; i < bubbles.Length; i++)
            {
                int r = i % 2 == 0 ? 12 : 8;
                int cx = (int)bubbles[i].x;
                int cy = (int)bubbles[i].y;

                for (int y = -r; y <= r; y++)
                for (int x = -r; x <= r; x++)
                {
                    int d = x * x + y * y;

                    if (d <= r * r && d >= (r - 2) * (r - 2)) Blend(px, cx + x, cy + y, ring);
                    else if (d < (r - 2) * (r - 2)) Blend(px, cx + x, cy + y, core);
                }
            }
        }

        private static void PaintArcane(Color[] px)
        {
            var line = new Color(0.78f, 0.72f, 1f, 0.32f);

            // 同心菱形阵
            for (int k = 0; k < 3; k++)
            {
                int r = 34 + k * 18;

                for (int i = -r; i <= r; i++)
                {
                    int yy = 64 + (r - Mathf.Abs(i));
                    Blend(px, 64 + i, yy, line);
                    Blend(px, 64 + i, 64 - (r - Mathf.Abs(i)), line);
                }
            }
        }

        // ── 工具 ─────────────────────────────────────────────────

        private static void Set(Color[] px, int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= Size || y >= Size) return;

            px[y * Size + x] = c;
        }

        private static void Blend(Color[] px, int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= Size || y >= Size) return;

            var b = px[y * Size + x];
            float a = c.a;

            px[y * Size + x] = new Color(
                b.r * (1f - a) + c.r * a,
                b.g * (1f - a) + c.g * a,
                b.b * (1f - a) + c.b * a,
                1f);
        }

        /// <summary>卡面：优先用美术给的卡牌图（四核心 + 四稀有度），没有就退回程序化底。</summary>
        public static Sprite FaceSprite(CardTier tier, string theme)
        {
            string key;

            if (tier == CardTier.Core)
            {
                key = string.IsNullOrEmpty(theme) || theme == "arcane" ? "normal" : theme;
            }
            else
            {
                switch (tier)
                {
                    case CardTier.Rare: key = "rare"; break;
                    case CardTier.Epic: key = "epic"; break;
                    case CardTier.Legendary: key = "legendary"; break;
                    default: key = "normal"; break;
                }
            }

            var sprite = Resources.Load<Sprite>("Art/UI/Cards/face_" + key);

            return sprite != null ? sprite : Background(tier, theme);
        }

        /// <summary>卡背：用同一档次的牌面（美术给的卡牌），翻面时是同一张牌转过来。</summary>
        public static Sprite BackSpriteFor(CardTier tier, string theme)
        {
            return FaceSprite(tier, theme);
        }

        /// <summary>通用卡背（没有对应牌面时兜底）。</summary>
        public static Sprite BackSprite()
        {
            var sprite = Resources.Load<Sprite>("Art/UI/Cards/back");

            return sprite != null ? sprite : Background(CardTier.Epic, null);
        }

        /// <summary>把一张卡片的底图套上去（尺寸/动画由调用方负责）。</summary>
        public static void Apply(Image target, CardTier tier, string theme)
        {
            if (target == null) return;

            target.sprite = Background(tier, theme);
            target.type = Image.Type.Simple;
            target.color = Color.white;
        }
    }
}
