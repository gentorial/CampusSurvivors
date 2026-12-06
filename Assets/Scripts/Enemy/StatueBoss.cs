using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 郭沫若雕像 BOSS：
    ///   技能1「支援弹幕」：120° 扇形 5 发；打中玩家 → 伤害 + 减速 20%（3s）；
    ///                      打中敌人 → 敌人回血 50% + 移速/接触伤害 +20%
    ///   技能2「地砖保护」：每掉 25% 血召唤一批地砖（2/4/6 块），
    ///                      地砖存在时 BOSS 无敌，玩家碰一下销毁一块，全清才解除
    /// </summary>
    public sealed class StatueBoss : BossAttachmentBase
    {
        private const string ArtRoot = "Art/Enemies/Statue/";

        private const float FanDamage = 12f;
        private const float FanRange = 8f;
        private const float FanAngle = 120f;
        private const int FanCount = 5;
        private const float FanSpeed = 3f;

        private Sprite sTile;
        private Sprite sFan;

        private readonly List<GameObject> tiles = new List<GameObject>(8);

        private float nextFan;
        private int summonStage;

        public static void Attach(EnemyAI enemy)
        {
            if (enemy == null || enemy.Config == null || enemy.Config.enemyId != "Enemy_C_BOSS_001") return;
            if (enemy.GetComponent<StatueBoss>() != null) return;

            var fx = enemy.gameObject.AddComponent<StatueBoss>();

            fx.BindBoss(enemy);

            fx.sTile = SpriteLoader.Load(ArtRoot + "statue_tile", 128f);
            fx.sFan = SpriteLoader.Load(ArtRoot + "statue_fan", 128f);
            fx.nextFan = Time.time + 5f;
            Sfx.Play(Sfx.BossStatue, 0.7f, 0.02f);
        }

        /// <summary>回池或销毁时清掉护盾地砖引用并恢复无敌状态，绝不破坏 EnemyAI 的 Visual/Shadow 子节点。</summary>
        protected override void OnBossCleanup()
        {
            tiles.Clear();
            if (boss != null) boss.Invulnerable = false;
        }

        private void Update()
        {
            if (boss == null || !boss.IsAlive) return;

            // 清理已被外部销毁的地砖引用，避免空引用导致永久无敌
            for (int i = tiles.Count - 1; i >= 0; i--)
            {
                if (tiles[i] == null) tiles.RemoveAt(i);
            }

            PruneHazards();

            // 血量里程碑：每掉 25% 召唤地砖
            float ratio = boss.HealthRatio;

            if (summonStage < 3 && ratio <= 0.75f - summonStage * 0.25f)
            {
                SummonTiles(summonStage);
                summonStage++;
            }

            // 地砖存在 → 无敌
            boss.Invulnerable = tiles.Count > 0;

            if (!CanAct()) return;

            float now = Time.time;

            if (now >= nextFan)
            {
                nextFan = now + 7f;
                Fan();
            }
        }

        // ══════════ 技能 1：扇形支援弹幕 ══════════
        private void Fan()
        {
            var player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return;

            Vector2 dir = (player.Position - boss.Position).normalized;
            float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            // 光效（120° 扇形，短时间显示）
            Sfx.Play(Sfx.BossThrow, 0.5f);

            FxKit.PlaySprite(sFan, boss.Position, FanRange,
                new Color(0.8f, 0.95f, 1f, 0.75f), 0.5f, sortingOrder: 725, rotationDeg: baseAngle);

            EnemyProjectile.LaunchFan(
                boss.Position, dir, FanCount, FanAngle, FanSpeed, FanDamage,
                EnemyProjectile.LifetimeForRange(FanRange, FanSpeed),
                new Color(0.75f, 0.9f, 1f), size: 0.5f);
        }

        // ══════════ 技能 2：地砖保护 ══════════
        private void SummonTiles(int stage)
        {
            int count = stage == 0 ? 2 : stage == 1 ? 4 : 6;
            float ringRadius = 4.5f + stage * 1.2f;

            for (int i = 0; i < count; i++)
            {
                float ang = Mathf.PI * 2f * i / count + stage * 0.4f;
                Vector2 desired = boss.Position + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * ringRadius;
                Vector2 at = FindWalkableTileSpot(desired, boss.Position, ang);

                SpawnTile(at);
            }

            Sfx.Play(Sfx.BossSummon, 0.55f);

            MapManager.Instance?.ShowToast("破坏地砖以破除无敌", 2.5f);
        }

        /// <summary>
        /// 保证每一块护盾地砖都落在玩家可抵达的行走区内，复用 MapManager.FindNearestWalkable。
        /// </summary>
        private static Vector2 FindWalkableTileSpot(Vector2 desired, Vector2 origin, float baseAngle)
        {
            return MapManager.FindNearestWalkable(desired, 0.35f, origin, baseAngle);
        }

        private void SpawnTile(Vector2 at)
        {
            var sr = SpawnTrackedSprite("StatueTile", sTile, at, 2.2f, Color.white, 760);
            if (sr == null) return;

            var go = sr.gameObject;
            var tile = go.AddComponent<ProtectTile>();
            tile.Setup(() => tiles.Remove(go));

            tiles.Add(go);
        }
    }

    /// <summary>保护地砖：玩家碰到就碎掉。</summary>
    public sealed class ProtectTile : MonoBehaviour
    {
        private System.Action onBroken;
        private float bornAt;

        public void Setup(System.Action onBreak)
        {
            onBroken = onBreak;
            bornAt = Time.time;
        }

        private void Update()
        {
            // 出生 0.3 秒内不判定，避免召唤瞬间就被踩掉
            if (Time.time - bornAt < 0.3f) return;

            var player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return;

            if ((player.Position - (Vector2)transform.position).sqrMagnitude > 1.3f * 1.3f) return;

            onBroken?.Invoke();

            Sfx.Play(Sfx.BossTileBreak, 0.55f);

            FxKit.Hit(transform.position, new Color(0.75f, 0.9f, 1f), 1.2f);

            Destroy(gameObject);
        }
    }
}