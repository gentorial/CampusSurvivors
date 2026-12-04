using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 悬浮武器球：装备了几把武器，玩家周围就飘几个球（最多 4 个）。
    ///
    /// 设计（用户定的方向）：
    ///   · 不做手持 —— 手部姿态四方向太重，改用"武器悬浮在玩家周围"；
    ///   · **装一把出一个**，不是开局就摆 4 个空位；
    ///   · 4 个位置按上、右、下、左（90° 间隔）排，半径 1.15 米，带轻微浮动；
    ///   · 该武器开火时，对应的球沿瞄准方向"后坐"一下再回位，并用一圈细光提示。
    ///
    /// 只是视觉层：开火判定、伤害全在 WeaponController 里，这里不碰。
    /// </summary>
    [DefaultExecutionOrder(1200)]
    public sealed class WeaponOrbitVisual : MonoBehaviour
    {
        private const float Radius = 0.925f;   // 0.74 × 1.25（间隔放大 25%）        // 离身体的距离（世界米）
        private const float BobAmplitude = 0.035f;
        private const float OrbMeters = 0.5f;      // 每颗球统一 0.5 米，不再依赖贴图像素大小
        private const float KickDistance = 0.16f;
        /// <summary>悬浮球的排布方式：绕圈旋转 / 永远躲在身后</summary>
        public enum OrbitMode
        {
            Spin = 0,          // 固定角速度绕圈（当前默认）
            FollowBehind = 1,  // 平滑荡到角色身后
        }

        // 想换回"跟着背后走"，把这里改成 OrbitMode.FollowBehind 就行
        private const OrbitMode Mode = OrbitMode.FollowBehind;

        private const float SpinSpeedDeg = 62f;     // 绕圈速度（度/秒）
        private const float FollowLag = 3.2f;      // 旋转跟随的柔和度
        private const float BodyCenterHeight = 0.82f;   // 球绕的是腰，不是脚底

        private sealed class Orb
        {
            public WeaponConfig Weapon;
            public Transform Root;
            public SpriteRenderer Sr;
            public float AppearT;   // 出现动画进度 0→1
            public float KickT;     // 后坐进度 1→0
            public float Phase;     // 浮动相位
            public float Angle;     // 当前角度（弧度），做平滑用
        }

        private readonly List<Orb> orbs = new List<Orb>(4);

        private PlayerController player;
        private Vector2 behindDir = Vector2.down;   // 角色朝向的反方向（球待在身后）
        private float spinAngle;
        private Vector3 lastPlayerPos;
        private bool hasLastPos;

        /// <summary>链状排布：每颗球的位置，下一颗按它排队。</summary>
        private readonly List<Vector2> rootPos = new List<Vector2>(8);

        /// <summary>链上相邻两颗的间距（世界米）。</summary>
        private const float TrailSpacing = 0.42f;   // 身后一条线的间距（米）

        public static WeaponOrbitVisual Create(PlayerController p)
        {
            if (p == null) return null;

            var go = new GameObject("WeaponOrbit");
            go.transform.SetParent(p.transform, false);

            var comp = go.AddComponent<WeaponOrbitVisual>();
            comp.player = p;

            return comp;
        }

        private void OnEnable()
        {
            WeaponController.Fired += OnWeaponFired;
        }

        private void OnDisable()
        {
            WeaponController.Fired -= OnWeaponFired;
        }

        private void OnWeaponFired(WeaponConfig weapon)
        {
            for (int i = 0; i < orbs.Count; i++)
            {
                if (orbs[i].Weapon == weapon) orbs[i].KickT = 1f;
            }
        }

        private void Update()
        {
            var controller = WeaponController.Instance;

            if (controller == null || player == null) return;

            SyncOrbs(controller);

            float t = Time.time;

            // 角色移动方向 → 球的"身后"基准角
            Vector2 move = Vector2.zero;

            if (hasLastPos) move = (Vector2)(player.transform.position - lastPlayerPos);

            hasLastPos = true;
            lastPlayerPos = player.transform.position;

            if (move.sqrMagnitude > 0.000001f) behindDir = -move.normalized;

            float baseAngle = Mathf.Atan2(behindDir.y, behindDir.x);

            spinAngle = Mathf.Repeat(spinAngle + SpinSpeedDeg * Time.deltaTime, 360f);

            int n = orbs.Count;

            for (int i = 0; i < n; i++)
            {
                var orb = orbs[i];

                if (orb.Root == null) continue;

                orb.AppearT = Mathf.Min(1f, orb.AppearT + Time.deltaTime * 3.2f);

                if (Mode == OrbitMode.Spin)
                {
                    // 固定角速度绕圈，多把武器均分一圈
                    float step = 360f / Mathf.Max(1, n);
                    float target = spinAngle + i * step;

                    orb.Angle = target * Mathf.Deg2Rad;
                }
                else
                {
                    // 多把武器：沿"身后"方向排队（不再左右铺开成扇面）
                    // 第 i 颗球离角色 = Radius + i × TrailSpacing
                    float target = baseAngle;

                    if (orb.Angle == 0f) orb.Angle = target;

                    orb.Angle = Mathf.LerpAngle(orb.Angle * Mathf.Rad2Deg, target * Mathf.Rad2Deg,
                        1f - Mathf.Exp(-FollowLag * Time.deltaTime)) * Mathf.Deg2Rad;
                }

                float bob = Mathf.Sin(t * 2.1f + orb.Phase) * BobAmplitude;

                Vector2 aim = controller.AimDirection;
                if (aim.sqrMagnitude < 0.0001f) aim = -behindDir;

                float kick = orb.KickT * orb.KickT * KickDistance;
                orb.KickT = Mathf.Max(0f, orb.KickT - Time.deltaTime * 4.5f);

                Vector2 dir = new Vector2(Mathf.Cos(orb.Angle), Mathf.Sin(orb.Angle));

                // 第 1 颗贴身，后面每颗再往后退 0.42 米 —— 形成一条尾巴
                float distance = Radius + i * TrailSpacing;

                Vector2 pos = dir * distance + aim * kick + new Vector2(0f, BodyCenterHeight + bob);

                float ease = 1f - (1f - orb.AppearT) * (1f - orb.AppearT);

                orb.Root.localPosition = new Vector3(pos.x, pos.y, 0f);

                float s = FitScale(orb) * ease * (1f + 0.06f * Mathf.Sin(t * 3.4f + orb.Phase));

                orb.Root.localScale = new Vector3(s, s, 1f);

                if (orb.Sr != null)
                {
                    var c = orb.Sr.color;
                    c.a = Mathf.Clamp01(orb.AppearT * 1.6f);
                    orb.Sr.color = c;
                }
            }
        }

        /// <summary>把任意尺寸的贴图统一成 OrbMeters 米（解决"有的球巨大有的很小"）。</summary>
        private static float FitScale(Orb orb)
        {
            if (orb == null || orb.Sr == null || orb.Sr.sprite == null) return OrbMeters;

            var b = orb.Sr.sprite.bounds.size;
            float biggest = Mathf.Max(0.01f, Mathf.Max(b.x, b.y));

            return OrbMeters / biggest;
        }

        /// <summary>武器列表变了就补/删球（装一把出一个）。</summary>
        private void SyncOrbs(WeaponController controller)
        {
            var weapons = controller.Weapons;

            // 删掉已经不在列表里的
            for (int i = orbs.Count - 1; i >= 0; i--)
            {
                bool found = false;

                for (int k = 0; k < weapons.Count; k++)
                {
                    if (weapons[k] != null && weapons[k].Source == orbs[i].Weapon) { found = true; break; }
                }

                if (!found)
                {
                    if (orbs[i].Root != null) Destroy(orbs[i].Root.gameObject);
                    orbs.RemoveAt(i);
                }
            }

            // 补新的
            for (int k = 0; k < weapons.Count && k < 4; k++)
            {
                var rt = weapons[k];

                if (rt == null || rt.Source == null) continue;

                bool exists = false;

                for (int i = 0; i < orbs.Count; i++)
                {
                    if (orbs[i].Weapon == rt.Source) { exists = true; break; }
                }

                if (!exists) SpawnOrb(rt.Source);
            }
        }

        private void SpawnOrb(WeaponConfig weapon)
        {
            var go = new GameObject("Orb_" + weapon.weaponId);
            go.transform.SetParent(transform, false);

            var sr = go.AddComponent<SpriteRenderer>();

            // 环绕类武器：球本身就显示它的环绕体贴图（蜗壳 = 校徽），
            // 否则会出现"球是旧图、场上转的是新图"的错位。
            Sprite orbSprite = weapon.type == WeaponType.Orbit && weapon.orbitSprite != null
                ? weapon.orbitSprite
                : weapon.icon != null ? weapon.icon : weapon.projectileSprite;

            sr.sprite = orbSprite;
            sr.sortingOrder = 990;
            sr.color = new Color(1f, 1f, 1f, 0f);

            var orb = new Orb
            {
                Weapon = weapon,
                Root = go.transform,
                Sr = sr,
                AppearT = 0f,
                KickT = 0f,
                Phase = orbs.Count * 1.7f,
            };

            go.transform.localScale = Vector3.zero;

            orbs.Add(orb);

            // 出现闪光
            if (orbs.Count <= 4) Burst(go.transform, 10);
        }

        private void Burst(Transform parent, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var p = new GameObject("spark");
                p.transform.SetParent(parent, false);

                var sr = p.AddComponent<SpriteRenderer>();
                sr.sprite = SpriteFactory.Square;
                sr.sortingOrder = 991;
                sr.color = new Color(1f, 0.95f, 0.8f, 1f);
                sr.transform.localScale = Vector3.one * 0.06f;

                float ang = Mathf.PI * 2f * i / count;
                p.AddComponent<OrbSpark>().Init(new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 0.5f);
            }
        }
    }

    /// <summary>小球出现时的火花，向外飞一点就消失。</summary>
    public sealed class OrbSpark : MonoBehaviour
    {
        private Vector2 dir;
        private float t;
        private SpriteRenderer sr;

        public void Init(Vector2 direction)
        {
            dir = direction;
            sr = GetComponent<SpriteRenderer>();
        }

        private void Update()
        {
            t += Time.deltaTime;

            float k = Mathf.Clamp01(t / 0.35f);

            transform.localPosition = dir * k;

            if (sr != null)
            {
                var c = sr.color;
                c.a = 1f - k;
                sr.color = c;
            }

            if (k >= 1f) Destroy(gameObject);
        }
    }
}
