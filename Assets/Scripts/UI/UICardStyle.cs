using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>卡片档次：决定底色、描边和文字颜色。</summary>
    public enum CardTier
    {
        Normal = 0,    // 普通：白
        Rare = 1,      // 稀有：绿
        Epic = 2,      // 史诗：紫
        Legendary = 3, // 传说：金
        Core = 4,      // 核心：各自主题背景（冰霜/火焰/雷电/剧毒）
    }

    /// <summary>
    /// 三选一卡片的统一视觉：原画牌面加载 + 轻量化兜底 + 档次文字/边框配色。
    /// 稀有度色板统一委托 UiFlatKit，避免多处维护色值漂移。
    /// </summary>
    public static class UICardStyle
    {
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

        /// <summary>兜底底色调。</summary>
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

        public static Color EdgeColor(CardTier tier) => UiFlatKit.RarityEdgeColor(tier);

        /// <summary>卡面文字一律压在深色蒙版上，统一高亮白保证可读性。</summary>
        public static Color TitleColor(CardTier tier) => Color.white;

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

        /// <summary>核心主题：按名字/类型关键字推断，缺省返回 arcane。</summary>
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

        /// <summary>轻量化直角纯色兜底底图（所有正式牌面均走 Resources/Art/UI/Cards/face_*）。</summary>
        public static Sprite Background(CardTier tier, string theme) => SpriteFactory.Square;

        /// <summary>卡面：优先用美术给的卡牌图（四核心 + 四稀有度），缺失时退回直角纯色兜底。</summary>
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
            return sprite != null ? sprite : SpriteFactory.Square;
        }

        /// <summary>卡背：与同一档次牌面共用贴图，翻面时呈同一张牌旋转。</summary>
        public static Sprite BackSpriteFor(CardTier tier, string theme) => FaceSprite(tier, theme);

        /// <summary>通用卡背（没有对应牌面时兜底）。</summary>
        public static Sprite BackSprite()
        {
            var sprite = Resources.Load<Sprite>("Art/UI/Cards/back");
            return sprite != null ? sprite : SpriteFactory.Square;
        }

        /// <summary>将卡片底图应用到目标 Image。</summary>
        public static void Apply(Image target, CardTier tier, string theme)
        {
            if (target == null) return;

            var face = FaceSprite(tier, theme);
            target.sprite = face;
            target.type = Image.Type.Simple;
            target.color = face == SpriteFactory.Square ? BaseColor(tier) : Color.white;
        }
    }
}
