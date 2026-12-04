using System.Collections;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 鸽王（水上报告厅 BOSS）：
    ///   技能1「水弹」：从地图左右边缘各发 3 排全屏水弹（可被近战/喷泉摧毁）
    ///   技能2「声波」：以自身为圆心的环形扩散，3 次、间隔 0.5s
    /// </summary>
    public sealed class PigeonBoss : MonoBehaviour
    {
        private const string ArtRoot = "Art/Enemies/Pigeon/";
        private const float WaterBulletSpeed = 4f;
        private const float WaterBulletSize = 0.5f;

        private EnemyAI boss;
        private Sprite sBullet;
        private Sprite sWave;

        private float nextWater = 4f;
        private float nextWave = 9f;

        public static void Attach(EnemyAI enemy)
        {
            if (enemy == null || enemy.GetComponent<PigeonBoss>() != null) return;

            var fx = enemy.gameObject.AddComponent<PigeonBoss>();
            if (enemy.Config == null || enemy.Config.enemyId != "Enemy_B_BOSS_001") return;

            fx.boss = enemy;
            fx.sBullet = SpriteLoader.Load(ArtRoot + "pigeon_bullet", 128f);
            fx.sWave = SpriteLoader.Load(ArtRoot + "pigeon_wave", 128f);

            fx.nextWater = Time.time + 4f;
            fx.nextWave = Time.time + 9f;
            Sfx.Play(Sfx.BossPigeon, 0.7f, 0.02f);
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

            if (Time.time >= nextWater)
            {
                nextWater = Time.time + 10f;
                StartCoroutine(WaterSalvo());
            }

            if (Time.time >= nextWave)
            {
                nextWave = Time.time + 12f;
                StartCoroutine(SoundWaves());
            }
        }

        // ══════════ 技能 1：左右各 3 排全屏水弹 ══════════
        private IEnumerator WaterSalvo()
        {
            Sfx.Play(Sfx.BossThrow, 0.5f);

            var map = MapManager.Instance;
            var player = PlayerController.Instance;

            if (map == null || map.CurrentMap == null || player == null) yield break;

            float halfW = map.CurrentMap.WidthMeters * 0.5f;
            float halfH = map.CurrentMap.HeightMeters * 0.5f;

            for (int row = 0; row < 3; row++)
            {
                float y = -halfH + halfH * 2f * (0.2f + row * 0.3f);

                // 左 → 右
                EnemyProjectile.Launch(new Vector2(-halfW + 0.6f, y), Vector2.right,
                    WaterBulletSpeed, 10f, 12f, new Color(0.7f, 0.92f, 1f),
                    sBullet, WaterBulletSize);

                // 右 → 左
                EnemyProjectile.Launch(new Vector2(halfW - 0.6f, y), Vector2.left,
                    WaterBulletSpeed, 10f, 12f, new Color(0.7f, 0.92f, 1f),
                    sBullet, WaterBulletSize);

                yield return new WaitForSeconds(0.35f);
            }
        }

        // ══════════ 技能 2：声波环 3 次 ══════════
        private IEnumerator SoundWaves()
        {
            for (int i = 0; i < 3; i++)
            {
                Sfx.Play(Sfx.BossWave, 0.55f);

                SpawnWave(i);

                yield return new WaitForSeconds(0.5f);
            }
        }

        private void SpawnWave(int index)
        {
            if (sWave == null || boss == null) return;

            var go = new GameObject("SoundWave");
            go.transform.position = boss.Position;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sWave;
            sr.color = new Color(0.6f, 0.88f, 1f, 0.85f);
            sr.sortingOrder = 730;

            var wave = go.AddComponent<ShockWave>();
            wave.Setup(1.2f, 6.5f, 0.65f, 12f, boss.gameObject);
        }

        /// <summary>声波：扩散 + 对玩家造成伤害（同一波只打一次）。</summary>
        public sealed class ShockWave : MonoBehaviour
        {
            private float from;
            private float to;
            private float life;
            private float damage;
            private GameObject source;
            private float age;
            private bool hit;

            public void Setup(float startRadius, float endRadius, float lifetime, float dmg, GameObject src)
            {
                from = startRadius;
                to = endRadius;
                life = Mathf.Max(0.1f, lifetime);
                damage = dmg;
                source = src;
            }

            private void Update()
            {
                age += Time.deltaTime;

                float t = Mathf.Clamp01(age / life);
                float r = Mathf.Lerp(from, to, t);

                transform.localScale = Vector3.one * (r * 2f);

                var sr = GetComponent<SpriteRenderer>();

                if (sr != null)
                {
                    var c = sr.color;
                    c.a = 0.85f * (1f - t);
                    sr.color = c;
                }

                if (!hit && PlayerController.Instance != null)
                {
                    float d = Vector2.Distance(PlayerController.Instance.Position, transform.position);

                    if (d <= r)
                    {
                        hit = true;
                        PlayerController.Instance.TakeDamage(
                            DamageInfo.Create(damage, source, transform.position));
                    }
                }

                if (t >= 1f) Destroy(gameObject);
            }
        }
    }
}