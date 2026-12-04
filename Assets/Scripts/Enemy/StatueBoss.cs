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
    public sealed class StatueBoss : MonoBehaviour
    {
        private const string ArtRoot = "Art/Enemies/Statue/";

        private const float FanDamage = 12f;
        private const float FanRange = 8f;
        private const float FanAngle = 120f;
        private const int FanCount = 5;
        private const float FanSpeed = 3f;

        private EnemyAI boss;
        /// <summary>地图上那座雕像本身的贴图（用 Art/Props/statue 或地图遮挡层自带的雕像）。</summary>
        private Sprite mapStatueSprite;

        private Sprite sTile;
        private Sprite sFan;

        private readonly List<GameObject> tiles = new List<GameObject>(8);

        private float nextFan;
        private int summonStage;
        private float lastHpRatio = 1f;

        public static void Attach(EnemyAI enemy)
        {
            if (enemy == null || enemy.GetComponent<StatueBoss>() != null) return;

            var fx = enemy.gameObject.AddComponent<StatueBoss>();
            if (enemy.Config == null || enemy.Config.enemyId != "Enemy_C_BOSS_001") return;

            fx.boss = enemy;
            // 广场那座雕像的美术（抠出来的透明底贴图）
            fx.mapStatueSprite = SpriteLoader.Load("Art/Props/statue_guo", 100f);

            fx.sTile = SpriteLoader.Load(ArtRoot + "statue_tile", 128f);
            fx.sFan = SpriteLoader.Load(ArtRoot + "statue_fan", 128f);
            fx.nextFan = Time.time + 5f;
            Sfx.Play(Sfx.BossStatue, 0.7f, 0.02f);
        }

        /// <summary>销毁时清掉自身创建的特效子物体（如圣遗物/光环/弹幕提示）。</summary>
        private void OnDestroy()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);

                if (child == null) continue;
                if (child.GetComponent<SpriteRenderer>() == null) continue;

                Destroy(child.gameObject);
            }
        }

        private void Update()
        {
            if (boss == null || !boss.IsAlive) return;

            // 血量里程碑：每掉 25% 召唤地砖
            float ratio = boss.HealthRatio;

            if (summonStage < 3 && ratio <= 0.75f - summonStage * 0.25f)
            {
                SummonTiles(summonStage);
                summonStage++;
            }

            lastHpRatio = ratio;

            // 地砖存在 → 无敌
            boss.Invulnerable = tiles.Count > 0;

            if (Time.time >= nextFan)
            {
                nextFan = Time.time + 7f;
                Fan();
            }
        }

        // ══════════ 技能 1：扇形支援弹幕 ══════════
        private void Fan()
        {
            var player = PlayerController.Instance;

            if (player == null) return;

            Vector2 dir = (player.Position - boss.Position).normalized;
            float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            // 光效（120° 扇形，短时间显示）
            Sfx.Play(Sfx.BossThrow, 0.5f);

            ShowFanFx(baseAngle);

            for (int i = 0; i < FanCount; i++)
            {
                float t = FanCount == 1 ? 0.5f : i / (float)(FanCount - 1);
                float ang = baseAngle + Mathf.Lerp(-FanAngle * 0.5f, FanAngle * 0.5f, t);

                Vector2 d = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));

                EnemyProjectile.Launch(
                    boss.Position, d, FanSpeed, FanDamage,
                    FanRange / Mathf.Max(0.1f, FanSpeed),
                    new Color(0.75f, 0.9f, 1f), null, 0.5f);
            }
        }

        private void ShowFanFx(float baseAngle)
        {
            if (sFan == null) return;

            var go = new GameObject("StatueFan");
            go.transform.position = boss.Position;
            go.transform.rotation = Quaternion.Euler(0f, 0f, baseAngle);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sFan;
            sr.color = new Color(0.8f, 0.95f, 1f, 0.75f);
            sr.sortingOrder = 725;

            var size = Mathf.Max(0.01f, Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y));
            go.transform.localScale = Vector3.one * (FanRange / size);

            var fade = go.AddComponent<FxFade>();
            fade.Setup(new Color(0.8f, 0.95f, 1f, 0.75f), 0.5f, 0f);
        }

        // ══════════ 技能 2：地砖保护 ══════════
        private void SummonTiles(int stage)
        {
            int count = stage == 0 ? 2 : stage == 1 ? 4 : 6;

            for (int i = 0; i < count; i++)
            {
                float ang = Mathf.PI * 2f * i / count + stage * 0.4f;
                Vector2 at = boss.Position + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (4.5f + stage * 1.2f);

                SpawnTile(at);
            }

            Sfx.Play(Sfx.BossSummon, 0.55f);

            MapManager.Instance?.ShowToast("破坏地砖以破除无敌", 2.5f);
        }

        private void SpawnTile(Vector2 at)
        {
            if (sTile == null) return;

            var go = new GameObject("StatueTile");
            go.transform.position = new Vector3(at.x, at.y, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sTile;
            sr.sortingOrder = 760;

            float size = Mathf.Max(0.01f, Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y));
            go.transform.localScale = Vector3.one * (2.2f / size);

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

            if (player == null) return;

            if ((player.Position - (Vector2)transform.position).sqrMagnitude > 1.3f * 1.3f) return;

            onBroken?.Invoke();

            Sfx.Play(Sfx.BossTileBreak, 0.55f);

            FxKit.Hit(transform.position, new Color(0.75f, 0.9f, 1f), 1.2f);

            Destroy(gameObject);
        }
    }
}