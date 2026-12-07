using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 传送门表现：按目标地图难度配色的漩涡门 + 漩涡粒子。
    ///
    /// 难度配色（用户定的）：
    ///   1 简单 = 绿 / 2 中等 = 蓝 / 3 困难 = 红
    ///
    /// 门体是同一张绿色漩涡贴图，运行时做**色相旋转**得到蓝/红两种，
    /// 这样不用再出两张美术图，明暗和高光都保留原样。
    ///
    /// 粒子分三种行为：绕门框旋转、从门里往上飘、门面上闪烁，
    /// 全部用加色混合（FxKit 的柔光贴图），叠起来就是"活的漩涡"。
    /// </summary>
    [DefaultExecutionOrder(1200)]
    public sealed class PortalVisual : MonoBehaviour
    {
        private const int SparkCount = 26;

        private SpriteRenderer gate;
        private SpriteRenderer glow;
        private SpriteRenderer core;

        private readonly List<SpriteRenderer> sparks = new List<SpriteRenderer>(SparkCount);
        private readonly List<float> phase = new List<float>(SparkCount);
        private readonly List<float> radius = new List<float>(SparkCount);
        private readonly List<int> kind = new List<int>(SparkCount);

        private Color tierColor;
        private Color hotColor;
        private float gateBaseScale = 1f;

        /// <summary>门贴图整体放大倍率（玩家要求 ×4）。</summary>
        private const float GateArtScale = 4f;

        /// <summary>难度配色：1 绿 / 2 蓝 / 3 红 / 4 紫</summary>
        private static readonly Color[] TierColor =
        {
            new Color(0.42f, 1f, 0.62f, 1f),
            new Color(0.45f, 0.78f, 1f, 1f),
            new Color(1f, 0.45f, 0.42f, 1f),
            new Color(0.78f, 0.44f, 1f, 1f),
        };

        /// <summary>对应的高亮色（粒子外圈、核心光）</summary>
        private static readonly Color[] TierHot =
        {
            new Color(0.86f, 1f, 0.90f, 1f),
            new Color(0.82f, 0.94f, 1f, 1f),
            new Color(1f, 0.86f, 0.78f, 1f),
            new Color(0.94f, 0.82f, 1f, 1f),
        };

        public static void Attach(GameObject go, int tier, string targetMapId)
        {
            if (go == null) return;

            var visual = go.AddComponent<PortalVisual>();
            visual.Build(tier, targetMapId);
        }

        private static Material lockedGateMat;

        private SpriteRenderer lockIcon;
        private SpriteRenderer[] tinted;
        private Color[] tintHome;
        private Material gateDefaultMat;
        private bool gateDefaultMatCaptured;
        private bool locked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            lockedGateMat = null;
        }

        private static Material GetLockedGateMaterial()
        {
            if (lockedGateMat != null) return lockedGateMat;

            var shader = Resources.Load<Shader>("Shaders/SpriteGrayscale");
            if (shader == null) shader = Shader.Find("Campus/SpriteGrayscale");
            if (shader == null) return null;

            lockedGateMat = new Material(shader)
            {
                name = "PortalLockedGrayscale",
                hideFlags = HideFlags.HideAndDontSave,
            };
            lockedGateMat.SetFloat("_GrayAmount", 0.85f);
            return lockedGateMat;
        }

        /// <summary>按进度锁定/解锁这扇门的外观。</summary>
        public void ApplyLock(bool lockedNow)
        {
            if (locked == lockedNow) return;

            locked = lockedNow;

            if (tinted == null)
            {
                tinted = GetComponentsInChildren<SpriteRenderer>(true);
                tintHome = new Color[tinted.Length];

                for (int i = 0; i < tinted.Length; i++)
                {
                    tintHome[i] = tinted[i] != null ? tinted[i].color : Color.white;
                }
            }

            if (gate != null && !gateDefaultMatCaptured)
            {
                gateDefaultMat = gate.sharedMaterial;
                gateDefaultMatCaptured = true;
            }

            Material grayMat = lockedNow ? GetLockedGateMaterial() : null;

            for (int i = 0; i < tinted.Length; i++)
            {
                var sr = tinted[i];

                if (sr == null) continue;

                var c = tintHome[i];

                if (lockedNow)
                {
                    if (sr == gate)
                    {
                        if (grayMat != null)
                        {
                            sr.sharedMaterial = grayMat;
                            sr.color = new Color(0.68f, 0.68f, 0.74f, c.a * 0.88f);
                        }
                        else
                        {
                            sr.color = new Color(0.48f, 0.48f, 0.54f, c.a * 0.82f);
                        }
                    }
                    else if (sr == glow || sr == core)
                    {
                        float grey = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                        sr.color = new Color(grey * 0.25f, grey * 0.25f, grey * 0.30f, c.a * 0.35f);
                    }
                    else
                    {
                        float grey = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                        sr.color = new Color(grey * 0.78f, grey * 0.78f, grey * 0.82f, c.a * 0.90f);
                    }
                }
                else
                {
                    if (sr == gate && gateDefaultMatCaptured)
                    {
                        sr.sharedMaterial = gateDefaultMat;
                    }
                    sr.color = c;
                }
            }

            if (gate != null && lockedNow)
            {
                // 锁定时稳定在完整 4× 基准尺寸（避免首帧锁门卡在 1× 或 BOSS 战锁门停在呼吸变形瞬间）
                gate.transform.localScale = new Vector3(gateBaseScale, gateBaseScale, 1f);
            }

            for (int i = 0; i < sparks.Count; i++)
            {
                if (sparks[i] != null && sparks[i].gameObject.activeSelf == lockedNow)
                {
                    sparks[i].gameObject.SetActive(!lockedNow);
                }
            }

            // 锁图标：居中叠在门体上（避免挂在 y=2.6 时在地图北缘被顶部血条 HUD 裁掉）
            if (lockIcon == null)
            {
                var go = new GameObject("Lock");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 0.25f, 0f);

                lockIcon = go.AddComponent<SpriteRenderer>();
                lockIcon.sprite = Resources.Load<Sprite>("Art/UI/lock");
                lockIcon.sortingOrder = 855;
                lockIcon.color = new Color(1f, 0.85f, 0.35f, 0.95f);

                if (lockIcon.sprite != null)
                {
                    lockIcon.transform.localScale = Vector3.one * 2.4f;
                }
                else
                {
                    // 没美术就用程序化圆环代替，至少能看出"这里有东西"
                    lockIcon.sprite = SpriteFactory.Ring;
                    lockIcon.transform.localScale = Vector3.one * 1.1f;
                }
            }

            if (lockIcon != null) lockIcon.gameObject.SetActive(lockedNow);
        }

        private void Build(int tier, string targetMapId)
        {
            int t = Mathf.Clamp(tier, 1, 4);

            tierColor = TierColor[t - 1];
            hotColor = TierHot[t - 1];

            // 地面光斑
            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(transform, false);

            glow = glowGo.AddComponent<SpriteRenderer>();
            glow.sprite = FxKit.Glow();
            glow.color = new Color(tierColor.r, tierColor.g, tierColor.b, 0.30f);
            glow.sortingOrder = 820;
            glowGo.transform.localScale = new Vector3(4.2f, 2.0f, 1f);
            glowGo.transform.localPosition = new Vector3(0f, -1.05f, 0f);

            var mat = FxKit.Additive();

            if (mat != null) glow.sharedMaterial = mat;

            // 门
            var gateGo = new GameObject("Gate");
            gateGo.transform.SetParent(transform, false);

            gate = gateGo.AddComponent<SpriteRenderer>();
            gate.sprite = GateSpriteFor(t);
            gate.sortingOrder = 840;
            gate.color = (t == 4 && SpriteLoader.Load("Art/Portal/portal_purple", 46f) == null)
                ? new Color(0.84f, 0.56f, 1f, 1f)
                : Color.white;

            if (gate.sprite != null)
            {
                gateGo.transform.localPosition = new Vector3(0f, 0.15f, 0f);
                gateBaseScale = GateArtScale;
                gateGo.transform.localScale = new Vector3(gateBaseScale, gateBaseScale, 1f);
            }

            // 门心：一点加色光晕，让漩涡中间是亮的
            var coreGo = new GameObject("Core");
            coreGo.transform.SetParent(transform, false);

            core = coreGo.AddComponent<SpriteRenderer>();
            core.sprite = FxKit.Glow();
            core.color = new Color(hotColor.r, hotColor.g, hotColor.b, 0.55f);
            core.sortingOrder = 845;
            coreGo.transform.localScale = new Vector3(1.7f, 2.5f, 1f);
            coreGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);

            if (mat != null) core.sharedMaterial = mat;

            // 门顶名牌
            if (!string.IsNullOrEmpty(targetMapId))
            {
                var labelSprite = SpriteLoader.Load("Art/Portal/label_" + targetMapId, 42f);

                if (labelSprite != null)
                {
                    var labelGo = new GameObject("Label");
                    labelGo.transform.SetParent(transform, false);
                    // 名牌高度（玩家指定 2.0 米）
                    labelGo.transform.localPosition = new Vector3(0f, 2.0f, 0f);

                    // 名牌贴图放大倍数（玩家指定 ×3）
                    labelGo.transform.localScale = new Vector3(3f, 3f, 1f);

                    var labelSr = labelGo.AddComponent<SpriteRenderer>();
                    labelSr.sprite = labelSprite;
                    labelSr.sortingOrder = 860;
                    labelSr.color = new Color(1f, 1f, 1f, 0.96f);
                }
            }

            for (int i = 0; i < SparkCount; i++)
            {
                var s = new GameObject("Spark");
                s.transform.SetParent(transform, false);

                var sr = s.AddComponent<SpriteRenderer>();
                sr.sprite = FxKit.Spark();
                sr.sortingOrder = 850;

                if (mat != null) sr.sharedMaterial = mat;

                float size = Random.Range(0.06f, 0.14f);
                s.transform.localScale = new Vector3(size, size, 1f);

                sparks.Add(sr);
                phase.Add(Random.value);
                radius.Add(Random.Range(0.7f, 1.4f));
                kind.Add(i % 3);
            }
        }

        /// <summary>按难度取门体贴图：绿 / 蓝 / 红 / 紫。</summary>
        private static Sprite GateSpriteFor(int tier)
        {
            string name = tier == 1 ? "portal_green"
                : tier == 2 ? "portal_blue"
                : tier == 3 ? "portal_red"
                : "portal_purple";

            var sprite = SpriteLoader.Load("Art/Portal/" + name, 46f);
            if (sprite != null) return sprite;

            if (tier == 4)
            {
                var fallbackBlue = SpriteLoader.Load("Art/Portal/portal_blue", 46f);
                if (fallbackBlue != null) return fallbackBlue;
            }

            return SpriteLoader.Load("Art/Portal/portal_green", 46f);
        }

        private void LateUpdate()
        {
            // 锁定状态下保持去色变灰，不再用亮色动画覆盖
            if (locked)
            {
                for (int i = 0; i < sparks.Count; i++)
                {
                    if (sparks[i] != null && sparks[i].gameObject.activeSelf) sparks[i].gameObject.SetActive(false);
                }
                return;
            }

            for (int i = 0; i < sparks.Count; i++)
            {
                if (sparks[i] != null && !sparks[i].gameObject.activeSelf) sparks[i].gameObject.SetActive(true);
            }

            float t = Time.time;

            if (gate != null)
            {
                float pulse = 1f + Mathf.Sin(t * 1.9f) * 0.045f;

                gate.transform.localScale = new Vector3(
                    gateBaseScale * (1f + Mathf.Sin(t * 1.3f) * 0.025f),
                    gateBaseScale * pulse, 1f);

                var c = gate.color;
                c.a = 0.92f + Mathf.Sin(t * 2.4f) * 0.06f;
                gate.color = c;
            }

            if (glow != null)
            {
                var c = glow.color;
                c.a = 0.20f + Mathf.Abs(Mathf.Sin(t * 1.6f)) * 0.12f;
                glow.color = c;
            }

            if (core != null)
            {
                var c = core.color;
                c.a = 0.40f + Mathf.Sin(t * 2.2f) * 0.16f;
                core.color = c;
            }

            for (int i = 0; i < sparks.Count; i++)
            {
                var sr = sparks[i];

                if (sr == null) continue;

                float p = Mathf.Repeat(t * 0.45f + phase[i], 1f);
                float a;
                float x;
                float y;

                switch (kind[i])
                {
                    case 0: // 绕门框转
                        float ang = t * 1.1f + phase[i] * 6.28f;
                        x = Mathf.Cos(ang) * radius[i] * 0.9f;
                        y = 0.2f + Mathf.Sin(ang) * radius[i] * 1.35f;
                        a = 0.30f + 0.55f * Mathf.Abs(Mathf.Sin(ang));
                        break;

                    case 1: // 从门里往上飘
                        x = Mathf.Sin(t * 1.7f + phase[i] * 7f) * 0.28f;
                        y = -1.1f + p * 3.1f;
                        a = Mathf.Sin(p * Mathf.PI) * 0.95f;
                        break;

                    default: // 门面闪烁
                        x = (phase[i] - 0.5f) * 1.1f;
                        y = 0.1f + Mathf.Sin(t * 2.6f + phase[i] * 10f) * 0.9f;
                        a = 0.25f + 0.55f * Mathf.Abs(Mathf.Sin(t * 3.4f + phase[i] * 6f));
                        break;
                }

                sr.transform.localPosition = new Vector3(x, y, 0f);
                sr.color = Color.Lerp(tierColor, hotColor, Mathf.PingPong(t * 0.6f + phase[i], 1f)) * new Color(1f, 1f, 1f, a);

                float size = 0.05f + a * 0.08f;
                sr.transform.localScale = new Vector3(size, size, 1f);
            }
        }
    }
}
