using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Campus
{
    /// <summary>单条升级三选一候选数据（纯领域结果，由 TalentPanel 负责渲染）。</summary>
    public sealed class RewardOption
    {
        public string title;
        public string comment;
        public string effect;
        public bool isPart;
        public bool opensModal;
        public Sprite icon;
        public Color iconColor = Color.white;
        public CardTier tier = CardTier.Normal;
        public string theme;
        public Action apply;
    }

    /// <summary>
    /// 升级三选一纯 C# 抽签与候选构建服务：
    /// 负责起始核心抽取、核心/武器/配件三类权重池组装、稀有度随等级缩放与加权无放回抽签。
    /// </summary>
    public static class RewardDraftService
    {
        /// <summary>BOSS 奖励加成：武器权重更高、高稀有度概率提升。</summary>
        public static bool BossRewardBoost;

        private static int bossChoicesLeft;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatic()
        {
            BossRewardBoost = false;
            bossChoicesLeft = 0;
        }

        public static void GrantBossBoost()
        {
            BossRewardBoost = true;
            bossChoicesLeft++;
        }

        /// <summary>
        /// 生成本次 3 个奖励候选写入 into；若本次为「开局起始核心选择」返回 true。
        /// </summary>
        public static bool BuildCandidates(
            TalentState talents,
            int playerLevel,
            List<RewardOption> into,
            Func<TalentState> resolveTalents,
            Action<WeaponConfig> acquireWeapon,
            Action<WeaponPartConfig> acquirePart)
        {
            into.Clear();

            var getTalents = resolveTalents ?? (() => TalentState.Current);

            // 开局第一次升级：先选一个起始核心，避免无核心导致天赋池为空
            if (talents == null || talents.Trees.Count == 0)
            {
                BuildStarterCores(into, getTalents);
                if (into.Count > 0) return true;
            }

            var talentPool = new List<RewardOption>(8);
            var talentWeights = new List<float>(8);
            var newWeaponPool = new List<RewardOption>(4);
            var newWeaponWeights = new List<float>(4);
            var weaponUpgradeOptions = new List<RewardOption>(8);
            var allPool = new List<RewardOption>(12);
            var allWeights = new List<float>(12);

            // ── 天赋节点 ──
            if (talents != null)
            {
                var nodes = talents.PickableNodes();
                if (nodes != null)
                {
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        var option = MakeTalentOption(nodes[i], talents, getTalents);
                        float weight = RarityWeight(nodes[i]);

                        talentPool.Add(option);
                        talentWeights.Add(weight);
                        allPool.Add(option);
                        allWeights.Add(weight);
                    }
                }
            }

            // ── 武器配件（有武器可装入或满槽可替换时入池）──
            var boot = GameBootstrap.Instance;
            var partCatalog = boot != null ? boot.WeaponParts : null;
            var weaponCtl = WeaponController.Instance;
            var partOptions = new List<RewardOption>(16);
            var partHasFreeSlot = new List<bool>(16);
            bool anyPartHasFreeSlot = false;

            if (partCatalog != null && weaponCtl != null)
            {
                for (int i = 0; i < partCatalog.Length; i++)
                {
                    var part = partCatalog[i];
                    if (part == null || !weaponCtl.CanAcquire(part)) continue;

                    bool hasFree = weaponCtl.HasFreeReceiver(part);
                    if (hasFree) anyPartHasFreeSlot = true;

                    var option = MakePartOption(part, acquirePart);
                    partOptions.Add(option);
                    partHasFreeSlot.Add(hasFree);
                    allPool.Add(option);
                    allWeights.Add(hasFree ? 1.2f : 0.65f);
                }
            }

            if (boot != null && boot.Config != null && boot.Config.logStatus)
            {
                Debug.Log($"[配件] 三选一候选池：可用配件 {partOptions.Count} 个（武器池共有 {partCatalog?.Length ?? 0} 个）");
            }

            // ── 新核心 ──
            var newCore = MakeNewCoreOption(talents, getTalents);
            if (newCore != null)
            {
                const float newCoreWeight = 2.6f;
                talentPool.Add(newCore);
                talentWeights.Add(newCoreWeight);
                allPool.Add(newCore);
                allWeights.Add(newCoreWeight);
            }

            // ── 无限通用强化卡（所有已装核心点满且无新核心可选时注入，避免后期三选一只能换装/跳过）──
            if (talentPool.Count == 0)
            {
                BuildInfiniteStatOptions(PlayerController.Instance, talentPool, talentWeights, allPool, allWeights);
            }

            // ── 武器（新武器 + 已有武器升级/无尽突破）──
            var weaponCatalog = boot != null ? boot.WeaponTypes : null;
            var weaponUpgradeWeights = new List<float>(8);
            if (weaponCtl != null && weaponCatalog != null)
            {
                for (int i = 0; i < weaponCatalog.Length; i++)
                {
                    var weapon = weaponCatalog[i];
                    if (weapon == null) continue;

                    if (!weaponCtl.Has(weapon))
                    {
                        float weight = weaponCtl.HasFreeSlot ? 1.3f : 0.35f;
                        var option = MakeNewWeaponOption(weapon, acquireWeapon);
                        newWeaponPool.Add(option);
                        newWeaponWeights.Add(weight);
                        allPool.Add(option);
                        allWeights.Add(weight);
                    }
                    else if (weaponCtl.CanLevelUp(weapon))
                    {
                        int curLv = weaponCtl.GetLevel(weapon);
                        float upWeight = curLv >= WeaponController.MaxLevel ? 0.95f : 1.1f;
                        var up = MakeWeaponUpgradeOption(weapon, curLv);
                        weaponUpgradeOptions.Add(up);
                        weaponUpgradeWeights.Add(upWeight);
                        allPool.Add(up);
                        allWeights.Add(upWeight);
                    }
                }
            }

            // ── 按类别权重独立抽取 3 格（核心 40 / 武器 25 / 配件 35）──
            CategoryWeights(out float wCore, out float wWeapon, out float wPart);

            int maxCores = TalentState.EffectiveMaxCores;
            if (talents != null && talents.Trees.Count < maxCores)
            {
                wCore *= 1.6f;
            }

            if (partOptions.Count > 0 && !anyPartHasFreeSlot)
            {
                wPart *= 0.6f;
            }

            if (boot != null && boot.Config != null && boot.Config.logStatus)
            {
                float totalW = Mathf.Max(0.001f, wCore + wWeapon + wPart);
                Debug.Log($"[奖励概率] 核心 {wCore / totalW:P0}｜武器 {wWeapon / totalW:P0}｜配件 {wPart / totalW:P0}"
                          + $"　池：核心节点 {talentPool.Count} / 新武器 {newWeaponPool.Count} / 武器升级 {weaponUpgradeOptions.Count} / 配件 {partOptions.Count}"
                          + $"　已装核心 {talents?.Trees.Count ?? 0}/{maxCores}");
            }

            var weaponPool = new List<RewardOption>(8);
            var weaponWeights = new List<float>(8);

            for (int i = 0; i < newWeaponPool.Count; i++)
            {
                weaponPool.Add(newWeaponPool[i]);
                weaponWeights.Add(newWeaponWeights[i] * RarityFactor(newWeaponPool[i].tier, playerLevel));
            }

            for (int i = 0; i < weaponUpgradeOptions.Count; i++)
            {
                weaponPool.Add(weaponUpgradeOptions[i]);
                weaponWeights.Add(weaponUpgradeWeights[i] * RarityFactor(weaponUpgradeOptions[i].tier, playerLevel));
            }

            var partWeights = new List<float>(partOptions.Count);
            for (int i = 0; i < partOptions.Count; i++)
            {
                float slotFactor = partHasFreeSlot[i] ? 1f : 0.55f;
                partWeights.Add(RarityFactor(partOptions[i].tier, playerLevel) * slotFactor);
            }

            for (int slot = 0; slot < 3; slot++)
            {
                float total = wCore + wWeapon + wPart;
                float roll = UnityEngine.Random.value * total;

                bool TryCategory(int cat, out List<RewardOption> pool, out List<float> weights)
                {
                    switch (cat)
                    {
                        case 0: pool = talentPool; weights = talentWeights; break;
                        case 1: pool = weaponPool; weights = weaponWeights; break;
                        default: pool = partOptions; weights = partWeights; break;
                    }
                    return pool != null && pool.Count > 0;
                }

                int pick = roll < wCore ? 0 : roll < wCore + wWeapon ? 1 : 2;
                if (!TryCategory(pick, out var pool0, out var weights0))
                {
                    for (int alt = 0; alt < 3; alt++)
                    {
                        if (alt != pick && TryCategory(alt, out pool0, out weights0)) break;
                    }
                }

                if (pool0 != null && pool0.Count > 0)
                {
                    DrawWeighted(pool0, weights0, 1, into);
                }
            }

            // 兜底：候选不足 3 个时从混合池补齐
            if (into.Count < 3 && allPool.Count > 0)
            {
                RemoveDrawn(allPool, allWeights, into);
                DrawWeighted(allPool, allWeights, 3 - into.Count, into);
            }

            // 消耗一次 BOSS 奖励加成
            if (BossRewardBoost)
            {
                bossChoicesLeft--;
                if (bossChoicesLeft <= 0) BossRewardBoost = false;
            }

            return false;
        }

        public static void CategoryWeights(out float core, out float weapon, out float part)
        {
            if (BossRewardBoost)
            {
                core = 30f;
                weapon = 40f;
                part = 30f;
                return;
            }

            core = 40f;
            weapon = 25f;
            part = 35f;
        }

        public static float RarityFactor(CardTier tier, int level)
        {
            float t = Mathf.Clamp01((level - 1) / 24f);
            float factor;
            switch (tier)
            {
                case CardTier.Legendary: factor = Mathf.Lerp(0.25f, 1.6f, t); break;
                case CardTier.Epic: factor = Mathf.Lerp(0.6f, 1.8f, t); break;
                case CardTier.Rare: factor = Mathf.Lerp(0.9f, 1.6f, t); break;
                default: factor = Mathf.Lerp(1.4f, 1.0f, t); break;
            }

            if (BossRewardBoost)
            {
                factor *= (tier != CardTier.Core && tier >= CardTier.Epic) ? 1.6f : 1.15f;
            }

            return Mathf.Max(0.05f, factor);
        }

        private static float RarityWeight(TalentNode node)
        {
            switch (node.tier)
            {
                case 1: return 1.4f;
                case 2: return 1.0f;
                case 3: return 0.8f;
                default: return 0.6f;
            }
        }

        public static RewardOption MakeNewCoreOption(TalentState talents, Func<TalentState> resolveTalents = null)
        {
            if (talents == null || talents.Trees.Count >= TalentState.EffectiveMaxCores) return null;

            var boot = GameBootstrap.Instance;
            var trees = boot != null ? boot.TalentTrees : null;
            if (trees == null || trees.Length == 0) return null;

            // 等权随机抽取未拥有的核心，确保 4 个核心均可作为第 2/3 核心出现
            var available = new List<TalentTreeConfig>(trees.Length);
            for (int i = 0; i < trees.Length; i++)
            {
                var tree = trees[i];
                if (tree != null && !talents.HasCore(tree.coreType))
                {
                    available.Add(tree);
                }
            }

            if (available.Count == 0) return null;

            var pick = available[UnityEngine.Random.Range(0, available.Count)];
            return MakeCoreOption(pick, CoreUnlockHint(pick), resolveTalents ?? (() => talents));
        }

        private static void BuildStarterCores(List<RewardOption> into, Func<TalentState> resolveTalents)
        {
            var boot = GameBootstrap.Instance;
            var trees = boot != null ? boot.TalentTrees : null;
            if (trees == null || trees.Length == 0) return;

            var pool = new List<TalentTreeConfig>(trees.Length);
            for (int i = 0; i < trees.Length; i++)
            {
                if (trees[i] != null) pool.Add(trees[i]);
            }

            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            int take = Mathf.Min(3, pool.Count);
            for (int i = 0; i < take; i++)
            {
                var option = MakeCoreOption(pool[i], "选择后即可投入该核心的天赋节点", resolveTalents);
                if (option != null) into.Add(option);
            }
        }

        public static RewardOption MakeCoreOption(
            TalentTreeConfig tree, string effect, Func<TalentState> resolveTalents)
        {
            if (tree == null) return null;

            string branches = BranchListOf(tree);
            return new RewardOption
            {
                title = $"<color=#ffd479>核心</color> · {tree.FullCoreName}",
                comment = $"{(tree.nodes != null ? tree.nodes.Length : 0)} 节点",
                effect = string.IsNullOrEmpty(branches)
                    ? effect
                    : $"<size=22><color=#6f96b0>{branches}</color></size>\n{effect}",
                icon = UiFlatKit.CoreEmblem(tree.coreType) ?? tree.icon,
                iconColor = CoreIconColor(tree),
                tier = CardTier.Core,
                theme = UiFlatKit.CoreTheme(tree.coreType),
                apply = () =>
                {
                    var state = resolveTalents != null ? resolveTalents() : TalentState.Current;
                    if (state != null) state.AddTree(tree);
                },
            };
        }

        public static RewardOption MakeTalentOption(
            TalentNode node, TalentState talents, Func<TalentState> resolveTalents = null)
        {
            int rank = talents != null ? talents.GetRank(node) : 0;
            string dots = new string('●', rank) + new string('○', Mathf.Max(0, node.MaxRank - rank));
            var tree = talents != null ? talents.TreeOfNode(node) : null;
            string core = tree != null ? tree.FullCoreName : "";
            string branch = node.branchName;
            string tier = UiFlatKit.TierMark(node.tier);

            string title = string.IsNullOrEmpty(core)
                ? $"{branch} {tier}"
                : $"<size=26><color=#8fa8c0>{core}</color></size>   <color=#9fd8ff>{branch}</color> {tier}   <size=26>{dots}</size>";

            var sb = new StringBuilder(240);
            string tag = talents != null ? talents.BranchTagOfNode(node) : "";
            if (!string.IsNullOrEmpty(tag))
            {
                sb.Append($"<size=20><color=#6f96b0>{tag}</color></size>\n");
            }

            sb.Append($"<size=22>{node.description}</size>");

            string table = RankTable(node, rank);
            if (!string.IsNullOrEmpty(table))
            {
                sb.Append($"\n<size=21>{table}</size>");
            }

            sb.Append('\n');
            if (rank >= node.MaxRank)
            {
                sb.Append($"<size=21><color=#ffd479>满级：{StripMaxPrefix(node.maxRankDescription)}</color></size>");
            }
            else
            {
                int targetRank = Mathf.Min(node.MaxRank, rank + 2);
                sb.Append($"<size=21><color=#8fe0ff>升级后 Lv.{targetRank}：{UiFlatKit.FormatRankValue(node.effect, node.ValueAt(targetRank))}</color></size>");

                if (!string.IsNullOrEmpty(node.maxRankDescription))
                {
                    sb.Append($"\n<size=19><color=#c8a860>满级：{StripMaxPrefix(node.maxRankDescription)}</color></size>");
                }
            }

            return new RewardOption
            {
                title = title,
                comment = "",
                effect = sb.ToString(),
                icon = tree != null ? (UiFlatKit.CoreEmblem(tree.coreType) ?? tree.icon) : null,
                iconColor = CoreIconColor(tree),
                tier = CardTier.Core,
                theme = tree != null ? UiFlatKit.CoreTheme(tree.coreType) : null,
                apply = () =>
                {
                    var state = resolveTalents != null ? resolveTalents() : (talents ?? TalentState.Current);
                    if (state != null) state.InvestTwice(node);
                },
            };
        }

        public static RewardOption MakePartOption(WeaponPartConfig part, Action<WeaponPartConfig> acquirePart)
        {
            var ctl = WeaponController.Instance;
            var receivers = ctl != null ? ctl.FindReceivers(part) : null;
            int receiverCount = receivers != null ? receivers.Count : 0;
            var receiver = receiverCount > 0 ? receivers[0] : null;

            int freeCount = 0;
            if (receivers != null)
            {
                for (int i = 0; i < receivers.Count; i++)
                {
                    if (receivers[i] != null && receivers[i].HasFreePartSlot) freeCount++;
                }
            }

            string target = receiver != null && receiver.Source != null ? receiver.Source.displayName : "武器";
            string typeTag = part.anyWeapon ? "通用" : UiFlatKit.WeaponTypeLabel(part.weaponType);
            string color = UiFlatKit.RarityHex(part.rarity);

            string comment;
            if (receiverCount > 1)
            {
                if (freeCount == receiverCount)
                    comment = $"[{typeTag}] 可选择装到 {receiverCount} 把武器之一";
                else if (freeCount == 0)
                    comment = $"[{typeTag}] 可替换 {receiverCount} 把满槽武器之一的配件";
                else
                    comment = $"[{typeTag}] 可装入或替换 {receiverCount} 把武器之一";
            }
            else if (receiver != null && !receiver.HasFreePartSlot)
            {
                comment = $"[{typeTag}] 替换 {target} 的配件（{receiver.PartCount}/{WeaponRuntime.MaxParts} 已满）";
            }
            else
            {
                comment = $"[{typeTag}] 装到 {target}（{receiver?.PartCount ?? 0}/{WeaponRuntime.MaxParts}）";
            }

            return new RewardOption
            {
                title = $"<color={color}>配件</color> · {part.displayName}",
                comment = comment,
                effect = part.BuildEffectText(),
                isPart = true,
                opensModal = true,
                icon = UiFlatKit.PartIcon(part),
                iconColor = UiFlatKit.RarityIconColor(part.rarity),
                tier = UICardStyle.FromShop(part.rarity),
                apply = () => acquirePart?.Invoke(part),
            };
        }

        public static RewardOption MakeNewWeaponOption(WeaponConfig weapon, Action<WeaponConfig> acquireWeapon)
        {
            string stats = $"倍率 {weapon.damageMultiplier:0.##} · CD {weapon.SafeCooldown:0.##}s";
            if (weapon.count > 1) stats += $" · {weapon.count} 发";
            if (weapon.IsUnlimitedPierce) stats += " · 穿透∞";
            else if (weapon.pierce > 0) stats += $" · 穿透 {weapon.pierce}";

            return new RewardOption
            {
                title = $"<color=#ffd479>新武器</color> · {weapon.displayName}   <size=24>{UiFlatKit.WeaponTypeLabel(weapon.type)}</size>",
                comment = stats,
                effect = string.IsNullOrEmpty(weapon.cardHint) ? "装备后自动索敌开火" : weapon.cardHint,
                icon = UiFlatKit.WeaponIcon(weapon),
                iconColor = new Color(0.75f, 0.85f, 1f, 0.85f),
                tier = weapon.cardTier,
                opensModal = true,
                apply = () => acquireWeapon?.Invoke(weapon),
            };
        }

        /// <summary>构建可无限叠加的通用属性强化卡（核心池抽空后填充核心槽位）。</summary>
        public static void BuildInfiniteStatOptions(
            PlayerController playerRef,
            List<RewardOption> pool,
            List<float> weights,
            List<RewardOption> allPool = null,
            List<float> allWeights = null)
        {
            if (pool == null || weights == null) return;

            PlayerController ResolvePlayer() => playerRef != null ? playerRef : PlayerController.Instance;

            void Add(string name, string tag, string effectText, Color col, CardTier tier, float w, Action<PlayerController> onApply)
            {
                var opt = new RewardOption
                {
                    title = $"<color=#ffd479>通用强化</color> · {name}",
                    comment = tag,
                    effect = effectText,
                    icon = null,
                    iconColor = col,
                    tier = tier,
                    apply = () =>
                    {
                        var p = ResolvePlayer();
                        if (p != null) onApply(p);
                    },
                };

                pool.Add(opt);
                weights.Add(w);
                if (allPool != null && allWeights != null)
                {
                    allPool.Add(opt);
                    allWeights.Add(w);
                }
            }

            var currentPlayer = ResolvePlayer();
            bool critCapped = currentPlayer != null && currentPlayer.CritChance >= 0.999f;

            Add("火力超频", "可无限叠加",
                "永久攻击力 <color=#ffd479>+12%</color>\n（与等级成长、圣遗物叠乘）",
                new Color(1f, 0.56f, 0.40f, 0.95f), CardTier.Epic, 1.35f,
                p => p.ApplyTrinket(TrinketStat.AttackPct, 0.12f));

            Add("元素共振", "可无限叠加",
                "永久元素增伤 <color=#7ae6ff>+15%</color>\n（提升火 / 冰 / 毒 / 雷与状态伤害）",
                new Color(0.48f, 0.90f, 1f, 0.95f), CardTier.Epic, 1.20f,
                p => p.ApplyTrinket(TrinketStat.ElementalDamage, 0.15f));

            if (critCapped)
            {
                Add("致命聚焦", "暴击已满 · 溢出转化",
                    "永久暴击伤害 <color=#ffd479>+30%</color>",
                    new Color(1f, 0.83f, 0.47f, 0.95f), CardTier.Epic, 1.15f,
                    p => p.ApplyTrinket(TrinketStat.CritDamage, 0.30f));
            }
            else
            {
                Add("致命聚焦", "可无限叠加",
                    "永久暴击率 <color=#ffd479>+4%</color> · 暴击伤害 <color=#ffd479>+20%</color>",
                    new Color(1f, 0.83f, 0.47f, 0.95f), CardTier.Epic, 1.15f,
                    p =>
                    {
                        p.ApplyTrinket(TrinketStat.CritChance, 0.04f);
                        p.ApplyTrinket(TrinketStat.CritDamage, 0.20f);
                    });
            }

            Add("极速运转", "可无限叠加",
                "永久攻击速度 <color=#7affb8>+12%</color>\n（同步提升环绕武器转速与 DPS）",
                new Color(0.48f, 1f, 0.72f, 0.95f), CardTier.Rare, 1.10f,
                p => p.ApplyTrinket(TrinketStat.AttackSpeed, 0.12f));

            Add("生命扩容", "可无限叠加",
                "最大生命 <color=#ff8aa0>+12%</color>，并立刻回复 <color=#7affb8>15%</color> 生命",
                new Color(1f, 0.48f, 0.56f, 0.95f), CardTier.Rare, 1.00f,
                p =>
                {
                    p.ApplyTrinket(TrinketStat.MaxHealthPct, 0.12f);
                    p.Heal(p.MaxHealth * 0.15f);
                });

            Add("护甲硬化", "可无限叠加",
                "永久护甲 <color=#9eb8e6>+6</color>，并立刻回复 <color=#7affb8>20%</color> 生命",
                new Color(0.62f, 0.72f, 0.90f, 0.95f), CardTier.Rare, 0.90f,
                p =>
                {
                    p.ApplyTrinket(TrinketStat.Defense, 6f);
                    p.Heal(p.MaxHealth * 0.20f);
                });
        }

        public static RewardOption MakeWeaponUpgradeOption(WeaponConfig weapon, int level)
        {
            var controller = WeaponController.Instance;
            int next = level + 1;
            string effect = $"伤害 ×{WeaponController.DamageScaleOf(next):0.00} · 冷却 ×{WeaponController.CooldownScaleOf(next):0.00}";
            string title;
            if (next >= WeaponController.EffectiveMaxLevel)
            {
                title = $"{weapon.displayName} Lv.{level} → <color=#ffd479>{next}（满级）</color>";
            }
            else if (next > WeaponController.MaxLevel)
            {
                title = $"{weapon.displayName} Lv.{level} → <color=#ffd479>{next}（突破）</color>";
            }
            else
            {
                title = $"{weapon.displayName} Lv.{level} → {next}";
            }

            return new RewardOption
            {
                title = title,
                comment = $"倍率 {weapon.damageMultiplier:0.##} · CD {weapon.SafeCooldown:0.##}s · {UiFlatKit.WeaponTypeLabel(weapon.type)}",
                effect = effect,
                icon = UiFlatKit.WeaponIcon(weapon),
                iconColor = new Color(0.75f, 0.85f, 1f, 0.85f),
                tier = weapon.cardTier,
                apply = () => { if (controller != null) controller.LevelUp(weapon); },
            };
        }

        // ── 内部工具 ──────────────────────────────────────────────

        private static string CoreUnlockHint(TalentTreeConfig tree)
        {
            switch (tree.coreType)
            {
                case TalentCore.Fire: return "解锁后可用升级点数投入放热反应天赋";
                case TalentCore.Frost: return "解锁后可用升级点数投入零信任天赋";
                case TalentCore.Poison: return "解锁后可用升级点数投入病理扩散天赋";
                case TalentCore.Electric: return "解锁后可用升级点数投入电离链式天赋";
                default: return $"解锁后可用升级点数投入{tree.coreName}天赋";
            }
        }

        private static Color CoreIconColor(TalentTreeConfig tree)
        {
            if (tree == null) return new Color(0.80f, 0.80f, 0.80f, 0.85f);
            Color c = UiFlatKit.CoreAccentColor(tree.coreType);
            return new Color(c.r, c.g, c.b, 0.85f);
        }

        private static string BranchListOf(TalentTreeConfig tree)
        {
            if (tree?.nodes == null) return "";

            int branchCount = tree.BranchCount;
            var names = new List<string>(branchCount);

            for (int b = 0; b < branchCount; b++)
            {
                foreach (var n in tree.nodes)
                {
                    if (n == null || n.branchIndex != b || n.tier != 1) continue;
                    if (!string.IsNullOrEmpty(n.branchName)) names.Add(n.branchName);
                    break;
                }
            }

            return string.Join(" / ", names);
        }

        private static string RankTable(TalentNode node, int currentRank)
        {
            if (node?.rankValues == null || node.rankValues.Length == 0) return "";

            var sb = new StringBuilder(96);
            for (int i = 0; i < node.rankValues.Length; i++)
            {
                int rank = i + 1;
                if (sb.Length > 0) sb.Append("  ·  ");

                string value = UiFlatKit.FormatRankValue(node.effect, node.rankValues[i]);
                sb.Append(rank <= currentRank
                    ? $"<color=#9fe0ff>{rank}级 {value}</color>"
                    : $"<color=#7f8b99>{rank}级 {value}</color>");
            }

            return sb.ToString();
        }

        private static string StripMaxPrefix(string desc)
        {
            if (string.IsNullOrEmpty(desc)) return "";
            const string prefix = "满级：";
            return desc.StartsWith(prefix) ? desc.Substring(prefix.Length) : desc;
        }

        private static void RemoveDrawn(List<RewardOption> pool, List<float> weights, List<RewardOption> drawn)
        {
            for (int i = 0; i < drawn.Count; i++)
            {
                int index = pool.IndexOf(drawn[i]);
                if (index < 0) continue;

                pool.RemoveAt(index);
                weights.RemoveAt(index);
            }
        }

        private static void DrawWeighted(
            List<RewardOption> pool, List<float> weights, int count, List<RewardOption> into)
        {
            for (int pick = 0; pick < count; pick++)
            {
                if (pool.Count == 0) return;

                float total = 0f;
                for (int i = 0; i < weights.Count; i++) total += weights[i];
                if (total <= 0f) return;

                float roll = UnityEngine.Random.value * total;
                int chosen = pool.Count - 1;

                for (int i = 0; i < pool.Count; i++)
                {
                    if (roll < weights[i])
                    {
                        chosen = i;
                        break;
                    }
                    roll -= weights[i];
                }

                into.Add(pool[chosen]);
                pool.RemoveAt(chosen);
                weights.RemoveAt(chosen);
            }
        }
    }
}
