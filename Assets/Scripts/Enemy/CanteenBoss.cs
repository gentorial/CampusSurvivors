using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 食堂阿姨 BOSS 的三套技能（用素材包的贴图）：
    ///   · 召唤：三个金色汤勺法阵 → 各召出一只小怪
    ///   · 热汤：抛出汤弹 → 命中爆炸（峰值/消散）→ 半径 2 油渍持续 5 秒
    ///   · 斩击：前方 120°、半径 3，起手 → 峰值 → 消散 三帧
    /// </summary>
    public sealed class CanteenBoss : MonoBehaviour
    {
        private const string ArtRoot = "Art/Enemies/Canteen/";
        private const string SummonId = "Enemy_D_A_003";     // 面条

        private EnemyAI boss;

        private Sprite sBullet;
        private Sprite sBoomA;
        private Sprite sBoomB;
        private Sprite sOil;
        private Sprite sCircle;
        private Sprite sCast;
        private Sprite sThrow;
        private Sprite sSwing;
        private Sprite sSlashA;
        private Sprite sSlashB;
        private Sprite sSlashC;

        private float nextSkillAt;
        private int pattern;

        public static void Attach(EnemyAI enemy)
        {
            Sfx.Play(Sfx.BossCanteen, 0.7f, 0.02f);

            if (enemy == null || enemy.GetComponent<CanteenBoss>() != null) return;

            var fx = enemy.gameObject.AddComponent<CanteenBoss>();
            fx.boss = enemy;
            fx.Load();
            fx.nextSkillAt = Time.time + 3f;
        }

        private void Load()
        {
            sBullet = SpriteLoader.Load(ArtRoot + "bullet", 100f);
            sBoomA = SpriteLoader.Load(ArtRoot + "boom_a", 100f);
            sBoomB = SpriteLoader.Load(ArtRoot + "boom_b", 100f);
            sOil = SpriteLoader.Load(ArtRoot + "oil", 100f);
            sCircle = SpriteLoader.Load(ArtRoot + "circle", 100f);
            sCast = SpriteLoader.Load(ArtRoot + "cast", 100f);
            sThrow = SpriteLoader.Load(ArtRoot + "throw", 100f);
            sSwing = SpriteLoader.Load(ArtRoot + "swing", 100f);
            sSlashA = SpriteLoader.Load(ArtRoot + "slash_a", 100f);
            sSlashB = SpriteLoader.Load(ArtRoot + "slash_b", 100f);
            sSlashC = SpriteLoader.Load(ArtRoot + "slash_c", 100f);
        }

        private void Update()
        {
            if (boss == null || !boss.IsAlive) return;

            if (Time.time < nextSkillAt) return;

            nextSkillAt = Time.time + 6.5f;

            switch (pattern % 3)
            {
                case 0: StartCoroutine(Summon()); break;
                case 1: StartCoroutine(Soup()); break;
                default: StartCoroutine(Slash()); break;
            }

            pattern++;
        }

        // ══════════════════ 技能 1：召唤 ══════════════════
        private IEnumerator Summon()
        {
            ShowPose(sCast, 0.35f);

            var points = new Vector2[3];
            var player = PlayerController.Instance;
            Vector2 center = boss.Position;

            for (int i = 0; i < 3; i++)
            {
                float ang = Mathf.PI * 2f * i / 3f + Random.Range(-0.2f, 0.2f);
                points[i] = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 4.2f;

                SpawnFx(sCircle, points[i], 3.2f, new Color(1f, 0.85f, 0.35f, 0.95f), 0.9f, 180f);
            }

            yield return new WaitForSeconds(0.75f);

            for (int i = 0; i < 3; i++)
            {
                EnemySpawner.Instance?.SpawnById(SummonId, points[i]);
            }

            yield return null;
        }

        // ══════════════════ 技能 2：热汤 ══════════════════
        private IEnumerator Soup()
        {
            ShowPose(sThrow, 0.35f);

            yield return new WaitForSeconds(0.3f);

            var player = PlayerController.Instance;

            if (player == null) yield break;

            Vector2 dir = (player.Position - boss.Position).normalized;

            var proj = EnemyProjectile.Launch(
                boss.Position, dir, 13f, 16f, 3f, new Color(1f, 0.85f, 0.5f),
                sBullet, 0.9f);

            // 弹体飞行一小段后由我们自己结算爆炸（避免依赖碰撞体）
            yield return new WaitForSeconds(1.2f);

            Vector2 at = proj != null ? (Vector2)proj.transform.position : boss.Position + dir * 4f;

            StartCoroutine(Explode(at));
        }

        private IEnumerator Explode(Vector2 at)
        {
            // 爆炸：峰值 → 消散（半径 1.25）
            SpawnFx(sBoomA, at, 2.5f, Color.white, 0.18f, 0f);
            SpawnFx(sBoomB, at, 3.2f, new Color(1f, 1f, 1f, 0.85f), 0.3f, 0f);

            // 范围伤害
            var buffer = new List<EnemyAI>(8);
            EnemyAI.CollectInRadius(at, 1.25f, buffer);

            // 油渍：半径 2，持续 5 秒
            var oilGo = SpawnFx(sOil, at, 4f, new Color(1f, 0.9f, 0.55f, 0.9f), 5f, 0f);

            if (oilGo != null)
            {
                var zone = oilGo.AddComponent<OilZone>();

                zone.Setup(2f, 5f, 8f, 0.5f);
            }

            yield break;
        }

        // ══════════════════ 技能 3：汤勺斩击 ══════════════════
        private IEnumerator Slash()
        {
            ShowPose(sSwing, 0.35f);

            var player = PlayerController.Instance;

            Vector2 dir = player != null
                ? (player.Position - boss.Position).normalized
                : Vector2.right;

            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            var a = SpawnFx(sSlashA, boss.Position, 6f, new Color(1f, 0.95f, 0.8f, 0.9f), 0.5f, 0f, angle);
            yield return new WaitForSeconds(0.12f);

            var b = SpawnFx(sSlashB, boss.Position, 6f, Color.white, 0.5f, 0f, angle);
            yield return new WaitForSeconds(0.12f);

            var c = SpawnFx(sSlashC, boss.Position, 6f, new Color(1f, 1f, 1f, 0.8f), 0.5f, 0f, angle);

            // 判定：半径 3、120° 扇形
            if (player != null)
            {
                Vector2 d = player.Position - boss.Position;

                if (d.magnitude <= 3f && Vector2.Angle(dir, d) <= 60f)
                {
                    player.TakeDamage(DamageInfo.Create(24f, boss.gameObject, boss.Position));
                }
            }

            if (a != null) Destroy(a, 0.5f);
            if (b != null) Destroy(b, 0.4f);
            if (c != null) Destroy(c, 0.4f);
        }

        // ══════════════════ 通用小工具 ══════════════════
        private void ShowPose(Sprite sprite, float life)
        {
            if (sprite == null) return;

            var go = SpawnFx(sprite, boss.Position, 2.6f, Color.white, life, 0f);
            if (go == null) return;

            var sr = go.GetComponent<SpriteRenderer>();

            // 施法姿态压在敌人下层：否则会“盖”在被召唤的小怪身上，看起来像小怪闪了一下阿姨贴图
            if (sr != null) sr.sortingOrder = 880;
        }

        private static GameObject SpawnFx(Sprite sprite, Vector2 at, float size,
            Color color, float life, float spin, float rotation = 0f)
        {
            if (sprite == null) return null;

            var go = new GameObject("BossFx");
            go.transform.position = new Vector3(at.x, at.y, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = 1450;

            float spriteSize = Mathf.Max(0.01f, sprite.bounds.size.x);
            go.transform.localScale = Vector3.one * (size / spriteSize);

            go.transform.rotation = Quaternion.Euler(0f, 0f, rotation);

            var fade = go.AddComponent<FxFade>();
            fade.Setup(color, life, spin);

            return go;
        }
    }

    /// <summary>一次性特效：淡出（可带旋转）。</summary>
    public sealed class FxFade : MonoBehaviour
    {
        private SpriteRenderer sr;
        private Color baseColor;
        private float life;
        private float spin;
        private float age;

        public void Setup(Color color, float lifetime, float spinSpeed)
        {
            sr = GetComponent<SpriteRenderer>();
            baseColor = color;
            life = Mathf.Max(0.05f, lifetime);
            spin = spinSpeed;
        }

        private void Update()
        {
            age += Time.deltaTime;

            float t = Mathf.Clamp01(age / life);

            if (sr != null)
            {
                var c = baseColor;
                c.a = baseColor.a * (1f - t);
                sr.color = c;
            }

            if (Mathf.Abs(spin) > 0.01f) transform.Rotate(0f, 0f, spin * Time.deltaTime);

            if (t >= 1f) Destroy(gameObject);
        }
    }

    /// <summary>油渍地面：周期性对范围内玩家造成伤害，到时消失。</summary>
    public sealed class OilZone : MonoBehaviour
    {
        private float radius = 2f;
        private float life = 5f;
        private float damage = 8f;
        private float interval = 0.5f;
        private float age;
        private float nextTick;
        private SpriteRenderer sr;
        private Color baseColor;

        public void Setup(float r, float lifetime, float dmg, float tick)
        {
            radius = r;
            life = lifetime;
            damage = dmg;
            interval = tick;

            sr = GetComponent<SpriteRenderer>();
            baseColor = sr != null ? sr.color : Color.white;
        }

        private void Update()
        {
            age += Time.deltaTime;

            if (age >= life)
            {
                Destroy(gameObject);
                return;
            }

            // 最后 1 秒淡出
            if (sr != null)
            {
                var c = baseColor;
                c.a = baseColor.a * Mathf.Clamp01((life - age) / 1f);
                sr.color = c;
            }

            if (Time.time < nextTick) return;

            nextTick = Time.time + interval;

            var player = PlayerController.Instance;

            if (player == null) return;

            if ((player.Position - (Vector2)transform.position).sqrMagnitude <= radius * radius)
            {
                player.TakeDamage(DamageInfo.Create(damage, gameObject, transform.position));
            }
        }
    }
}
