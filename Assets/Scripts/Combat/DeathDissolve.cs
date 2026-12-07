using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 死亡溶解：敌人倒下时原地撒 4~8 个逐渐变淡、边变大的残影 + 碎屑火花 + 扩散细环。
    /// 残影复用敌人自己的贴图并全部走 SpriteTweenFx 对象池。
    /// </summary>
    public static class DeathDissolve
    {
        private static float lastReducedRingTime = -999f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            lastReducedRingTime = -999f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle()
        {
            RunLifecycle.RegisterReset(ResetStatic);
        }

        public static void Play(Vector2 position, Sprite sprite, Color tint,
            int sortingOrder, float scale, float size)
        {
            VfxQuality q = FxKit.EffectiveQuality;
            if (q == VfxQuality.Minimal) return;

            if (q == VfxQuality.Reduced)
            {
                float now = Time.time;
                if (now - lastReducedRingTime >= 0.06f && SpriteTweenFx.LoadRatio < 0.55f)
                {
                    lastReducedRingTime = now;
                    FxKit.GroundRing(position, size * 0.75f, new Color(1f, 1f, 1f, 0.35f),
                        new Color(tint.r, tint.g, tint.b, 0.25f), 0.22f);
                }
                return;
            }

            if (SpriteTweenFx.LoadRatio < 0.60f)
            {
                int ghosts = Mathf.Clamp(Mathf.RoundToInt(size * 3f), 2, 3);
                var startCol = new Color(tint.r, tint.g, tint.b, 0.48f);
                var endCol = new Color(tint.r, tint.g, tint.b, 0f);

                for (int i = 0; i < ghosts; i++)
                {
                    float s = Mathf.Max(0.05f, scale) * Random.Range(0.85f, 1.15f);
                    float life = 0.34f + Random.Range(0f, 0.16f);
                    float grow = Random.Range(0.3f, 0.55f);
                    Vector2 dir = Random.insideUnitCircle * (size * 0.32f);

                    SpriteTweenFx.Spawn(
                        position, sprite, startCol, endCol,
                        s, s * Mathf.Exp(grow * life), life,
                        sortingOrder: sortingOrder - 1,
                        velocity: dir,
                        alphaEase: FxEase.OutQuad);
                }
            }

            FxKit.Sparks(position, 4, size * 2.0f, new Color(0.9f, 0.9f, 0.8f, 1f),
                new Color(tint.r, tint.g, tint.b, 1f), 0.11f, 0.32f, Vector2.up, 80f);
            FxKit.GroundRing(position, size * 0.85f, new Color(1f, 1f, 1f, 0.40f),
                new Color(tint.r, tint.g, tint.b, 0.32f), 0.28f);
        }
    }
}
