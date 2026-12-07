using System;
using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 圣遗物（S 橙）局内状态与目录（唯一权威来源）。
    /// 数值由各战斗与玩家系统直接读取，局内重开通过 RunLifecycle.OnRunReset 自动复位。
    /// </summary>
    public static class RelicState
    {
        public static float AttackPct;        // 攻击力 +80%
        public static float DefenseFlat;      // 防御 +30
        public static float CritChanceFlat;   // 暴击率 +40%
        public static float CritDamageFlat;   // 暴伤 +30%
        public static float ElementalPct;     // 元素增伤
        public static float ElementalApplyPct;// 元素附加率
        public static float CooldownScale = 1f;   // 冷却倍率（0.6 = -40%）
        public static float WeaponDamagePct;      // 武器伤害 +20%
        public static float MovePct;              // 移速 +25%
        public static float SpawnIntervalScale = 1f; // 刷怪间隔 ×0.75
        public static float HealPerKill;          // 每击杀回血
        public static float OrbitDamagePct;       // 环绕武器伤害
        public static int ExtraStrike;            // 近战/贯穿段数 +1

        private static string[] owned = Array.Empty<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void OnDomainReload()
        {
            Reset();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterLifecycle()
        {
            RunLifecycle.OnRunReset -= Reset;
            RunLifecycle.OnRunReset += Reset;
        }

        public static bool Has(string id)
        {
            return owned != null && Array.IndexOf(owned, id) >= 0;
        }

        /// <summary>尚未拥有的圣遗物数量（0 表示全部 9 件已集齐）。</summary>
        public static int UnownedCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < All.Length; i++)
                {
                    var r = All[i];
                    if (r != null && !Has(r.id)) count++;
                }
                return count;
            }
        }

        /// <summary>圣遗物 r07（肥宅快乐水）生效所需的血量比例下限（严格大于）。</summary>
        public const float HighHealthThreshold = 0.4f;

        /// <summary>圣遗物 r07（肥宅快乐水）血量 &gt;40% 条件唯一判定入口。</summary>
        public static bool IsHighHealthBonusActive(PlayerController player)
        {
            return Has("r07") && player != null && player.MaxHealth > 0f
                && player.Health > player.MaxHealth * HighHealthThreshold;
        }

        /// <summary>当前生效的圣遗物冷却倍率（含 r07 血量 &gt;40% 动态 -30%）。</summary>
        public static float EffectiveCooldownScale(PlayerController player)
        {
            float scale = CooldownScale;
            if (IsHighHealthBonusActive(player)) scale *= 0.7f;
            return scale;
        }

        /// <summary>当前生效的圣遗物武器伤害加成（含 r07 血量 &gt;40% 动态 +20%）。</summary>
        public static float EffectiveWeaponDamagePct(PlayerController player)
        {
            return WeaponDamagePct + (IsHighHealthBonusActive(player) ? 0.2f : 0f);
        }

        private static void Mark(string id)
        {
            var list = new List<string>(owned) { id };
            owned = list.ToArray();
        }

        public static void Reset()
        {
            AttackPct = 0f;
            DefenseFlat = 0f;
            CritChanceFlat = 0f;
            CritDamageFlat = 0f;
            ElementalPct = 0f;
            ElementalApplyPct = 0f;
            CooldownScale = 1f;
            WeaponDamagePct = 0f;
            MovePct = 0f;
            SpawnIntervalScale = 1f;
            HealPerKill = 0f;
            OrbitDamagePct = 0f;
            ExtraStrike = 0;
            owned = Array.Empty<string>();
        }

        /// <summary>从尚未拥有的圣遗物中随机不重复地抽取至多 destination.Length 件，返回实际抽出数量。</summary>
        public static int DrawUnowned(Relic[] destination)
        {
            if (destination == null || destination.Length == 0) return 0;

            var pool = new List<Relic>(All.Length);
            for (int i = 0; i < All.Length; i++)
            {
                var r = All[i];
                if (r != null && !Has(r.id)) pool.Add(r);
            }

            int drawn = 0;
            for (int i = 0; i < destination.Length; i++)
            {
                if (pool.Count == 0)
                {
                    destination[i] = null;
                    continue;
                }

                int idx = UnityEngine.Random.Range(0, pool.Count);
                destination[i] = pool[idx];
                pool.RemoveAt(idx);
                drawn++;
            }

            return drawn;
        }

        // ══════════ 9 件圣遗物 ══════════
        public sealed class Relic
        {
            public string id;
            public string name;
            public string desc;
            public string icon;
        }

        public static readonly Relic[] All =
        {
            new Relic { id = "r01", name = "导师推荐信", desc = "获得 5 次升级奖励", icon = "relic_01" },
            new Relic { id = "r02", name = "实验白大褂", desc = "防御力 +30，元素增伤 +25%", icon = "relic_02" },
            new Relic { id = "r03", name = "早八闹钟", desc = "所有武器冷却 -40%，移动速度 +25%", icon = "relic_03" },
            new Relic { id = "r04", name = "蜗壳校园卡", desc = "元素附加率 +40%，元素增伤 +25%", icon = "relic_04" },
            new Relic { id = "r05", name = "哈基米", desc = "近战/贯穿攻击段数 +1，环绕伤害 +75%", icon = "relic_05" },
            new Relic { id = "r06", name = "学长的焚决", desc = "刷怪间隔 ×0.75，每击杀回 1 血，攻击力 +80%", icon = "relic_06" },
            new Relic { id = "r07", name = "肥宅快乐水", desc = "最大生命 +50，立刻回满血；血量 >40% 时冷却 -30%、武器伤害 +20%", icon = "relic_07" },
            new Relic { id = "r08", name = "实验安全手册", desc = "元素增伤 +50%，元素附加 +30%", icon = "relic_08" },
            new Relic { id = "r09", name = "AI 助手", desc = "暴击率 +40%，暴击伤害 +30%", icon = "relic_09" },
        };

        public static void Acquire(Relic r)
        {
            if (r == null || Has(r.id)) return;

            Mark(r.id);

            var player = PlayerController.Instance;

            switch (r.id)
            {
                case "r01":
                    for (int i = 0; i < 5; i++) TalentPanel.GrantBonusChoice();
                    break;

                case "r02":
                    DefenseFlat += 30f;
                    ElementalPct += 0.25f;
                    break;

                case "r03":
                    CooldownScale *= 0.6f;
                    MovePct += 0.25f;
                    break;

                case "r04":
                    ElementalApplyPct += 0.4f;
                    ElementalPct += 0.25f;
                    break;

                case "r05":
                    ExtraStrike += 1;
                    OrbitDamagePct += 0.75f;
                    break;

                case "r06":
                    SpawnIntervalScale *= 0.75f;
                    HealPerKill += 1f;
                    AttackPct += 0.8f;
                    break;

                case "r07":
                    if (player != null)
                    {
                        player.AddMaxHealth(50f, true);
                        player.HealToFull();
                    }
                    // 血量 >40% 时的冷却 -30% 与武器伤害 +20% 分别在 WeaponController.RelicCooldownScale 与 PlayerController.AttackPower 中动态判定
                    break;

                case "r08":
                    ElementalPct += 0.5f;
                    ElementalApplyPct += 0.3f;
                    break;

                case "r09":
                    CritChanceFlat += 0.4f;
                    CritDamageFlat += 0.3f;
                    break;
            }

            MapManager.Instance?.ShowToast($"获得圣遗物：{r.name}", 3f);
        }
    }
}
