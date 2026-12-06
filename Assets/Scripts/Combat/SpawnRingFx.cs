using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 出场特效：玩家出现时脚下扩散一圈半透明蓝环 + 柔光（走 SpriteTweenFx 对象池）。
    /// 开局、每次传送落地都会播一次。
    /// </summary>
    public static class SpawnRingFx
    {
        public static void Play(Vector2 position, float radius = 1.1f)
        {
            var ringCol = new Color(0.55f, 0.8f, 1f, 0.85f);
            SpriteTweenFx.Spawn(
                position, UiArt.Ring(),
                ringCol, new Color(ringCol.r, ringCol.g, ringCol.b, 0f),
                radius * 2f, radius * 4.4f, 0.55f,
                sortingOrder: 1350,
                alphaEase: FxEase.OutQuad);

            float glowRadius = radius * 1.1f;
            var glowCol = new Color(0.5f, 0.78f, 1f, 0.35f);
            SpriteTweenFx.Spawn(
                position, UiArt.Glow(),
                glowCol, new Color(glowCol.r, glowCol.g, glowCol.b, 0f),
                glowRadius * 2f, glowRadius * 3.6f, 0.45f,
                sortingOrder: 1340,
                alphaEase: FxEase.OutQuad);
        }
    }
}
