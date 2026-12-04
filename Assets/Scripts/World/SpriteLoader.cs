using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 统一读图入口：优先按 Sprite 导入的设置读，没有就按 Texture2D 自己切。
    /// 这样美术只是把 PNG 丢进 Resources，就算没配成 Sprite 也不会白屏。
    /// </summary>
    public static class SpriteLoader
    {
        public static Sprite Load(string path, float pixelsPerUnit)
        {
            return Load(path, pixelsPerUnit, new Vector2(0.5f, 0.5f));
        }

        public static Sprite Load(string path, float pixelsPerUnit, Vector2 pivot)
        {
            return LoadRaw(path, pixelsPerUnit, pivot, false);
        }

        /// <summary>
        /// 强制自己切（忽略 .meta 里的 pivot）——头发要绕肩点转，必须用自定 pivot。
        /// </summary>
        public static Sprite LoadWithPivot(string path, float pixelsPerUnit, Vector2 pivot)
        {
            return LoadRaw(path, pixelsPerUnit, pivot, true);
        }

        private static Sprite LoadRaw(string path, float pixelsPerUnit, Vector2 pivot, bool forceRaw)
        {
            if (string.IsNullOrEmpty(path)) return null;

            if (!forceRaw)
            {
                var s = Resources.Load<Sprite>(path);

                if (s != null) return s;
            }

            var tex = Resources.Load<Texture2D>(path);

            if (tex == null) return null;

            tex.filterMode = FilterMode.Point;

            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), pivot, pixelsPerUnit);
        }
    }
}
