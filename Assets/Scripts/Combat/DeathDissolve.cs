using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 死亡溶解：敌人倒下时原地撒 4~8 个逐渐变淡、边变大的残影 + 碎屑火花 + 扩散细环。
    /// 残影复用敌人自己的贴图并全部走 SpriteTweenFx 对象池。
    /// </summary>
    public static class DeathDissolve
    {
        public static void Play(Vector2 position, Sprite sprite, Color tint,
            int sortingOrder, float scale, float size)
        {
            int ghosts = Mathf.Clamp(Mathf.RoundToInt(size * 6f), 4, 8);
            var startCol = new Color(tint.r, tint.g, tint.b, 0.55f);
            var endCol = new Color(tint.r, tint.g, tint.b, 0f);

            for (int i = 0; i < ghosts; i++)
            {
                float s = Mathf.Max(0.05f, scale) * Random.Range(0.85f, 1.15f);
                float life = 0.45f + Random.Range(0f, 0.25f);
                float grow = Random.Range(0.3f, 0.6f);
                Vector2 dir = Random.insideUnitCircle * (size * 0.35f);

                SpriteTweenFx.Spawn(
                    position, sprite, startCol, endCol,
                    s, s * Mathf.Exp(grow * life), life,
                    sortingOrder: sortingOrder - 1,
                    velocity: dir,
                    alphaEase: FxEase.OutQuad);
            }

            FxKit.Sparks(position, 10, size * 2.2f, new Color(0.9f, 0.9f, 0.8f, 1f),
                new Color(tint.r, tint.g, tint.b, 1f), 0.12f, 0.45f, Vector2.up, 80f);
            FxKit.Ring(position, size * 0.9f, new Color(1f, 1f, 1f, 0.5f),
                new Color(tint.r, tint.g, tint.b, 0.4f), 0.35f);
        }
    }
}
