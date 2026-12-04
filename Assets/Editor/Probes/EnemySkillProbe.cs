using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 敌人技能自检：不用进 Play，直接构造敌人并调用 TickSkills。
    ///
    /// 【为什么要用反射直接调私有方法】
    ///  「技能不触发」可能卡在任意一环：注册表没数据、ID 对不上、
    ///  距离门槛没过、权重为 0、前摇没走完……
    ///  光看代码每一条都"看起来对"。把 now 当参数传进去手动推进，
    ///  就能在编辑器里复现整条链路，拿到确定结论。
    /// </summary>
    public static class EnemySkillProbe
    {
        public static void Run()
        {
            // ── 1. 技能注册表 ──
            var skills = LoadAll<SkillConfig>("Assets/Data/Skills");

            SkillLibrary.Clear();
            SkillLibrary.RegisterAll(skills);

            Debug.Log($"[技能自检] 注册技能数 = {SkillLibrary.Count}（资产 {skills.Length} 个）");

            foreach (var s in skills)
            {
                if (s != null) Debug.Log($"[技能自检]   注册：{s.skillId}  shape={s.shape}  trigger={s.trigger}");
            }

            // ── 2. 环境 ──
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Data/GameConfig.asset");

            if (config == null)
            {
                Debug.LogError("[技能自检] 缺少 GameConfig.asset");
                return;
            }

            var pool = ObjectPoolManager.Ensure(null);

            // 编辑器里 AddComponent 不会触发 Awake，Instance 还是空的。
            // 而 EnemyProjectile / GroundSpike / GroundZone 全都在 pool == null 时
            // 静默返回 null —— 技能"执行了但什么都没出现"，正是这个原因。
            // 这里手动补一次，让自检环境接近运行时。
            typeof(ObjectPoolManager)
                .GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)
                .SetValue(null, pool);

            // 玩家：技能是否触发依赖「和玩家的距离」
            var player = PlayerController.Create(config, null, null);

            player.transform.position = Vector3.zero;

            // 同理：PlayerController.Instance 也是在 Awake 里赋值的。
            // 不补这一步，ExecuteSkill 会在 `player == null` 处直接 return，
            // DistanceToPlayer 也会返回 float.MaxValue —— 自检会假报"从未起手"。
            typeof(PlayerController)
                .GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)
                .SetValue(null, player);

            // ── 3. 逐种敌人测试 ──
            var enemies = LoadAll<EnemyConfig>("Assets/Data/Enemies");

            // 召唤技能需要 owner（SpawnById 在 owner == null 时直接 return）。
            // 没有刷怪器的话，「死亡分裂」会被误判成"无产物"。
            var spawner = EnemySpawner.Create(config, enemies, null, null);

            var tick = typeof(EnemyAI).GetMethod("TickSkills", BindingFlags.Instance | BindingFlags.NonPublic);

            var pendingField = typeof(EnemyAI).GetField("pendingSkill", BindingFlags.Instance | BindingFlags.NonPublic);

            var execute = typeof(EnemyAI).GetMethod("ExecuteSkill", BindingFlags.Instance | BindingFlags.NonPublic);

            foreach (var cfg in enemies)
            {
                if (cfg == null) continue;

                if (cfg.skillIds == null || cfg.skillIds.Length == 0)
                {
                    Debug.Log($"[技能自检] {cfg.enemyId}：没有配置技能");
                    continue;
                }

                // 检查每个技能能否查到
                var found = new List<string>();

                for (int i = 0; i < cfg.skillIds.Length; i++)
                {
                    var id = cfg.skillIds[i];

                    var sk = SkillLibrary.Find(id);

                    found.Add(sk == null ? $"{id}=缺失" : $"{id}=OK(权重{cfg.WeightOf(i)}, 死亡{sk.IsOnDeath})");
                }

                // 造一个敌人，放在攻击距离内
                var enemy = EnemyAI.CreateEmpty(null);

                // 距离取「攻击距离」的一半，确保在触发范围内
                float range = cfg.attackRange > 0f ? cfg.attackRange : cfg.aggroRange;

                float dist = Mathf.Clamp(range * 0.5f, 0.5f, 5f);

                enemy.Spawn(cfg, new Vector2(dist, 0f), spawner);

                // 推进若干次，模拟时间流逝
                bool fired = false;
                int firedAt = -1;

                for (int step = 1; step <= 12; step++)
                {
                    float now = step * 0.5f;

                    tick.Invoke(enemy, new object[] { now });

                    var pending = pendingField.GetValue(enemy);

                    // 起手成功会设置冷却或 pendingSkill
                    float cd = (float)typeof(EnemyAI)
                        .GetField("skillCooldownUntil", BindingFlags.Instance | BindingFlags.NonPublic)
                        .GetValue(enemy);

                    if (pending != null || cd > now - 0.001f)
                    {
                        fired = true;
                        firedAt = step;
                        break;
                    }
                }

                Debug.Log(
                    $"[技能自检] {cfg.enemyId}  攻击距离={cfg.attackRange} 索敌={cfg.aggroRange} " +
                    $"测试距离={dist:0.0}m  技能:[{string.Join(", ", found)}]  " +
                    $"→ {(fired ? $"成功起手(第{firedAt}步)" : "★ 从未起手")}");

                // ── 执行阶段：技能起手了，产物到底有没有生成？ ──
                for (int i = 0; i < cfg.skillIds.Length; i++)
                {
                    var sk = SkillLibrary.Find(cfg.skillIds[i]);

                    if (sk == null || sk.IsOnDeath) continue;

                    int projBefore = Object.FindObjectsByType<EnemyProjectile>().Length;
                    int spikeBefore = Object.FindObjectsByType<GroundSpike>().Length;
                    int zoneBefore = Object.FindObjectsByType<GroundZone>().Length;

                    string error = null;

                    try
                    {
                        execute.Invoke(enemy, new object[] { sk, 10f });
                    }
                    catch (System.Exception e)
                    {
                        error = e.InnerException != null ? e.InnerException.Message : e.Message;
                    }

                    // 对象池 SetActive 之后不一定能在同一帧被 FindObjectsOfType 找到，
                    // 所以这里同时看「有新对象」和「执行没抛异常」
                    int projAfter = Object.FindObjectsByType<EnemyProjectile>().Length;
                    int spikeAfter = Object.FindObjectsByType<GroundSpike>().Length;
                    int zoneAfter = Object.FindObjectsByType<GroundZone>().Length;

                    Debug.Log(
                        $"[技能自检]   执行 {sk.skillId}({sk.shape}) → " +
                        $"弹={(projAfter - projBefore)} 地刺={(spikeAfter - spikeBefore)} 区域={(zoneAfter - zoneBefore)} " +
                        (error == null ? "" : $"★异常：{error}"));
                }

                enemy.Recycle();

                // ── 死亡技能：直接打死，看有没有产物 ──
                bool hasDeath = false;

                for (int i = 0; i < cfg.skillIds.Length; i++)
                {
                    var sk = SkillLibrary.Find(cfg.skillIds[i]);

                    if (sk != null && sk.IsOnDeath) hasDeath = true;
                }

                if (!hasDeath) continue;

                var victim = EnemyAI.CreateEmpty(null);

                victim.Spawn(cfg, new Vector2(8f, 8f), spawner);

                int activeBefore = EnemyAI.Active.Count;
                int zoneBefore2 = Object.FindObjectsByType<GroundZone>().Length;

                // 用巨额伤害打死：走的是正常 TakeDamage → Die 链路
                victim.TakeDamage(DamageInfo.Create(999999f, null, victim.Position));

                int activeAfter = EnemyAI.Active.Count;
                int zoneAfter2 = Object.FindObjectsByType<GroundZone>().Length;

                // 净数量会误导：受害者被移除、同时召唤物加入，净数可能不变。
                // 直接列出死亡后场上多了哪些 id。
                var aliveIds = new List<string>();

                for (int i = 0; i < EnemyAI.Active.Count; i++)
                {
                    var e = EnemyAI.Active[i];

                    if (e != null && e.IsAlive && e.Config != null) aliveIds.Add(e.Config.enemyId);
                }

                bool summoned = false;

                for (int i = 0; i < cfg.skillIds.Length; i++)
                {
                    var sk = SkillLibrary.Find(cfg.skillIds[i]);

                    if (sk == null || !sk.IsOnDeath) continue;

                    if (!string.IsNullOrEmpty(sk.summonEnemyId) && aliveIds.Contains(sk.summonEnemyId))
                    {
                        summoned = true;
                    }
                }

                Debug.Log(
                    $"[技能自检]   ★死亡技能 {cfg.enemyId}：死亡后场上 [{string.Join(", ", aliveIds)}] " +
                    $"区域 +{zoneAfter2 - zoneBefore2} " +
                    $"→ {(summoned || zoneAfter2 > zoneBefore2 ? "有产物 ✓" : "★无产物")}");

                victim.Recycle();
            }

            Debug.Log("[技能自检] 完成。");
        }

        private static T[] LoadAll<T>(string folder) where T : Object
        {
            var list = new List<T>();

            foreach (string guid in AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));

                if (asset != null) list.Add(asset);
            }

            return list.ToArray();
        }
    }
}
