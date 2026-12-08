using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Campus.EditorTests
{
    /// <summary>
    /// 自动化 Bug 复现测试（EditMode 静态/逻辑/配置/几何测试）。
    /// 每条用例按「正确预期行为」断言：FAIL 表示用运行期实测数据确认该 Bug 真实存在。
    /// </summary>
    [TestFixture]
    public class BugVerification_EditModeTests
    {
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static void Expect(List<string> failures, bool condition, string message)
        {
            if (!condition) failures.Add(message);
        }

        [Test]
        public void P0_01_AllFourCores_Tier3Talents_ShouldUnlockAfterTier1()
        {
            var trees = new[]
            {
                DefaultContent.CreateTalentTree(),
                DefaultContent.CreateFireTalentTree(),
                DefaultContent.CreatePoisonTalentTree(),
                DefaultContent.CreateElectricTalentTree(),
            };

            try
            {
                int totalTier3 = 0;
                int unlockedTier3 = 0;

                foreach (var tree in trees)
                {
                    var state = new TalentState(null);
                    state.AddTree(tree);

                    // 完整 4 层树：依次点完前置层（tier 1 & tier 2）后，tier 3 应全部解锁
                    foreach (var n in tree.nodes)
                    {
                        if (n != null && n.tier == 1) state.Invest(n);
                    }

                    foreach (var n in tree.nodes)
                    {
                        if (n != null && n.tier == 2) state.Invest(n);
                    }

                    foreach (var n in tree.nodes)
                    {
                        if (n != null && n.tier == 3)
                        {
                            totalTier3++;
                            if (state.IsUnlocked(n)) unlockedTier3++;
                        }
                    }

                    state.Dispose();
                }

                // 稀疏树兼容验证：缺少 tier=2 节点时，点完 tier=1 仍应直接解锁 tier=3
                var sparse = ScriptableObject.CreateInstance<TalentTreeConfig>();
                try
                {
                    sparse.coreType = TalentCore.Frost;
                    sparse.nodes = new[]
                    {
                        new TalentNode { id = "sp_1", branchIndex = 0, tier = 1, effect = TalentEffect.ColdChance, rankValues = new[] { 0.05f, 0.1f } },
                        new TalentNode { id = "sp_3", branchIndex = 0, tier = 3, effect = TalentEffect.FrostExtraStack, rankValues = new[] { 0.1f, 0.2f } },
                    };
                    var sparseState = new TalentState(null);
                    sparseState.AddTree(sparse);
                    sparseState.Invest(sparse.nodes[0]);
                    Assert.That(sparseState.IsUnlocked(sparse.nodes[1]), Is.True, "缺少 tier=2 的稀疏树在点完 tier=1 后应直接解锁 tier=3。");
                    sparseState.Dispose();
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(sparse);
                }

                Assert.That(unlockedTier3, Is.EqualTo(totalTier3),
                    $"4 个核心共 {totalTier3} 个 3 层天赋，点完前置层后仅解锁 {unlockedTier3} 个。");
            }
            finally
            {
                foreach (var t in trees) UnityEngine.Object.DestroyImmediate(t);
            }
        }

        [Test]
        public void P0_02_NoFrostCore_ShouldNotApplyCold_AndFrostTreeConfigShouldTakeEffect()
        {
            var frostTree = DefaultContent.CreateTalentTree();
            try
            {
                var emptyState = new TalentState(null);
                float coldChanceWithoutCore = emptyState.ColdChance;

                frostTree.coldDuration = 4.5f;
                emptyState.AddTree(frostTree);
                float coldDurationWithCore = emptyState.ColdDuration;

                var failures = new List<string>();
                Expect(failures, Math.Abs(coldChanceWithoutCore) < 0.0001f,
                    $"未装备冰霜核心时 ColdChance 应为 0，实测为 {coldChanceWithoutCore:0.###}（1 级无核心也能冻怪）。");
                Expect(failures, Math.Abs(coldDurationWithCore - frostTree.coldDuration) < 0.01f,
                    $"装备冰霜核心后 ColdDuration 应读取树配置 {frostTree.coldDuration}s，实测为 {coldDurationWithCore}s（this.tree 为 null 忽略了冰核配置）。");
                Assert.That(failures, Is.Empty, string.Join(" | ", failures));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(frostTree);
            }
        }

        [Test]
        public void P0_04_DefaultContent_RegionBCEAndBossHpBuffs_ShouldNotBeOverwritten()
        {
            var enemies = DefaultContent.CreateEnemies();
            try
            {
                var bMob = enemies.First(e => e.enemyId == "Enemy_B_A_001");
                var cMob = enemies.First(e => e.enemyId == "Enemy_C_A_001");
                var bBoss = enemies.First(e => e.enemyId == "Enemy_B_BOSS_001");
                var cBoss = enemies.First(e => e.enemyId == "Enemy_C_BOSS_001");

                var failures = new List<string>();
                Expect(failures, bMob.maxHealth > 130.5f, $"Enemy_B_A_001 maxHealth={bMob.maxHealth}（原基准 130，*1.25=162.5 加成被覆盖）。");
                Expect(failures, cMob.maxHealth > 260.5f, $"Enemy_C_A_001 maxHealth={cMob.maxHealth}（原基准 260，*1.35=351 加成被覆盖）。");
                Expect(failures, bBoss.maxHealth > 4200.5f, $"Enemy_B_BOSS_001 maxHealth={bBoss.maxHealth}（原基准 4200，*1.2=5040 加成被覆盖）。");
                Expect(failures, cBoss.maxHealth > 4800.5f, $"Enemy_C_BOSS_001 maxHealth={cBoss.maxHealth}（原基准 4800，*1.3=6240 加成被覆盖）。");
                Assert.That(failures, Is.Empty, string.Join(" | ", failures));
            }
            finally
            {
                foreach (var e in enemies) if (e != null) UnityEngine.Object.DestroyImmediate(e);
            }
        }

        [Test]
        public void P0_05_PenguinKickSkill_SpeedShouldBeReasonableMetersPerSecond()
        {
            var skills = DefaultContent.CreateSkills();
            try
            {
                var kick = skills.FirstOrDefault(s => s != null && s.skillId == "Enemy_skill_penguin_kick");
                Assert.That(kick, Is.Not.Null, "未找到 Enemy_skill_penguin_kick");
                Assert.That(kick.speed, Is.LessThanOrEqualTo(30f),
                    $"Enemy_skill_penguin_kick.speed = {kick.speed} m/s（未通过 SkillSpeed 换算，0.1s 会冲出 {kick.speed * 0.1f:0.#}m）。");
            }
            finally
            {
                foreach (var s in skills) if (s != null) UnityEngine.Object.DestroyImmediate(s);
            }
        }

        [Test]
        public void P0_20_WaterHallJson_ShouldDefineWaterRegionsForWaterOnlyEnemies()
        {
            var text = Resources.Load<TextAsset>("Maps/water_hall");
            Assert.That(text, Is.Not.Null);
            var data = JsonUtility.FromJson<MapData>(text.text);
            int waterCount = data.water != null ? data.water.Length : 0;

            Assert.That(waterCount, Is.GreaterThan(0),
                $"water_hall.json 中 water 数组长度为 {waterCount}，导致所有 waterOnly 水禽（白鹭、黑天鹅）原地罚站。");
        }

        [Test]
        public void WaterHallElite_BigGoose_ShouldNotBeWaterOnly()
        {
            var enemies = DefaultContent.CreateEnemies();
            try
            {
                var goose = enemies.FirstOrDefault(e => e != null && e.enemyId == "Enemy_B_B_001");
                Assert.That(goose, Is.Not.Null, "未找到 Enemy_B_B_001（大白鹅）");
                Assert.That(goose.waterOnly, Is.False,
                    "大白鹅精英由 RunDirector.SpawnAtRing 刷在陆地可达点，开启 waterOnly 会导致大波次与补刷精英原地罚站。");
            }
            finally
            {
                foreach (var e in enemies) if (e != null) UnityEngine.Object.DestroyImmediate(e);
            }
        }

        [Test]
        public void PickupItem_ScaleMultiplier_StrictlyIncreasesAndApproachesTwo()
        {
            Assert.That(PickupItem.ComputeScaleMultiplier(0), Is.EqualTo(1f));
            Assert.That(PickupItem.ComputeScaleMultiplier(1), Is.EqualTo(1f));

            float prev = PickupItem.ComputeScaleMultiplier(1);
            for (int n = 2; n <= 5000; n++)
            {
                float cur = PickupItem.ComputeScaleMultiplier(n);
                Assert.That(cur, Is.GreaterThan(prev), $"合并 {n} 颗时缩放未严格递增：{prev} -> {cur}");
                Assert.That(cur, Is.LessThan(2f), $"合并 {n} 颗时缩放应严格小于 2：{cur}");
                prev = cur;
            }

            float huge = PickupItem.ComputeScaleMultiplier(1_000_000);
            Assert.That(huge, Is.GreaterThan(1.9999f));
            Assert.That(huge, Is.LessThanOrEqualTo(2f));
            Assert.That(PickupItem.ComputeScaleMultiplier(int.MaxValue), Is.LessThanOrEqualTo(2f));
        }

        [Test]
        public void PickupItem_TryMergeNearby_MergesClosestAndScalesWithoutRecoloring()
        {
            var root = new GameObject("[TestOrbs]");
            try
            {
                PickupItem.ClearAll();

                var near = PickupItem.CreateEmpty(root.transform);
                var far = PickupItem.CreateEmpty(root.transform);
                near.DropResolved(new Vector2(0f, 0f), new Vector2(0f, 0f), 10f);
                far.DropResolved(new Vector2(0.9f, 0f), new Vector2(0.9f, 0f), 20f);

                var nearSr = near.GetComponentInChildren<SpriteRenderer>();
                Color origColor = nearSr.color;
                float origScale = nearSr.transform.localScale.x;
                Assert.That(origScale, Is.EqualTo(PickupItem.BaseVisualScale).Within(0.0001f));

                // 距离 near=0.2m、far=0.7m，应并入更近的 near
                Assert.That(PickupItem.TryMergeNearby(new Vector2(0.2f, 0f), 15f), Is.True);
                Assert.That(near.XpValue, Is.EqualTo(25f).Within(0.001f));
                Assert.That(near.MergeCount, Is.EqualTo(2));
                Assert.That(far.XpValue, Is.EqualTo(20f).Within(0.001f));
                Assert.That(far.MergeCount, Is.EqualTo(1));
                Assert.That(nearSr.color, Is.EqualTo(origColor), "合并后不应改动经验球颜色");
                Assert.That(nearSr.transform.localScale.x, Is.GreaterThan(origScale));
                Assert.That(nearSr.transform.localScale.x, Is.LessThanOrEqualTo(PickupItem.BaseVisualScale * 2f));

                // 超出 MergeRadius 不合并
                Assert.That(PickupItem.TryMergeNearby(new Vector2(5f, 0f), 30f), Is.False);

                // 回池重放后重置为单颗原始大小
                near.OnDespawned();
                near.DropResolved(new Vector2(3f, 0f), new Vector2(3f, 0f), 8f);
                Assert.That(near.MergeCount, Is.EqualTo(1));
                Assert.That(nearSr.transform.localScale.x, Is.EqualTo(PickupItem.BaseVisualScale).Within(0.0001f));
            }
            finally
            {
                PickupItem.ClearAll();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void P1_01_FireBranch2_EmberShouldBeActivatableAfterInvestingBranch2()
        {
            var fireTree = DefaultContent.CreateFireTalentTree();
            try
            {
                var state = new TalentState(null);
                state.AddTree(fireTree);
                foreach (var n in fireTree.nodes.Where(x => x != null && x.branchIndex == 1))
                {
                    state.Invest(n);
                    state.Invest(n);
                }

                var failures = new List<string>();
                Expect(failures, state.HasEmber, "点满火系分支2（余烬催化）后 HasEmber 仍为 false，余烬永远无法生成。");
                Expect(failures, state.EmberMaxStacks > 0, $"点满火系分支2后 EmberMaxStacks={state.EmberMaxStacks}。");
                Assert.That(failures, Is.Empty, string.Join(" | ", failures));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(fireTree);
            }
        }

        [Test]
        public void P1_02_FreezeExplosion_BossAndEliteRatios_ShouldNotBeCorruptedByRankCollapse()
        {
            var frostTree = DefaultContent.CreateTalentTree();
            try
            {
                var state = new TalentState(null);
                state.AddTree(frostTree);
                var node = frostTree.nodes.First(n => n != null && n.effect == TalentEffect.FreezeExplosion);
                foreach (var prereq in frostTree.nodes
                    .Where(n => n != null && n.branchIndex == node.branchIndex && n.tier < node.tier)
                    .OrderBy(n => n.tier))
                {
                    state.Invest(prereq);
                }
                state.Invest(node);
                float r1Normal = state.FreezeExplosionRatioFor(EnemyRank.Normal);
                float r1Elite = state.FreezeExplosionRatioFor(EnemyRank.Elite);
                float r1Boss = state.FreezeExplosionRatioFor(EnemyRank.Boss);

                state.Invest(node);
                float maxNormal = state.FreezeExplosionRatioFor(EnemyRank.Normal);
                float maxElite = state.FreezeExplosionRatioFor(EnemyRank.Elite);
                float maxBoss = state.FreezeExplosionRatioFor(EnemyRank.Boss);

                var failures = new List<string>();
                Expect(failures, Math.Abs(r1Normal - 0.30f) < 0.001f, $"1 级普通冰爆预期 0.30，实测 {r1Normal}。");
                Expect(failures, Math.Abs(r1Elite - 0f) < 0.001f, $"1 级精英冰爆预期 0，实测 {r1Elite}。");
                Expect(failures, Math.Abs(r1Boss - 0f) < 0.001f, $"1 级 Boss 冰爆预期 0，实测 {r1Boss}。");
                Expect(failures, Math.Abs(maxNormal - 0.35f) < 0.001f, $"满级普通冰爆预期 0.35，实测 {maxNormal}。");
                Expect(failures, Math.Abs(maxElite - 0.20f) < 0.001f, $"满级精英冰爆预期 0.20，实测 {maxElite}。");
                Expect(failures, Math.Abs(maxBoss - 0.05f) < 0.001f, $"满级 Boss 冰爆预期 0.05，实测 {maxBoss}。");
                Assert.That(failures, Is.Empty, string.Join(" | ", failures));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(frostTree);
            }
        }

        [Test]
        public void P1_06_ReviewBoss_BurstRingBullets_ShouldReachRingCenter()
        {
            var t = typeof(ReviewBoss);
            float bulletRange = (float)t.GetField("BulletRange", AnyStatic).GetValue(null);
            float bulletSpeed = (float)t.GetField("BulletSpeed", AnyStatic).GetValue(null);
            float lifeTime = ReviewBoss.BurstRingBulletLifetime();
            float actualDistance = (bulletSpeed * 0.75f) * lifeTime;

            Assert.That(actualDistance, Is.GreaterThanOrEqualTo(bulletRange - 0.1f),
                $"ReviewBoss 弹幕环半径 {bulletRange}m，因 EnemyProjectile 0.75x 减速，实际只飞 {actualDistance:0.##}m 即消失，打不到圈心。");
        }

        [Test]
        public void P1_09_DiagSplitShader_ShouldUseSameDiagonalSlopeOnBothHalves()
        {
            string shaderPath = Path.Combine(Application.dataPath, "Resources/Shaders/DiagSplit.shader");
            string src = File.ReadAllText(shaderPath);

            bool hasOppositeSlopeBug = src.Contains("uv.x + _Dir * uv.y * _Slope");
            Assert.That(hasOppositeSlopeBug, Is.False,
                "DiagSplit.shader 第 80 行包含 `uv.x + _Dir * uv.y * _Slope`，导致左右两半沿互相垂直的对角线切割并重叠。");
        }

        [Test]
        public void P2_01_WeaponPartConfig_ZeroXpPerHit_ShouldNotAppendZeroXpText()
        {
            var part = ScriptableObject.CreateInstance<WeaponPartConfig>();
            try
            {
                part.xpPerHit = 0f;
                part.description = "";

                string text = part.BuildEffectText();
                Assert.That(text, Does.Not.Contain("获得0经验"),
                    $"xpPerHit=0 时 BuildEffectText() 错误拼接了无效文案：「{text}」。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(part);
            }
        }

        [Test]
        public void P2_02_PortalVisual_LockIconResource_ShouldExist()
        {
            var sprite = Resources.Load<Sprite>("Art/UI/lock");
            Assert.That(sprite, Is.Not.Null,
                "PortalVisual 请求 Resources/Art/UI/lock，但 Assets/Resources/Art/UI/ 下不存在 lock 贴图。");
        }

        [Test]
        public void P3_01_DefaultContent_CreateSkills_ShouldNotContainNullHole()
        {
            var skills = DefaultContent.CreateSkills();
            try
            {
                int nullIdx = Array.FindIndex(skills, s => s == null);
            Assert.That(nullIdx, Is.EqualTo(-1),
                $"DefaultContent.CreateSkills() 在下标 {nullIdx} 存在空槽 null。");
            }
            finally
            {
                foreach (var s in skills) if (s != null) UnityEngine.Object.DestroyImmediate(s);
            }
        }

        [Test]
        public void Audit_C1_DamageCalculator_SplitsPhysicalAndElementalBonuses()
        {
            var info = DamageInfo.Create(100f, null, Vector2.zero);
            info.FrostPortion = 0.4f;
            info.ElectricPortion = 0.2f;

            // 物理段 40 * (1 + 0.5) = 60；冰段 40 * (1 + 1.0) = 80；雷段 20 * (1 + 1.0) * (1 + 0.15) = 46 => 186
            float total = DamageCalculator.Total(
                in info, defense: 0f, physicalResist: 0f, elementResist: 0f,
                armorPierce: 0f, physicalBonus: 0.5f, elementalBonus: 1.0f, electricAmp: 0.15f);
            Assert.That(total, Is.EqualTo(186f).Within(0.01f));

            // 4 核占比总和超过 100% 时正确归一化
            var quad = DamageInfo.Create(100f, null, Vector2.zero);
            quad.FrostPortion = 0.5f;
            quad.FirePortion = 0.5f;
            quad.PoisonPortion = 0.5f;
            quad.ElectricPortion = 0.5f;
            DamageCalculator.NormalizePortions(in quad, out float fp, out float fip, out float pp, out float ep, out float sum);
            Assert.That(sum, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(ep, Is.EqualTo(0.25f).Within(0.0001f));
        }

        [Test]
        public void Audit_H1_SportsField_GoalZones_AlignWithLeftRightGoalsAndTriggerBeforeWall()
        {
            var asset = Resources.Load<TextAsset>("Maps/sports_field");
            Assert.That(asset, Is.Not.Null);
            var data = JsonUtility.FromJson<MapData>(asset.text);
            Assert.That(data.goalZones, Is.Not.Null);
            Assert.That(data.goalZones.Length, Is.EqualTo(2));

            try
            {
                MapCollision.Rebuild(data, MapCollision.DefaultReachRadius);

                var left = data.goalZones.First(g => g.Center.x < 0f);
                var right = data.goalZones.First(g => g.Center.x > 0f);
                Assert.That(left.Center.x, Is.InRange(-12.5f, -10.5f));
                Assert.That(right.Center.x, Is.InRange(10.5f, 12.5f));
                Assert.That(Mathf.Abs(left.Center.y), Is.LessThan(1.5f));
                Assert.That(Mathf.Abs(right.Center.y), Is.LessThan(1.5f));

                // 模拟 SoccerBoss（半径 0.8，HitGoal 外扩 0.8）从球场中央向左右球门直线冲刺，必须先触发进球再撞墙
                bool leftHitBeforeWall = false;
                for (float x = 0f; x >= -13f; x -= 0.1f)
                {
                    var p = new Vector2(x, 0f);
                    bool inGoal = Mathf.Abs(p.x - left.Center.x) <= left.w * 0.5f + 0.8f
                        && Mathf.Abs(p.y - left.Center.y) <= left.h * 0.5f + 0.8f;
                    if (inGoal) { leftHitBeforeWall = true; break; }
                    if (!MapCollision.IsWalkable(p, 0.8f, true)) break;
                }

                bool rightHitBeforeWall = false;
                for (float x = 0f; x <= 13f; x += 0.1f)
                {
                    var p = new Vector2(x, 0f);
                    bool inGoal = Mathf.Abs(p.x - right.Center.x) <= right.w * 0.5f + 0.8f
                        && Mathf.Abs(p.y - right.Center.y) <= right.h * 0.5f + 0.8f;
                    if (inGoal) { rightHitBeforeWall = true; break; }
                    if (!MapCollision.IsWalkable(p, 0.8f, true)) break;
                }

                Assert.That(leftHitBeforeWall, Is.True, "向左侧球门冲刺应先命中 goalZone 再撞球门墙");
                Assert.That(rightHitBeforeWall, Is.True, "向右侧球门冲刺应先命中 goalZone 再撞球门墙");
            }
            finally
            {
                MapCollision.Clear();
            }
        }

        [Test]
        public void Audit_H2_ObjectPool_Prewarm_CreatesDistinctInstances()
        {
            var host = new GameObject("[TestPoolHost]");
            try
            {
                var pool = host.AddComponent<ObjectPoolManager>();
                int created = 0;
                pool.Prewarm(() =>
                {
                    created++;
                    var g = new GameObject("PooledDummy_" + created);
                    return g.AddComponent<SpriteRenderer>();
                }, 8);

                Assert.That(created, Is.EqualTo(8), "Prewarm(8) 应实际创建 8 个独立实例而非反复弹出归还同 1 个。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Audit_H7_M6_L1_L2_FireFrostPoisonTalentsAndEndlessWeaponCap()
        {
            var fire = DefaultContent.CreateFireTalentTree();
            var frost = DefaultContent.CreateTalentTree();
            var poison = DefaultContent.CreatePoisonTalentTree();
            try
            {
                var fs = new TalentState(null);
                fs.AddTree(fire);
                foreach (var n in fire.nodes) { fs.Invest(n); fs.Invest(n); }
                Assert.That(fs.BurnDurationSeconds, Is.EqualTo(5f).Within(0.01f), "fire_1_2 满级持续时间应为 3+2=5s");
                Assert.That(fs.BurnDamagePerSecond, Is.EqualTo(7f).Within(0.01f), "fire_1_2 满级燃烧秒伤应为 (2+1.5)*2=7");
                Assert.That(fs.BurnMaxStacks, Is.EqualTo(7), "基础 3 + 四个满级 +1 节点应为 7 层");
                Assert.That(fs.EmberMaxStacks, Is.EqualTo(4), "基础 3 + fire_2_1 满级 +1 应为 4 层");
                Assert.That(fs.EmberDuration, Is.EqualTo(4f).Within(0.01f), "基础 3s + fire_2_4 满级 +1s 应为 4s");
                Assert.That(fs.EmberFireDamageBonus(1), Is.EqualTo(0.10f).Within(0.001f), "fire_2_2 满级对带余烬敌人火伤 +10%");
                Assert.That(fs.ExplosionConsumeRatio, Is.EqualTo(1f).Within(0.001f), "fire_3_4 满级结算比例应为 1.0 而非 3.0");
                fs.Dispose();

                var fsRank1 = new TalentState(null);
                fsRank1.AddTree(fire);
                foreach (var n in fire.nodes.Where(x => x.branchIndex == 2).OrderBy(x => x.tier)) fsRank1.Invest(n);
                Assert.That(fsRank1.ExplosionConsumeRatio, Is.EqualTo(1f / 3f).Within(0.01f), "fire_3_4 1 级结算比例应为 1/3");
                fsRank1.Dispose();

                var crs = new TalentState(null);
                crs.AddTree(frost);
                foreach (var n in frost.nodes) { crs.Invest(n); crs.Invest(n); }
                Assert.That(crs.SilenceStatusDamageBonus, Is.EqualTo(3f).Within(0.01f));
                Assert.That(crs.SilenceAppliesCold, Is.True);
                Assert.That(crs.FrostGroundExtraStackChance, Is.EqualTo(0.30f).Within(0.001f));
                Assert.That(crs.FrostGroundFreezeDurationBonus, Is.EqualTo(0.5f).Within(0.001f));
                crs.Dispose();

                var ps = new TalentState(null);
                ps.AddTree(poison);
                foreach (var n in poison.nodes) { ps.Invest(n); ps.Invest(n); }
                Assert.That(ps.PoisonChainCount, Is.EqualTo(3), "poison_4_2 2 阶折叠满级应为 3 跳");
                ps.Dispose();

                // L2：无尽武器 Lv.87–99 伤害倍率严格递增，无零收益卡
                for (int lv = 86; lv < WeaponController.EndlessMaxLevel; lv++)
                {
                    Assert.That(WeaponController.DamageScaleOf(lv + 1), Is.GreaterThan(WeaponController.DamageScaleOf(lv)),
                        $"武器 Lv.{lv} → {lv + 1} 伤害倍率未增长");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(fire);
                UnityEngine.Object.DestroyImmediate(frost);
                UnityEngine.Object.DestroyImmediate(poison);
            }
        }
    }

    /// <summary>
    /// 自动化 Bug 复现测试（真实 PlayMode 运行时集成测试）。
    /// 通过 EnterPlayMode 启动真实 GameBootstrap 环境，实测运行期行为。
    /// </summary>
    [TestFixture]
    public class BugVerification_PlayModeTests
    {
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static void Expect(List<string> failures, bool condition, string message)
        {
            if (!condition) failures.Add(message);
        }

        private static void LoadMap(string mapId, Vector2? spawnOverride = null, bool snapCamera = true)
        {
            typeof(MapManager).GetMethod("LoadMap", AnyInstance)
                .Invoke(MapManager.Instance, new object[] { mapId, spawnOverride, snapCamera });
        }

        [UnitySetUp]
        public IEnumerator SetUpPlayMode()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return new EnterPlayMode();
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDownPlayMode()
        {
            if (EditorApplication.isPlaying)
            {
                GamePause.Clear();
                yield return new ExitPlayMode();
            }
        }

        private static void DismissMenuAndPauseSpawner()
        {
            var menu = UnityEngine.Object.FindAnyObjectByType<GameMenu>();
            if (menu != null)
            {
                typeof(GameMenu).GetMethod("CloseTitle", AnyInstance)?.Invoke(menu, null);
            }
            var backdrop = UnityEngine.Object.FindAnyObjectByType<MenuBackdrop>();
            if (backdrop != null)
            {
                typeof(MenuBackdrop).GetMethod("HideAll", AnyInstance)?.Invoke(backdrop, null);
            }
            GamePause.Clear();
            EnemySpawner.Instance?.Pause();
            EnemySpawner.Instance?.ClearAll();
        }

        [UnityTest]
        public IEnumerator P0_03_ElectricCore_ShouldBeOfferedAs2ndOr3rdCore()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var player = PlayerController.Instance;
            var boot = GameBootstrap.Instance;
            var panel = UnityEngine.Object.FindAnyObjectByType<TalentPanel>();
            Assert.That(player, Is.Not.Null);
            Assert.That(panel, Is.Not.Null);

            player.Talents.AddTree(boot.FireTalentTree);
            player.Talents.AddTree(boot.TalentTree);

            var makeNewCore = typeof(TalentPanel).GetMethod("MakeNewCoreOption", AnyInstance);
            bool electricEverOffered = false;
            for (int i = 0; i < 30; i++)
            {
                var opt = makeNewCore.Invoke(panel, new object[] { player.Talents });
                if (opt == null) break;
                string title = (string)opt.GetType().GetField("title", AnyInstance).GetValue(opt);
                if (title != null && (title.Contains("电") || title.Contains("雷")))
                {
                    electricEverOffered = true;
                    break;
                }
            }

            Assert.That(electricEverOffered, Is.True,
                "拥有火+冰核心后连续 30 次 MakeNewCoreOption 均只返回剧毒核心，雷电核心因固定顺序 + MaxCores=3 永远无法作为第 2/3 核心出现。");
        }

        [UnityTest]
        public IEnumerator P0_06_RelicPanel_ShouldNotOfferAlreadyOwnedRelics()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            RelicState.Reset();
            for (int i = 0; i < RelicState.All.Length - 2; i++)
            {
                RelicState.Acquire(RelicState.All[i]);
            }

            var panel = UnityEngine.Object.FindAnyObjectByType<RelicPanel>();
            Assert.That(panel, Is.Not.Null);

            var openMethod = typeof(RelicPanel).GetMethod("Open", AnyInstance);
            var picksField = typeof(RelicPanel).GetField("picks", AnyInstance);

            int duplicateCount = 0;
            for (int trial = 0; trial < 10; trial++)
            {
                openMethod.Invoke(panel, null);
                var picks = (RelicState.Relic[])picksField.GetValue(panel);
                foreach (var r in picks)
                {
                    if (r != null && RelicState.Has(r.id)) duplicateCount++;
                }
                GamePause.Clear();
            }

            Assert.That(duplicateCount, Is.EqualTo(0),
                $"已拥有 8/10 圣遗物时，10 次打开 RelicPanel 共抽出了 {duplicateCount} 个已拥有的重复圣遗物（选中后直接吞奖励）。");
        }

        [UnityTest]
        public IEnumerator P0_07_RelicEffects_R02Defense_R03Cooldown_R09Crit_ShouldApply()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            RelicState.Reset();
            var player = PlayerController.Instance;
            var wc = WeaponController.Instance;
            Assert.That(player, Is.Not.Null);
            Assert.That(wc, Is.Not.Null);

            float armorBefore = player.Armor;
            RelicState.Acquire(RelicState.All.First(r => r.id == "r02"));
            float armorAfter = player.Armor;

            RelicState.Acquire(RelicState.All.First(r => r.id == "r03"));
            var enemy = EnemyAI.CreateEmpty(null);
            var enemies = DefaultContent.CreateEnemies();
            enemy.Spawn(enemies[0], player.Position + Vector2.right * 1.5f, EnemySpawner.Instance);

            var nextReady = (List<float>)typeof(WeaponController).GetField("nextReady", AnyInstance).GetValue(wc);
            nextReady[0] = 0f;
            float beforeFire = Time.time;
            typeof(WeaponController).GetMethod("Update", AnyInstance).Invoke(wc, null);
            float actualCd = nextReady[0] - beforeFire;
            float baseCd = wc.Weapons[0].Effective.SafeCooldown;

            string projSrc = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Combat/Projectile.cs"));
            string weaponDmgSrc = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Combat/WeaponDamage.cs"));
            bool projUsesPlayerCrit = projSrc.Contains(".CritChance")
                || (projSrc.Contains("WeaponDamage.ApplyDirectHit") && weaponDmgSrc.Contains(".CritChance"));

            enemy.Recycle();
            foreach (var c in enemies) UnityEngine.Object.Destroy(c);

            var failures = new List<string>();
            Expect(failures, Math.Abs((armorAfter - armorBefore) - 30f) < 0.1f,
                $"获取 r02(防御+30) 后 PlayerController.Armor 变化={armorAfter - armorBefore:0.##}（RelicState.DefenseFlat 未被读取）。");
            Expect(failures, actualCd > 0f && actualCd < baseCd * 0.75f,
                $"获取 r03(冷却-40%) 后武器实际冷却={actualCd:0.###}s，原基础冷却={baseCd:0.###}s（WeaponController.Update 未乘 RelicCooldownScale）。");
            Expect(failures, projUsesPlayerCrit,
                "Projectile.cs 未使用 PlayerController.CritChance，导致 r09(+40% 暴击率) 对投射物完全无效。");
            Assert.That(failures, Is.Empty, string.Join(" | ", failures));
        }

        [UnityTest]
        public IEnumerator P0_08_TakeElementalDamage_ShouldRespectInvulnerable_AndNotDoubleResist()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var player = PlayerController.Instance;
            player.Talents.AddTree(GameBootstrap.Instance.PoisonTalentTree);

            var cfg = ScriptableObject.CreateInstance<EnemyConfig>();
            cfg.enemyId = "Test_Resist";
            cfg.maxHealth = 1000f;
            cfg.elementResist = 50f;

            var invulnEnemy = EnemyAI.CreateEmpty(null);
            invulnEnemy.Spawn(cfg, Vector2.zero, EnemySpawner.Instance);
            invulnEnemy.Invulnerable = true;
            double hpBeforeInvuln = invulnEnemy.Health;
            invulnEnemy.TakeElementalDamage(100f, null, ElementType.Electric);
            double hpAfterInvuln = invulnEnemy.Health;

            var normalEnemy = EnemyAI.CreateEmpty(null);
            normalEnemy.Spawn(cfg, Vector2.right * 3f, EnemySpawner.Instance);
            normalEnemy.Status.PoisonStacks = 10;
            normalEnemy.Status.PoisonExpireTime = Time.time + 5f;
            normalEnemy.Status.NextPoisonTick = Time.time - 0.01f;
            float expectedSingleResist = player.Talents.PoisonDps * 10f * 0.5f;
            double hpBeforePoison = normalEnemy.Health;
            typeof(PoisonSystem).GetMethod("TickTarget", AnyStatic)
                .Invoke(null, new object[] { normalEnemy, Time.time, 0.016f });
            double poisonDealt = hpBeforePoison - normalEnemy.Health;

            invulnEnemy.Recycle();
            normalEnemy.Recycle();
            UnityEngine.Object.Destroy(cfg);

            var failures = new List<string>();
            Expect(failures, Math.Abs(hpAfterInvuln - hpBeforeInvuln) < 0.01f,
                $"Invulnerable=true 的 Boss 仍被 TakeElementalDamage 扣掉了 {hpBeforeInvuln - hpAfterInvuln:0.##} 血。");
            Expect(failures, expectedSingleResist > 0f && Math.Abs(poisonDealt - expectedSingleResist) < 0.5f,
                $"50% 抗性敌人单次毒伤预期扣 {expectedSingleResist:0.##} 血，实测只扣 {poisonDealt:0.##} 血（元素抗性被重复计算两次变成 0.5*0.5=0.25x）。");
            Assert.That(failures, Is.Empty, string.Join(" | ", failures));
        }

        [UnityTest]
        public IEnumerator P0_09_EnemyAI_Die_ShouldPreventReentrancyWhenDyingFlagIsSet()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var cfg = ScriptableObject.CreateInstance<EnemyConfig>();
            cfg.enemyId = "Test_Reenter";
            cfg.maxHealth = 100f;

            var enemy = EnemyAI.CreateEmpty(null);
            enemy.Spawn(cfg, Vector2.zero, EnemySpawner.Instance);

            int killEventCount = 0;
            Action<int, int> onKilled = (_, __) => killEventCount++;
            GameEvents.KillCountChanged += onKilled;

            try
            {
                typeof(EnemyAI).GetField("dying", AnyInstance).SetValue(enemy, true);
                enemy.TakeElementalDamage(999f, null, ElementType.Electric);
            }
            finally
            {
                GameEvents.KillCountChanged -= onKilled;
                if (enemy.IsAlive) enemy.Recycle();
                UnityEngine.Object.Destroy(cfg);
            }

            Assert.That(killEventCount, Is.EqualTo(0),
                $"dying=true 期间 TakeElementalDamage 仍触发了 {killEventCount} 次 Die/KillCountChanged（未检查 dying 重入保护）。");
        }

        [UnityTest]
        public IEnumerator P0_10_GroundZone_SpawnFrost_ShouldResetDamagesPlayerAfterEnemyPoisonReuse()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var poison = GroundZone.SpawnEnemyPoison(Vector2.zero, 2f, 3f, 10f, 0.5f, null);
            Assert.That(poison, Is.Not.Null);
            ObjectPoolManager.Instance.Release(poison);

            var frost = GroundZone.SpawnFrost(Vector2.zero, 2f, 3f, 0.4f);
            bool damagesPlayer = (bool)typeof(GroundZone).GetField("damagesPlayer", AnyInstance).GetValue(frost);
            ObjectPoolManager.Instance.Release(frost);

            Assert.That(damagesPlayer, Is.False,
                "对象池复用敌方毒潭生成冰霜地面后，damagesPlayer 仍为 true，导致冰霜地面永远跳过减速和寒冷逻辑。");
        }

        [UnityTest]
        public IEnumerator P0_11_OrbitWeapon_ShouldScaleDamageWithWeaponLevel()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var allWeapons = DefaultContent.CreateWeapons();
            var orbitCfg = allWeapons.First(w => w.weaponId == "E_01");
            var wc = WeaponController.Instance;
            wc.Equip(orbitCfg);
            var rt = wc.GetRuntime(orbitCfg);

            var orbit = OrbitWeapon.Ensure(rt, orbitCfg);
            yield return null;

            var targetCfg = ScriptableObject.CreateInstance<EnemyConfig>();
            targetCfg.enemyId = "OrbitDummy";
            targetCfg.maxHealth = 10000f;

            var e1 = EnemyAI.CreateEmpty(null);
            e1.Spawn(targetCfg, (Vector2)orbit.transform.position, EnemySpawner.Instance);
            var tickDmg = typeof(OrbitWeapon).GetMethod("TickDamage", AnyInstance);
            tickDmg.Invoke(orbit, new object[] { Time.time + 5f });
            double dmgLv1 = 10000d - e1.Health;

            rt.Level = 5;
            var e5 = EnemyAI.CreateEmpty(null);
            e5.Spawn(targetCfg, (Vector2)orbit.transform.position, EnemySpawner.Instance);
            tickDmg.Invoke(orbit, new object[] { Time.time + 10f });
            double dmgLv5 = 10000d - e5.Health;

            e1.Recycle();
            e5.Recycle();
            UnityEngine.Object.Destroy(targetCfg);
            foreach (var w in allWeapons) UnityEngine.Object.Destroy(w);

            Assert.That(dmgLv5, Is.GreaterThan(dmgLv1 * 1.2f),
                $"环绕武器 1 级伤害={dmgLv1:0.##}，升至 5 级伤害={dmgLv5:0.##}（未乘 WeaponController.DamageScale，升级 0 成长）。");
        }

        [UnityTest]
        public IEnumerator P0_12_ElectricSystem_Chain_ShouldSpreadToThirdEnemyNotPingPong()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var player = PlayerController.Instance;
            var boot = GameBootstrap.Instance;
            player.Talents.AddTree(boot.ElectricTalentTree);
            foreach (var n in boot.ElectricTalentTree.nodes.Where(x => x != null && x.tier == 1))
                player.Talents.Invest(n);

            var cfg = ScriptableObject.CreateInstance<EnemyConfig>();
            cfg.enemyId = "ChainDummy";
            cfg.maxHealth = 1000f;

            var a = EnemyAI.CreateEmpty(null);
            var b = EnemyAI.CreateEmpty(null);
            var c = EnemyAI.CreateEmpty(null);
            a.Spawn(cfg, new Vector2(0f, 0f), EnemySpawner.Instance);
            b.Spawn(cfg, new Vector2(1f, 0f), EnemySpawner.Instance);
            c.Spawn(cfg, new Vector2(2.2f, 0f), EnemySpawner.Instance);

            a.Status.ShockStacks = 1; a.Status.ShockExpireTime = Time.time + 5f;
            b.Status.ShockStacks = 1; b.Status.ShockExpireTime = Time.time + 5f;
            c.Status.ShockStacks = 1; c.Status.ShockExpireTime = Time.time + 5f;

            typeof(ElectricSystem).GetMethod("Chain", AnyStatic)
                .Invoke(null, new object[] { a, 50f, 3, player.Talents, Time.time, 0 });

            double cLost = 1000d - c.Health;
            double aLost = 1000d - a.Health;

            a.Recycle(); b.Recycle(); c.Recycle();
            UnityEngine.Object.Destroy(cfg);

            Assert.That(cLost, Is.GreaterThan(0f),
                $"3 跳闪电链在 A(0)-B(1)-C(2.2) 间传导：C 受伤={cLost:0.##}，源头 A 被反弹受伤={aLost:0.##}（无 visited 集合导致 A↔B 乒乓）。");
        }

        [UnityTest]
        public IEnumerator P0_13_MeleeSweep_ShouldHitAllEnemiesInArcWhenKillsOccur()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var cfg = ScriptableObject.CreateInstance<EnemyConfig>();
            cfg.enemyId = "MeleeDummy";
            cfg.maxHealth = 1f;

            var enemies = new List<EnemyAI>();
            for (int i = 0; i < 4; i++)
            {
                var e = EnemyAI.CreateEmpty(null);
                e.Spawn(cfg, new Vector2(1.0f + i * 0.1f, 0f), EnemySpawner.Instance);
                enemies.Add(e);
            }

            var allWeapons = DefaultContent.CreateWeapons();
            var weapon = allWeapons.First(w => w.weaponId == "A_01");
            MeleeSweep.Sweep(Vector2.zero, Vector2.right, weapon, 500f, PlayerController.Instance.gameObject);

            int survivors = enemies.Count(e => e.IsAlive);
            foreach (var e in enemies) if (e.IsAlive) e.Recycle();
            UnityEngine.Object.Destroy(cfg);
            foreach (var w in allWeapons) UnityEngine.Object.Destroy(w);

            Assert.That(survivors, Is.EqualTo(0),
                $"4 只 1 血怪都在挥砍范围内，挥砍后仍有 {survivors} 只存活（正向遍历 EnemyAI.Active 同步删除导致跳怪）。");
        }

        [UnityTest]
        public IEnumerator P0_14_PigeonAndStatueBoss_OnDestroy_ShouldNotDestroyPooledVisual()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var enemies = DefaultContent.CreateEnemies();
            var pigeonCfg = enemies.First(e => e.enemyId == "Enemy_B_BOSS_001");
            var statueCfg = enemies.First(e => e.enemyId == "Enemy_C_BOSS_001");

            var e1 = EnemyAI.CreateEmpty(null);
            e1.Spawn(pigeonCfg, Vector2.zero, EnemySpawner.Instance);
            PigeonBoss.Attach(e1);
            e1.Recycle();
            yield return null;
            yield return null;

            var e2 = EnemyAI.CreateEmpty(null);
            e2.Spawn(statueCfg, Vector2.zero, EnemySpawner.Instance);
            StatueBoss.Attach(e2);
            e2.Recycle();
            yield return null;
            yield return null;

            var visualSrField = typeof(EnemyAI).GetField("visualSr", AnyInstance);
            var sr1 = (SpriteRenderer)visualSrField.GetValue(e1);
            var sr2 = (SpriteRenderer)visualSrField.GetValue(e2);

            foreach (var c in enemies) UnityEngine.Object.Destroy(c);

            var failures = new List<string>();
            Expect(failures, sr1 != null, "PigeonBoss.OnDestroy() 销毁了对象池怪物的永久 Visual SpriteRenderer，导致后续怪物永久隐身。");
            Expect(failures, sr2 != null, "StatueBoss.OnDestroy() 销毁了对象池怪物的永久 Visual SpriteRenderer，导致后续怪物永久隐身。");
            Assert.That(failures, Is.Empty, string.Join(" | ", failures));
        }

        [UnityTest]
        public IEnumerator P0_15_DeathSummonAndCanteenMob_ShouldBeRemovedOnDespawn()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var enemies = DefaultContent.CreateEnemies();
            var d4Cfg = enemies.First(e => e.enemyId == "Enemy_D_A_004");
            var e = EnemyAI.CreateEmpty(null);
            e.Spawn(d4Cfg, Vector2.zero, EnemySpawner.Instance);
            DeathSummon.Attach(e);
            CanteenMob.Attach(e);
            e.Recycle();
            yield return null;
            yield return null;

            bool hasDeathSummon = e.GetComponent<DeathSummon>() != null;
            bool hasCanteenMob = e.GetComponent<CanteenMob>() != null;

            foreach (var c in enemies) UnityEngine.Object.Destroy(c);

            var failures = new List<string>();
            Expect(failures, !hasDeathSummon, "回收后 DeathSummon 仍残留在对象池物体上（复用为 Enemy_D_A_001 时形成无限套娃循环）。");
            Expect(failures, !hasCanteenMob, "回收后 CanteenMob 仍残留在对象池物体上（会污染其他地图普通怪/Boss 掉毒油）。");
            Assert.That(failures, Is.Empty, string.Join(" | ", failures));
        }

        [UnityTest]
        public IEnumerator P0_16_EnemyAI_VisualField_ShouldPointToVisualChildNotRoot()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var e = EnemyAI.CreateEmpty(null);
            var visual = (Transform)typeof(EnemyAI).GetField("visual", AnyInstance).GetValue(e);
            var visualSr = (SpriteRenderer)typeof(EnemyAI).GetField("visualSr", AnyInstance).GetValue(e);
            bool pointsToChild = visual == visualSr.transform && visual != e.transform;
            UnityEngine.Object.Destroy(e.gameObject);

            Assert.That(pointsToChild, Is.True,
                $"EnemyAI.visual 指向根节点 {(visual == e.transform ? "go.transform" : visual?.name)} 而非 visualSr.transform，导致飞行偏移失效、摇摆连带阴影及双重缩放。");
        }

        [UnityTest]
        public IEnumerator P0_17_SoccerBoss_AfterGoalStunEnds_ShouldNotLoopBackIntoGoalStun()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            LoadMap("sports_field", Vector2.zero, true);
            yield return null;

            var enemies = DefaultContent.CreateEnemies();
            var soccerCfg = enemies.First(e => e.enemyId == "Enemy_E_BOSS_001");
            var boss = EnemyAI.CreateEmpty(null);
            var gz = MapManager.Instance.CurrentMap.goalZones[0];
            boss.Spawn(soccerCfg, new Vector2(gz.x, gz.y), EnemySpawner.Instance);
            SoccerBoss.Attach(boss);

            var sb = boss.GetComponent<SoccerBoss>();
            Assert.That(sb, Is.Not.Null);

            var enterGoalStun = typeof(SoccerBoss).GetMethod("EnterGoalStun", AnyInstance);
            var enterSpin = typeof(SoccerBoss).GetMethod("EnterSpin", AnyInstance);
            var tickSpin = typeof(SoccerBoss).GetMethod("TickSpin", AnyInstance);
            var phaseField = typeof(SoccerBoss).GetField("phase", AnyInstance);

            enterGoalStun.Invoke(sb, null);
            enterSpin.Invoke(sb, null);
            tickSpin.Invoke(sb, null);

            string phaseAfterSpinFrame1 = phaseField.GetValue(sb).ToString();

            boss.Recycle();
            foreach (var c in enemies) UnityEngine.Object.Destroy(c);

            Assert.That(phaseAfterSpinFrame1, Is.Not.EqualTo("GoalStun"),
                $"GoalStun 结束切 Spin 的第 1 帧状态又跳回 {phaseAfterSpinFrame1}，形成永久 7 秒无限晕厥循环。");
        }

        [UnityTest]
        public IEnumerator P0_18_StatueBoss_SummonTiles_ShouldAllBeWalkableInGuoMoruoPlaza()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            LoadMap("guo_moruo_plaza", Vector2.zero, true);
            yield return null;

            var enemies = DefaultContent.CreateEnemies();
            var statueCfg = enemies.First(e => e.enemyId == "Enemy_C_BOSS_001");
            var boss = EnemyAI.CreateEmpty(null);
            var st = MapManager.Instance.CurrentMap.statue;
            boss.Spawn(statueCfg, new Vector2(st.x, st.y), EnemySpawner.Instance);
            StatueBoss.Attach(boss);

            var sb = boss.GetComponent<StatueBoss>();
            Assert.That(sb, Is.Not.Null);
            var summonTiles = typeof(StatueBoss).GetMethod("SummonTiles", AnyInstance);
            var tilesField = typeof(StatueBoss).GetField("tiles", AnyInstance);

            summonTiles.Invoke(sb, new object[] { 1 });
            summonTiles.Invoke(sb, new object[] { 2 });
            var tiles = (List<GameObject>)tilesField.GetValue(sb);

            int unreachable = 0;
            foreach (var tile in tiles)
            {
                if (tile == null) continue;
                Vector2 p = tile.transform.position;
                if (!MapManager.IsReachable(p, 0.32f)) unreachable++;
            }

            foreach (var tile in tiles) if (tile != null) UnityEngine.Object.Destroy(tile);
            boss.Recycle();
            foreach (var c in enemies) UnityEngine.Object.Destroy(c);

            Assert.That(unreachable, Is.EqualTo(0),
                $"StatueBoss 阶段 1/2 召唤的 {tiles.Count} 块护盾地砖中有 {unreachable} 块落在不可行走的墙内/图外，导致 Boss 永久无敌软锁。");
        }

        [UnityTest]
        public IEnumerator P0_19_CanteenBoss_SoupExplosion_ShouldDamagePlayer()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var enemies = DefaultContent.CreateEnemies();
            var canteenCfg = enemies.First(e => e.enemyId == "Enemy_D_BOSS_001");
            var boss = EnemyAI.CreateEmpty(null);
            var player = PlayerController.Instance;
            boss.Spawn(canteenCfg, player.Position + Vector2.right * 3f, EnemySpawner.Instance);
            CanteenBoss.Attach(boss);

            var cb = boss.GetComponent<CanteenBoss>();
            Assert.That(cb, Is.Not.Null);

            float hpBefore = player.Health;
            var explode = (IEnumerator)typeof(CanteenBoss).GetMethod("Explode", AnyInstance)
                .Invoke(cb, new object[] { player.Position });
            while (explode.MoveNext()) { }
            float hpAfter = player.Health;

            boss.Recycle();
            foreach (var c in enemies) UnityEngine.Object.Destroy(c);

            Assert.That(hpAfter, Is.LessThan(hpBefore),
                $"玩家站在 CanteenBoss 汤锅爆炸中心，爆炸前后血量均为 {hpAfter:0.#}（Explode 收集了敌人列表却未对玩家造成任何伤害）。");
        }

        [UnityTest]
        public IEnumerator P0_21_TrackLapMechanic_ClampToTrack_ShouldLandOnWalkableTrackNotGoalpost()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            LoadMap("sports_field", Vector2.zero, true);
            yield return null;

            var clamp = typeof(TrackLapMechanic).GetMethod("ClampToTrack", AnyStatic);
            var track = (TrackZone)typeof(TrackLapMechanic).GetField("track", AnyStatic).GetValue(null);

            Vector2 testPt = new Vector2(8f, -0.5f);
            Vector2 snapped = (Vector2)clamp.Invoke(null, new object[] { testPt });
            bool onTrack = track.Contains(snapped);
            bool walkable = MapManager.IsWalkable(snapped, 0.32f);

            var failures = new List<string>();
            Expect(failures, onTrack, $"ClampToTrack({testPt}) 返回 {snapped}，仍不在跑道椭圆环带内。");
            Expect(failures, walkable, $"ClampToTrack({testPt}) 返回 {snapped}，直接落进不可行走的球门柱碰撞体卡死。");
            Assert.That(failures, Is.Empty, string.Join(" | ", failures));
        }

        [UnityTest]
        public IEnumerator P0_22_RunDirector_ReturnToMap_ShouldPreserveSavedTimerAndBossState()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var director = RunDirector.Instance;
            Assert.That(director, Is.Not.Null);
            var mapBossDefeatedField = typeof(RunDirector).GetField("mapBossDefeated", AnyInstance);
            var updateMethod = typeof(RunDirector).GetMethod("Update", AnyInstance);

            LoadMap("sakura_avenue", Vector2.zero, true);
            updateMethod.Invoke(director, null);
            typeof(RunDirector).GetField("startTime", AnyInstance).SetValue(director, Time.time - 150f);
            mapBossDefeatedField.SetValue(director, true);
            updateMethod.Invoke(director, null);

            LoadMap("water_hall", Vector2.zero, true);
            updateMethod.Invoke(director, null);
            LoadMap("sakura_avenue", Vector2.zero, true);
            updateMethod.Invoke(director, null);

            float restoredElapsed = director.Elapsed;
            bool stillDefeated = (bool)mapBossDefeatedField.GetValue(director);

            var failures = new List<string>();
            Expect(failures, restoredElapsed > 100f,
                $"切回 sakura_avenue 后计时应恢复约 150s，实测被重置为 {restoredElapsed:0.##}s。");
            Expect(failures, stillDefeated,
                "切回 sakura_avenue 后 mapBossDefeated 被重置为 false，可无限重复刷 Boss 拿奖励。");
            Assert.That(failures, Is.Empty, string.Join(" | ", failures));
        }

        [UnityTest]
        public IEnumerator P0_24_GameMenu_Key1Choice0_ShouldHideMenuBackdrop()
        {
            var menu = UnityEngine.Object.FindAnyObjectByType<GameMenu>();
            var backdrop = UnityEngine.Object.FindAnyObjectByType<MenuBackdrop>();
            Assert.That(menu, Is.Not.Null);
            Assert.That(backdrop, Is.Not.Null);

            typeof(GameMenu).GetMethod("OnTitleChoice", AnyInstance).Invoke(menu, new object[] { 0 });
            yield return null;

            var canvasRoot = (GameObject)typeof(MenuBackdrop).GetField("canvasRoot", AnyInstance).GetValue(backdrop);
            bool tearing = (bool)typeof(MenuBackdrop).GetField("tearing", AnyInstance).GetValue(backdrop);
            bool backdropStillCoveringGame = canvasRoot != null && canvasRoot.activeSelf && !tearing;

            Assert.That(backdropStillCoveringGame, Is.False,
                "主菜单按 1 调用 OnTitleChoice(0) 后，MenuBackdrop 未播放撕裂也未隐藏，全屏视频(sortingOrder=250)永久遮死游戏画面。");
        }

        [UnityTest]
        public IEnumerator P0_25_TalentPanel_SyncModalPick_ShouldNotSwallowNextQueuedReward()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var panel = UnityEngine.Object.FindAnyObjectByType<TalentPanel>();
            Assert.That(panel, Is.Not.Null);

            var pendingField = typeof(TalentPanel).GetField("pendingLevelUps", AnyInstance);
            var openField = typeof(TalentPanel).GetField("open", AnyInstance);
            var currentField = typeof(TalentPanel).GetField("current", AnyInstance);
            var chooseMethod = typeof(TalentPanel).GetMethod("Choose", AnyInstance);
            var continueAfterModal = typeof(TalentPanel).GetMethod("ContinueAfterModal", AnyInstance);
            var showNext = typeof(TalentPanel).GetMethod("ShowNext", AnyInstance);

            pendingField.SetValue(panel, 2);
            showNext.Invoke(panel, null);

            var currentList = (IList)currentField.GetValue(panel);
            var opt0 = currentList[0];
            opt0.GetType().GetField("opensModal", AnyInstance).SetValue(opt0, true);
            opt0.GetType().GetField("apply", AnyInstance).SetValue(opt0, new Action(() =>
            {
                continueAfterModal.Invoke(panel, null);
            }));

            chooseMethod.Invoke(panel, new object[] { 0 });

            bool stillOpenForSecondReward = (bool)openField.GetValue(panel);
            Assert.That(stillOpenForSecondReward, Is.True,
                "排队 2 次奖励时，选同步完成的武器/配件选项后第 2 次奖励被 Choose() 的反向判断 `if (!open) return;` 直接关闭吞掉。");
        }

        [UnityTest]
        public IEnumerator P1_04_IceShield_PartialDamage_ShouldNotInstantlyRefillNextFrame()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var shieldTree = ScriptableObject.CreateInstance<TalentTreeConfig>();
            shieldTree.coreType = TalentCore.Frost;
            shieldTree.nodes = new[]
            {
                new TalentNode
                {
                    id = "s1",
                    tier = 1,
                    branchIndex = 0,
                    effect = TalentEffect.IceShield,
                    rankValues = new[] { 50f, 50f },
                    extraValues = new[] { 0f, 10f },
                },
            };
            var ts = new TalentState(shieldTree);
            ts.Invest(shieldTree.nodes[0]);
            ts.Invest(shieldTree.nodes[0]);
            TalentState.Current = ts;

            var shield = UnityEngine.Object.FindAnyObjectByType<IceShield>();
            Assert.That(shield, Is.Not.Null);
            var shieldUpdate = typeof(IceShield).GetMethod("Update", AnyInstance);
            shieldUpdate.Invoke(shield, null);

            float full = shield.Current;
            Assert.That(full, Is.GreaterThan(10f), "护盾应初始化大于 10");

            shield.Absorb(5f);
            float afterHit = shield.Current;
            shieldUpdate.Invoke(shield, null);
            float nextFrame = shield.Current;

            UnityEngine.Object.Destroy(shieldTree);

            Assert.That(nextFrame, Is.EqualTo(afterHit).Within(0.1f),
                $"护盾受轻伤未破盾（{full:0.#} -> {afterHit:0.#}），下一帧立刻瞬间回满到 {nextFrame:0.#}（未重置 nextRechargeTime）。");
        }

        [UnityTest]
        public IEnumerator P1_07_CanteenAndSportsField_DefaultSpawns_ShouldNotBeTrapped()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            LoadMap("canteen", null, true);
            yield return null;
            Vector2 cSpawn = MapManager.Instance.CurrentMap.SpawnPoint;
            bool cWalkable = MapManager.IsWalkable(cSpawn, 0.32f);
            bool cStepNorth = MapManager.IsWalkable(cSpawn + Vector2.up * 0.083f, 0.32f);

            LoadMap("sports_field", null, true);
            yield return null;
            Vector2 sSpawn = MapManager.Instance.CurrentMap.SpawnPoint;
            bool sBlockedToCenter = false;
            for (int i = 1; i <= 40; i++)
            {
                Vector2 p = Vector2.Lerp(sSpawn, Vector2.zero, i / 40f);
                if (!MapManager.IsWalkable(p, 0.32f)) { sBlockedToCenter = true; break; }
            }

            var failures = new List<string>();
            Expect(failures, cWalkable && cStepNorth,
                $"canteen 默认出生点 {cSpawn} 太贴南墙（IsWalkable={cWalkable}, 向北一步={cStepNorth}），玩家出生即卡死。");
            Expect(failures, !sBlockedToCenter,
                $"sports_field 默认出生点 {sSpawn} 被南侧看台封闭墙体完全围死，无法走到场地中央。");
            Assert.That(failures, Is.Empty, string.Join(" | ", failures));
        }

        [UnityTest]
        public IEnumerator P1_08_MapManager_PushOutOfPortals_ShouldPushPlayerClearOfReturnPortal()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            Vector2 landing = new Vector2(-1.69f, -10.92f);
            LoadMap("guo_moruo_plaza", landing, true);
            yield return null;

            Vector2 actual = PlayerController.Instance.Position;
            var returnPortal = MapManager.Instance.CurrentMap.portals.First(p => p.target == "sakura_avenue");
            bool stillInsidePortal = returnPortal.rect.Contains(actual);

            Assert.That(stillInsidePortal, Is.False,
                $"落点 {landing} 压在返回传送门内，但 PushOutOfPortals 在 ApplyPlayerSpawn 之前执行且被覆盖，玩家最终位置 {actual} 仍在门框内。");
        }

        [UnityTest]
        public IEnumerator Audit_C2_H3_H4_H5_RuntimeRegressions()
        {
            DismissMenuAndPauseSpawner();
            yield return null;

            var player = PlayerController.Instance;
            var boot = GameBootstrap.Instance;
            player.Talents.AddTree(boot.TalentTree);
            foreach (var n in boot.TalentTree.nodes)
            {
                player.Talents.Invest(n);
                player.Talents.Invest(n);
            }

            // C2：同击叠满冻结不被 frost_4_4 当场破冰；下一击非 DoT 破冰且补上的寒冷不被 ICD 吞掉
            var cfg = ScriptableObject.CreateInstance<EnemyConfig>();
            cfg.enemyId = "AuditFrostDummy";
            cfg.maxHealth = 10000f;
            cfg.rank = EnemyRank.Boss;
            var e = EnemyAI.CreateEmpty(null);
            e.Spawn(cfg, Vector2.right * 3f, EnemySpawner.Instance);
            e.ApplyHealthScale(100_000d); // 1e9 double MaxHealth (H3)
            e.Status.ColdStacks = 3;
            e.Status.ColdExpireTime = Time.time + 5f;
            e.Status.NextColdAllowedTime = 0f;

            var freezeHit = DamageInfo.Create(10f, player.gameObject, e.Position);
            freezeHit.TriggerFactor = 100f; // 保证触发寒冷叠满 4 层冻结
            e.TakeDamage(freezeHit);
            Assert.That(e.Status.IsFrozen(Time.time), Is.True, "C2：刚叠满触发冻结的同一击不应立刻破冰");

            // DoT 命中不应破冰
            var dotHit = DamageInfo.Create(10f, player.gameObject, e.Position);
            dotHit.IsDot = true;
            e.TakeDamage(dotHit);
            Assert.That(e.Status.IsFrozen(Time.time), Is.True, "C2：DoT 伤害不应触发 frost_4_4 破冰");

            // H3 + C2：下一击非 DoT 命中破冰 → 触发 5% double MaxHealth 冰爆且回注 2 层寒冷（不被 ICD 吞掉）
            double hpBeforeBreak = e.Health;
            var breakHit = DamageInfo.Create(10f, player.gameObject, e.Position);
            breakHit.TriggerFactor = 0f;
            e.TakeDamage(breakHit);
            double lost = hpBeforeBreak - e.Health;
            Assert.That(e.Status.IsFrozen(Time.time), Is.False, "C2：二次非 DoT 命中应触发破冰");
            Assert.That(e.Status.ColdStacks, Is.EqualTo(2), "C2：破冰回注的 2 层寒冷不应被 ICD 吞掉");
            Assert.That(lost, Is.EqualTo(e.MaxHealth * 0.05d).Within(e.MaxHealth * 0.005d),
                $"H3：满级冰爆对 1e9 血 BOSS 应造成 5%（5e7）伤害，实测 {lost}");

            // C1：ElementalDamageBonus 放大纯元素直伤（如毒跳/电伤），不放大外部环境陷阱
            RelicState.Reset();
            RelicState.Acquire(RelicState.All.First(r => r.id == "r08")); // +50% 元素增伤
            double hpBeforeElem = e.Health;
            e.TakeElementalDamage(1000d, null, ElementType.Electric);
            double elemLost = hpBeforeElem - e.Health;
            Assert.That(elemLost, Is.EqualTo(1500d).Within(1d), $"C1：+50% 元素增伤后 1000 电伤应扣 1500，实测 {elemLost}");
            RelicState.Reset();

            e.Recycle();

            // H4：池化敌弹/地刺/地面区在 ClearTransients 时全部回收
            var proj = EnemyProjectile.Launch(Vector2.zero, Vector2.right, 5f, 10f, 5f, Color.red);
            var spike = GroundSpike.Spawn(Vector2.zero, 1f, 10f, 2f, 1f, null, Color.red);
            var zone = GroundZone.SpawnEnemyPoison(Vector2.zero, 1f, 5f, 5f, 0.5f, null);
            RunLifecycle.ClearTransients();
            Assert.That(proj.gameObject.activeInHierarchy, Is.False, "H4：敌弹应在 ClearTransients 时回收");
            Assert.That(spike.gameObject.activeInHierarchy, Is.False, "H4：地刺应在 ClearTransients 时回收");
            Assert.That(zone.gameObject.activeInHierarchy, Is.False, "H4：地面危险区应在 ClearTransients 时回收");

            // H5：ClearAll 不得误判击杀 BOSS
            var director = RunDirector.Instance;
            var boss = EnemyAI.CreateEmpty(null);
            boss.Spawn(cfg, Vector2.right * 4f, EnemySpawner.Instance);
            typeof(RunDirector).GetField("bossSpawned", AnyInstance).SetValue(director, true);
            typeof(RunDirector).GetField("bossAliveSeen", AnyInstance).SetValue(director, true);
            typeof(RunDirector).GetField("mapBossDefeated", AnyInstance).SetValue(director, false);
            EnemySpawner.Instance.ClearAll();
            typeof(RunDirector).GetMethod("Update", AnyInstance).Invoke(director, null);
            bool falselyDefeated = (bool)typeof(RunDirector).GetField("mapBossDefeated", AnyInstance).GetValue(director);
            Assert.That(falselyDefeated, Is.False, "H5：ClearAll 清怪后下一帧不得误判击杀 BOSS");

            UnityEngine.Object.Destroy(cfg);
        }
    }
}
