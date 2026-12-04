using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 第一章 BOSS「期中考卷 / 复习」：
    ///   · 大体型、站桩、无敌；每击杀 1 个敌人掉 1% 血
    ///   · 在场期间刷怪间隔 ×0.75
    ///   · 技能 1「包围弹幕」：玩家脚下亮起包围环，16 颗慢速子弹从四周包围
    ///   · 技能 2「怪物增益」：给若干小怪挂增益光环（移速 +50%、攻击频率 +25%，10 秒）
    /// </summary>
    public sealed class ReviewBoss : MonoBehaviour
    {
        private const string ArtRoot = "Art/Enemies/Review/";
        private const string SummonArt = "Art/Enemies/Review/boss";

        private const float RingRadius = 6f;          // 包围环半径
        private const float BulletSpeed = 3f;         // 子弹速度
        private const float BulletRange = 6f;         // 射程
        private const int BulletCount = 16;

        private const float RingInterval = 9f;        // 包围弹幕间隔
        private const float BuffInterval = 12f;       // 增益间隔
        private const float BuffDuration = 10f;
        private const float BuffSpeedMult = 1.5f;     // 移速 +50%
        private const float BuffPowerMult = 1.25f;    // 攻击频率/伤害 +25%

        private static ReviewBoss current;

        private EnemyAI boss;

        private Sprite sRing;
        private Sprite sBuff;

        private float nextRing;
        private float nextBuff;

        private readonly List<GameObject> buffFx = new List<GameObject>(8);

        /// <summary>场上是否有复习 BOSS（刷怪器用它提速）。</summary>
        public static bool Alive => current != null && current.boss != null && current.boss.IsAlive;

        public static void Attach(EnemyAI enemy)
        {
            if (enemy == null) return;

            var fx = enemy.gameObject.GetComponent<ReviewBoss>();

            if (fx == null) fx = enemy.gameObject.AddComponent<ReviewBoss>();

            if (enemy.Config == null || enemy.Config.enemyId != "Enemy_A_BOSS_001") return;

            fx.boss = enemy;

            enemy.IsReviewBoss = true;
            enemy.Invulnerable = true;
            enemy.Stunned = true;

            fx.sRing = SpriteLoader.Load(ArtRoot + "ring", 128f);
            fx.sBuff = SpriteLoader.Load(ArtRoot + "buff", 128f);

            fx.nextRing = Time.time + 5f;
            fx.nextBuff = Time.time + 8f;

            current = fx;

            MapManager.Instance?.ShowToast("岁月如流，转眼到了期中", 4f);
            Sfx.Play(Sfx.BossReview, 0.7f, 0.02f);
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
        }

        /// <summary>击杀一只怪 → BOSS 掉 1%。</summary>
        public static void RegisterKill()
        {
            if (!Alive) return;

            current.boss.ApplyPercentDamage(1f);
        }

        private void Update()
        {
            // 身份校验：不是第一章那只考卷 BOSS 就自毁，
            // 否则池子复用后小怪会继承这套技能。
            if (boss == null || !boss.IsAlive || !boss.IsReviewBoss
                || boss.Config == null || boss.Config.enemyId != "Enemy_A_BOSS_001")
            {
                if (current == this) current = null;

                Destroy(this);
                return;
            }

            if (Time.time >= nextRing)
            {
                nextRing = Time.time + RingInterval;
                StartCoroutine(BurstRing());
            }

            if (Time.time >= nextBuff)
            {
                nextBuff = Time.time + BuffInterval;
                ApplyBuff();
            }

            TickBuffFx();
        }

        // ══════════ 技能 1：包围弹幕 ══════════
        private IEnumerator BurstRing()
        {
            var player = PlayerController.Instance;

            if (player == null) yield break;

            Vector2 center = player.Position;

            // 光效：6 米半径的包围环，淡入 + 收拢
            var go = SpawnFx(sRing, center, RingRadius * 2f, new Color(1f, 0.85f, 0.45f, 0.9f));

            if (go != null)
            {
                var fade = go.AddComponent<FxFade>();
                fade.Setup(new Color(1f, 0.85f, 0.45f, 0.9f), 1.1f, 40f);
            }

            yield return new WaitForSeconds(0.55f);

            // 16 颗子弹：从包围圈向心发射（半径慢慢收缩的感觉）
            for (int i = 0; i < BulletCount; i++)
            {
                float ang = Mathf.PI * 2f * i / BulletCount;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector2 at = center + dir * RingRadius;

                // 稍微朝内偏，形成"包围"而不是"错过"
                Vector2 aim = (center - at).normalized;
                Vector2 launch = Vector2.Lerp(aim, -dir * 0f + aim, 1f);

                EnemyProjectile.Launch(
                    at, launch, BulletSpeed, 10f,
                    BulletRange / Mathf.Max(0.1f, BulletSpeed),
                    new Color(1f, 0.8f, 0.35f), null, 0.45f);
            }
        }

        // ══════════ 技能 2：怪物增益 ══════════
        private void ApplyBuff()
        {
            var list = EnemyAI.Active;
            int applied = 0;

            for (int i = 0; i < list.Count && applied < 5; i++)
            {
                var e = list[i];

                if (e == null || !e.IsAlive) continue;
                if (e == boss) continue;
                if (e.Rank == EnemyRank.Boss) continue;

                e.BuffSpeed(BuffSpeedMult, BuffDuration, BuffPowerMult);

                var fxGo = SpawnFx(sBuff, e.Position, 1.9f, new Color(1f, 0.9f, 0.4f, 0.85f));

                if (fxGo != null)
                {
                    // 跟随被强化的怪
                    var follow = fxGo.AddComponent<BuffAura>();
                    follow.Setup(e.transform, BuffDuration);
                }

                applied++;
            }

            if (applied > 0) MapManager.Instance?.ShowToast("小怪被强化了！", 1.8f);
        }

        private void TickBuffFx()
        {
            for (int i = buffFx.Count - 1; i >= 0; i--)
            {
                if (buffFx[i] == null) buffFx.RemoveAt(i);
            }
        }

        // ══════════ 工具 ══════════
        private GameObject SpawnFx(Sprite sprite, Vector2 at, float size, Color color)
        {
            if (sprite == null) return null;

            var go = new GameObject("ReviewFx");
            go.transform.position = new Vector3(at.x, at.y, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = 740;

            float spriteSize = Mathf.Max(0.01f, Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y));
            go.transform.localScale = Vector3.one * (size / spriteSize);

            buffFx.Add(go);

            return go;
        }
    }

    /// <summary>跟着被强化怪移动的增益光环。</summary>
    public sealed class BuffAura : MonoBehaviour
    {
        private Transform target;
        private float life;
        private float age;
        private SpriteRenderer sr;
        private Color baseColor;

        public void Setup(Transform follow, float duration)
        {
            target = follow;
            life = duration;

            sr = GetComponent<SpriteRenderer>();
            baseColor = sr != null ? sr.color : Color.yellow;
        }

        private void Update()
        {
            if (target == null || age >= life)
            {
                Destroy(gameObject);
                return;
            }

            age += Time.deltaTime;

            transform.position = target.position;

            transform.Rotate(0f, 0f, 120f * Time.deltaTime);

            if (sr != null)
            {
                float pulse = 0.6f + Mathf.Sin(Time.time * 7f) * 0.18f;

                var c = baseColor;
                c.a = Mathf.Min(1f, pulse) * Mathf.Clamp01((life - age) / 1f);
                sr.color = c;
            }
        }
    }
}
