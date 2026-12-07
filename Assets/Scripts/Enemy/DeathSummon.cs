using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 「死后召唤低序号同类」的嵌套特性：
    ///   X_A_004 → 死时召 X_A_003
    ///   X_A_003 → 死时召 X_A_002
    ///   X_A_002 → 死时召 X_A_001
    ///   X_A_001 → 到底了，不再召唤
    /// 每往下一层血量/伤害略微衰减，形成"一层层剥开"的观感。
    /// </summary>
    [DefaultExecutionOrder(1500)]
    public sealed class DeathSummon : MonoBehaviour, IEnemyAttachment
    {
        private EnemyAI enemy;
        private string summonId;
        private float hpScale = 0.75f;

        public void OnEnemyDespawn()
        {
            enemy = null;
            summonId = null;
        }

        public static void Attach(EnemyAI e)
        {
            if (e == null || e.Config == null) return;

            var id = e.Config.enemyId;

            // 只给"普通怪"挂：精英/BOSS 不参与这条链
            if (e.Config.rank != EnemyRank.Normal) return;

            // 只给食堂（D 图）小怪：别的图不要套娃
            if (!e.Config.enemyId.StartsWith("Enemy_D_")) return;

            var next = NextLower(id);

            if (next == null) return;

            var comp = e.GetComponent<DeathSummon>();
            if (comp == null) comp = e.gameObject.AddComponent<DeathSummon>();
            comp.enemy = e;
            comp.summonId = next;
        }

        /// <summary>Enemy_X_A_003 → Enemy_X_A_002；到 _001 返回 null。</summary>
        private static string NextLower(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;

            int us = id.LastIndexOf('_');

            if (us < 0 || us + 2 > id.Length) return null;

            // 形如 Enemy_A_A_003：最后一段是三位编号
            string tail = id.Substring(us + 1);

            if (tail.Length < 3 || !int.TryParse(tail, out int num)) return null;
            if (num <= 1) return null;

            return id.Substring(0, us + 1) + (num - 1).ToString("000");
        }

        /// <summary>Die() 里调用：在死亡前把下一层叫出来。</summary>
        public void SummonOnDeath()
        {
            if (enemy == null) return;

            // 只在食堂地图套娃：离开食堂后残留的怪不能把食堂敌人带到别的图
            var mgr = MapManager.Instance;

            if (mgr == null || mgr.CurrentMapId != "canteen") return;

            var spawner = EnemySpawner.Instance;

            if (spawner == null) return;

            Vector2 at = enemy.Position;

            // 稍微往外挪一点，避免完全重叠
            at += Random.insideUnitCircle.normalized * 0.35f;

            bool ok = spawner.SpawnById(summonId, at);

            if (ok && EnemyAI.Active.Count > 0)
            {
                var spawned = EnemyAI.Active[EnemyAI.Active.Count - 1];
                if (spawned != null && spawned.Config != null && spawned.Config.enemyId == summonId)
                {
                    spawned.ApplyHealthScale(hpScale * RunDirector.EndlessHealthScale);
                }
            }

            Debug.Log($"[套娃] {enemy.Config.enemyId} 死亡 → 召唤 {summonId}：{(ok ? "成功" : "失败")}");

            if (ok)
            {
                Sfx.Play(Sfx.BossSummon, 0.35f, 0.1f);

                FxKit.SpriteFx("fx_poison_mist", at, 1.6f, 0.45f, 40f);
            }
        }
    }
}
