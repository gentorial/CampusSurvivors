using System.Collections;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 食堂阿姨 BOSS 的三套技能（用素材包的贴图）：
    ///   · 召唤：三个金色汤勺法阵 → 各召出一只小怪
    ///   · 热汤：抛出汤弹 → 命中爆炸（峰值/消散）→ 半径 2 油渍持续 5 秒
    ///   · 斩击：前方 120°、半径 3，起手 → 峰值 → 消散 三帧
    /// </summary>
    public sealed class CanteenBoss : BossAttachmentBase
    {
        private const string ArtRoot = "Art/Enemies/Canteen/";
        private const string SummonId = "Enemy_D_A_003";     // 面条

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
            if (enemy == null || enemy.Config == null || enemy.Config.enemyId != "Enemy_D_BOSS_001") return;
            if (enemy.GetComponent<CanteenBoss>() != null) return;

            Sfx.Play(Sfx.BossCanteen, 0.7f, 0.02f);

            var fx = enemy.gameObject.AddComponent<CanteenBoss>();
            fx.BindBoss(enemy);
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
            if (!CanAct()) return;

            PruneHazards();

            float now = Time.time;

            if (now < nextSkillAt) return;

            nextSkillAt = now + 6.5f;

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
            Vector2 center = boss.Position;

            for (int i = 0; i < 3; i++)
            {
                float ang = Mathf.PI * 2f * i / 3f + Random.Range(-0.2f, 0.2f);
                Vector2 pt = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 4.2f;
                if (!MapManager.IsWalkable(pt, 0.5f)) pt = center;
                points[i] = pt;

                FxKit.PlaySprite(sCircle, points[i], 3.2f,
                    new Color(1f, 0.85f, 0.35f, 0.95f), 0.9f, sortingOrder: 1450, spinDeg: 180f);
            }

            yield return new WaitForSeconds(0.75f);

            if (boss == null || !boss.IsAlive) yield break;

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

            if (boss == null || !boss.IsAlive || player == null || !player.IsAlive) yield break;

            Vector2 dir = (player.Position - boss.Position).normalized;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;

            var proj = EnemyProjectile.Launch(
                boss.Position, dir, 13f, 16f, 3f, new Color(1f, 0.85f, 0.5f),
                sBullet, 0.9f);
            uint projSpawnId = proj != null ? proj.SpawnId : 0u;

            Vector2 fallback = boss.Position + dir * 4f;

            // 弹体飞行一小段后由我们自己结算爆炸（避免依赖碰撞体）
            yield return new WaitForSeconds(1.2f);

            if (boss == null || !boss.IsAlive) yield break;

            Vector2 at = fallback;
            if (proj != null && proj.gameObject.activeInHierarchy && proj.SpawnId == projSpawnId)
            {
                at = proj.transform.position;
                proj.Recycle();
            }

            StartCoroutine(Explode(at));
        }

        private IEnumerator Explode(Vector2 at)
        {
            // 爆炸：峰值 → 消散（半径 1.25）
            FxKit.PlaySprite(sBoomA, at, 2.5f, Color.white, 0.18f, sortingOrder: 1450);
            FxKit.PlaySprite(sBoomB, at, 3.2f, new Color(1f, 1f, 1f, 0.85f), 0.3f, sortingOrder: 1450);

            // 范围爆炸伤害：对 1.25 米内的玩家造成热汤爆炸伤害
            DamagePlayerInRadius(at, 1.25f, 20f, includePlayerRadius: true);

            // 油渍：半径 2，持续 5 秒（走 GroundZone 对象池并由 Boss 追踪清理）
            var oil = GroundZone.SpawnEnemyHazard(
                at, 2f, 5f, 8f, 0.5f, boss != null ? boss.gameObject : gameObject,
                sOil, new Color(1f, 0.9f, 0.55f, 0.9f),
                sortingOrder: 1450, fadeDuration: 1f);
            TrackHazardZone(oil);

            yield break;
        }

        // ══════════════════ 技能 3：汤勺斩击 ══════════════════
        private IEnumerator Slash()
        {
            ShowPose(sSwing, 0.35f);

            var player = PlayerController.Instance;

            Vector2 dir = player != null && player.IsAlive
                ? (player.Position - boss.Position).normalized
                : Vector2.right;

            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            FxKit.PlaySprite(sSlashA, boss.Position, 6f,
                new Color(1f, 0.95f, 0.8f, 0.9f), 0.5f, sortingOrder: 1450, rotationDeg: angle);
            yield return new WaitForSeconds(0.12f);

            if (boss == null || !boss.IsAlive) yield break;

            FxKit.PlaySprite(sSlashB, boss.Position, 6f,
                Color.white, 0.5f, sortingOrder: 1450, rotationDeg: angle);
            yield return new WaitForSeconds(0.12f);

            if (boss == null || !boss.IsAlive) yield break;

            FxKit.PlaySprite(sSlashC, boss.Position, 6f,
                new Color(1f, 1f, 1f, 0.8f), 0.5f, sortingOrder: 1450, rotationDeg: angle);

            // 判定：半径 3、120° 扇形
            DamagePlayerInCone(boss.Position, dir, 3f, 60f, 24f);
        }

        // ══════════════════ 通用小工具 ══════════════════
        private void ShowPose(Sprite sprite, float life)
        {
            // 施法姿态压在敌人下层：否则会“盖”在被召唤的小怪身上，看起来像小怪闪了一下阿姨贴图
            FxKit.PlaySprite(sprite, boss.Position, 2.6f, Color.white, life, sortingOrder: 880);
        }
    }
}
