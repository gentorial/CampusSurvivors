using System;
using System.Collections.Generic;
using UnityEngine;

namespace Campus.EditorTools.SpeedrunBot
{
    /// <summary>
    /// 局内构筑与选卡策略：
    /// 统一处理升级三选一、圣遗物、配件装配/替换与满槽换武器弹窗（全部等过原生 inputGuard 后合法触发）。
    /// </summary>
    internal sealed class BotBuildPolicy
    {
        private readonly string corePref;
        private int actionCooldownFrames;
        private int rejectCounter;

        public BotBuildPolicy(string corePref)
        {
            this.corePref = string.IsNullOrEmpty(corePref) ? "fire" : corePref.ToLowerInvariant();
        }

        public void Reset()
        {
            actionCooldownFrames = 0;
            rejectCounter = 0;
        }

        public bool TickModals(PlayerController player)
        {
            if (actionCooldownFrames > 0) actionCooldownFrames--;

            // 1) 二级窗：换武器
            var swap = WeaponSwapPanel.Instance;
            if (swap != null && swap.IsOpen)
            {
                if (actionCooldownFrames == 0 && BotReflect.CanClickGuard(BotReflect.SwapGuard, swap, 0.25f))
                {
                    HandleWeaponSwap(swap);
                    actionCooldownFrames = 2;
                }
                return true;
            }

            // 2) 二级窗：配件安装 / 替换
            var partPanel = PartAssignPanel.Instance;
            if (partPanel != null && partPanel.IsOpen)
            {
                if (actionCooldownFrames == 0 && BotReflect.CanClickGuard(BotReflect.PartGuard, partPanel, 0.24f))
                {
                    HandlePartAssign(partPanel);
                    actionCooldownFrames = 2;
                }
                return true;
            }

            // 3) 圣遗物三选一
            var relic = RelicPanel.Instance;
            if (relic != null && relic.IsOpen)
            {
                if (actionCooldownFrames == 0 && BotReflect.CanClickGuard(BotReflect.RelicGuard, relic, 0.38f))
                {
                    HandleRelicPick(relic, player);
                    actionCooldownFrames = 2;
                }
                return true;
            }

            // 4) 升级三选一
            if (TalentPanel.IsOpen)
            {
                var tp = BotReflect.TalentCurrentInst?.GetValue(null) as TalentPanel;
                if (tp != null && actionCooldownFrames == 0 && BotReflect.CanClickGuard(BotReflect.TalentGuard, tp, 0.25f))
                {
                    HandleTalentPick(tp, player);
                    actionCooldownFrames = 2;
                }
                return true;
            }

            return false;
        }

        private void HandleWeaponSwap(WeaponSwapPanel swap)
        {
            var pending = BotReflect.SwapPending?.GetValue(swap) as WeaponConfig;
            var ctl = WeaponController.Instance;
            int worstIdx = -1;
            float worstScore = float.MaxValue;

            if (ctl != null && pending != null)
            {
                float pendingScore = ScoreWeapon(pending.weaponId, pending.displayName, 1);
                for (int i = 0; i < ctl.Weapons.Count; i++)
                {
                    var w = ctl.Weapons[i];
                    if (w?.Source == null) continue;
                    float s = ScoreWeapon(w.Source.weaponId, w.Source.displayName, w.Level) + w.PartCount * 10f;
                    if (s < worstScore)
                    {
                        worstScore = s;
                        worstIdx = i;
                    }
                }

                if (worstIdx >= 0 && pendingScore > worstScore + 12f)
                {
                    BotReflect.SwapChoose?.Invoke(swap, new object[] { worstIdx });
                    return;
                }
                rejectCounter++;
            }

            BotReflect.SwapCancel?.Invoke(swap, null);
        }

        private void HandlePartAssign(PartAssignPanel panel)
        {
            int modeVal = BotReflect.PartMode != null ? Convert.ToInt32(BotReflect.PartMode.GetValue(panel)) : 0;
            var curPart = BotReflect.PartCurrent?.GetValue(panel) as WeaponPartConfig;

            if (modeVal == 0) // PickWeapon
            {
                var cands = BotReflect.PartCandidates?.GetValue(panel) as List<WeaponRuntime>;
                var slotMap = BotReflect.PartSlotToCand?.GetValue(panel) as int[];
                int bestSlot = -1;
                float bestScore = float.NegativeInfinity;

                if (cands != null && slotMap != null)
                {
                    for (int slot = 0; slot < slotMap.Length; slot++)
                    {
                        int ci = slotMap[slot];
                        if (ci < 0 || ci >= cands.Count) continue;
                        var wr = cands[ci];
                        if (wr?.Source == null) continue;

                        float sc = ScorePartWeaponSynergy(curPart, wr);
                        if (wr.HasFreePartSlot) sc += 200f;
                        else if (curPart != null && FindWorsePartSlot(wr, curPart) >= 0) sc += 20f;
                        else sc -= 500f;

                        if (sc > bestScore)
                        {
                            bestScore = sc;
                            bestSlot = slot;
                        }
                    }
                }

                if (bestSlot >= 0 && bestScore > -100f)
                {
                    BotReflect.PartCardClick?.Invoke(panel, new object[] { bestSlot });
                }
                else
                {
                    rejectCounter++;
                    BotReflect.PartCancelClick?.Invoke(panel, null);
                }
                return;
            }

            // PickReplaceSlot
            var targetW = BotReflect.PartTargetWeapon?.GetValue(panel) as WeaponRuntime;
            int repIdx = (targetW != null && curPart != null) ? FindWorsePartSlot(targetW, curPart) : -1;
            if (repIdx >= 0)
            {
                BotReflect.PartReplaceClick?.Invoke(panel, new object[] { repIdx });
            }
            else
            {
                rejectCounter++;
                BotReflect.PartCancelClick?.Invoke(panel, null);
            }
        }

        private void HandleRelicPick(RelicPanel relic, PlayerController player)
        {
            var picks = BotReflect.RelicPicks?.GetValue(relic) as RelicState.Relic[];
            int bestIdx = 0;
            float bestScore = float.NegativeInfinity;
            float hpRatio = player.MaxHealth > 0f ? player.Health / player.MaxHealth : 1f;

            if (picks != null)
            {
                for (int i = 0; i < picks.Length; i++)
                {
                    if (picks[i] == null) continue;
                    float s = ScoreRelic(picks[i].id, hpRatio);
                    if (s > bestScore)
                    {
                        bestScore = s;
                        bestIdx = i;
                    }
                }
            }
            BotReflect.RelicCardClick?.Invoke(relic, new object[] { bestIdx });
        }

        private void HandleTalentPick(TalentPanel tp, PlayerController player)
        {
            var opts = BotReflect.TalentOptions?.GetValue(tp) as List<RewardOption>;
            if (opts == null || opts.Count == 0)
            {
                BotReflect.TalentCardClick?.Invoke(tp, new object[] { 0 });
                return;
            }

            int bestIdx = 0;
            float bestScore = float.NegativeInfinity;
            float hpRatio = player.MaxHealth > 0f ? player.Health / player.MaxHealth : 1f;
            var ctl = WeaponController.Instance;
            bool hasFreeWeaponSlot = ctl != null && ctl.HasFreeSlot;

            for (int i = 0; i < opts.Count; i++)
            {
                float s = ScoreRewardOption(opts[i], hpRatio, hasFreeWeaponSlot, rejectCounter > 2);
                if (s > bestScore)
                {
                    bestScore = s;
                    bestIdx = i;
                }
            }

            bool chosenOpensModal = opts[bestIdx] != null && opts[bestIdx].opensModal
                && !(hasFreeWeaponSlot && (opts[bestIdx].title ?? "").Contains("新武器"));
            if (rejectCounter > 5 && chosenOpensModal)
            {
                BotReflect.TalentSkipClick?.Invoke(tp, null);
                rejectCounter = 0;
            }
            else
            {
                if (!chosenOpensModal) rejectCounter = 0;
                BotReflect.TalentCardClick?.Invoke(tp, new object[] { bestIdx });
            }
        }

        public static float ScoreWeapon(string id, string title, int level)
        {
            float b = 50f;
            string k = (id ?? "") + " " + (title ?? "");
            if (k.Contains("B_04") || k.Contains("超计算机")) b = 108f;
            else if (k.Contains("G_01") || k.Contains("院士发射器")) b = 102f;
            else if (k.Contains("C_02") || k.Contains("激光翻页笔")) b = 95f;
            else if (k.Contains("D_02") || k.Contains("水杯投手")) b = 90f;
            else if (k.Contains("A_02") || k.Contains("新华词典")) b = 85f;
            else if (k.Contains("E_02") || k.Contains("旋转蜗壳")) b = 84f;
            else if (k.Contains("B_03") || k.Contains("点名粉笔头")) b = 81f;
            else if (k.Contains("B_01") || k.Contains("粉笔弹幕")) b = 75f;
            else if (k.Contains("C_01") || k.Contains("钢笔直刺")) b = 73f;
            else if (k.Contains("F_01") || k.Contains("绿色圆圈")) b = 71f;
            else if (k.Contains("A_03") || k.Contains("物理学圣剑")) b = 64f; // 1.0m 射程偏短，不宜压过中远程武器
            else if (k.Contains("A_01") || k.Contains("超重书包")) b = 60f;
            else if (k.Contains("C4_01") || k.Contains("民用C4")) b = 56f;
            else if (k.Contains("D_01") || k.Contains("墨渍")) b = 54f;
            else if (k.Contains("E_01") || k.Contains("无人机")) b = 52f;
            return b + (level - 1) * 9f;
        }

        private static int PartRank(WeaponPartConfig p)
        {
            if (p == null) return -1;
            string id = p.partId ?? p.name ?? "";
            if (id == "parts_S_C_018" || id == "parts_S_0_027") return 50;
            if (id == "parts_B_B_005" || id == "parts_B_A_012") return 46;
            if (id.Contains("_S_")) return 40;
            if (id.Contains("_A_")) return 32;
            if (id.Contains("_B_")) return 22;
            if (id.Contains("_C_")) return 10;
            return 5;
        }

        private static int FindWorsePartSlot(WeaponRuntime wr, WeaponPartConfig incoming)
        {
            int inRank = PartRank(incoming);
            int worstIdx = -1;
            int worstRank = inRank;
            for (int i = 0; i < wr.PartCount; i++)
            {
                var p = wr.Parts[i];
                if (p == null) return i;
                int r = PartRank(p);
                if (r < worstRank)
                {
                    worstRank = r;
                    worstIdx = i;
                }
            }
            return worstIdx;
        }

        private static float ScorePartWeaponSynergy(WeaponPartConfig part, WeaponRuntime wr)
        {
            float baseW = ScoreWeapon(wr.Source.weaponId, wr.Source.displayName, wr.Level);
            if (part == null) return baseW;
            string pid = part.partId ?? "";
            string wid = wr.Source.weaponId ?? "";

            // 黑板擦喷口（+3 子弹）：1 发变 4 发（×3.4 爆发）
            if (pid == "parts_B_B_005")
            {
                if (wid == "G_01") return 500f;
                if (wid == "B_04") return 440f;
                if (wid == "B_03") return 360f;
                return baseW;
            }
            // 欧米伽（CD 固定 0.15s）：激光翻页笔 2.7/0.15 = 18×/s
            if (pid == "parts_S_C_018")
            {
                if (wid == "C_02") return 520f;
                if (wid == "C_01") return 420f;
            }
            // 双持钢笔（近战攻击两次）
            if (pid == "parts_B_A_012")
            {
                if (wid == "A_02") return 450f;
                if (wid == "A_03") return 380f;
            }
            // Desk Reject（+85% 伤 +20% 暴击 +40% 斩杀，冷却 +35%）
            if (pid == "parts_S_0_027")
            {
                if (wid == "G_01" || wid == "B_04" || wid == "C_02") return baseW + 140f;
                if (wid == "E_02") return baseW + 120f;
            }
            if (pid == "parts_A_D_014" && wid == "D_02") return baseW + 120f;

            return baseW;
        }

        private static float ScoreRelic(string id, float hpRatio)
        {
            int meleePierceOrbit = 0;
            var ctl = WeaponController.Instance;
            if (ctl != null)
            {
                for (int i = 0; i < ctl.Weapons.Count; i++)
                {
                    var s = ctl.Weapons[i]?.Source;
                    if (s == null) continue;
                    if (s.type == WeaponType.Melee || s.type == WeaponType.Pierce || s.type == WeaponType.Orbit)
                        meleePierceOrbit++;
                }
            }

            switch (id)
            {
                case "r03": return 120f; // 冷却 -40%，移速 +25%
                case "r06": return 112f; // 攻击 +80%，刷怪 ×0.75，击杀回血
                case "r07": return hpRatio < 0.55f ? 125f : 106f; // 满血 + 冷却 -30% + 武器伤 +20%
                case "r01": return 96f;  // 5 次升级
                case "r09": return 92f;  // 暴击 +40%，暴伤 +30%
                case "r05": return meleePierceOrbit >= 2 ? 104f : (meleePierceOrbit == 1 ? 82f : 40f);
                case "r08": return 80f;
                case "r04": return 72f;
                case "r02": return hpRatio < 0.45f ? 85f : 55f;
                default: return 50f;
            }
        }

        private float ScoreRewardOption(RewardOption opt, float hpRatio, bool hasFreeWeaponSlot, bool avoidModal)
        {
            if (opt == null) return -999f;
            string title = opt.title ?? "";
            string effect = opt.effect ?? "";
            string all = title + " " + effect;

            float score = 20f;
            switch (opt.tier)
            {
                case CardTier.Legendary: score += 38f; break;
                case CardTier.Epic: score += 26f; break;
                case CardTier.Rare: score += 16f; break;
                case CardTier.Core: score += 10f; break;
            }

            bool isCoreCard = title.Contains("核心") || effect.Contains("元素核心")
                || title.Contains("放热") || title.Contains("电离") || title.Contains("病理") || title.Contains("零信任");
            if (isCoreCard)
            {
                score += 45f;
                bool isFire = all.Contains("火") || all.Contains("化材") || all.Contains("放热") || all.Contains("燃烧");
                bool isElec = all.Contains("雷") || all.Contains("物理") || all.Contains("电离") || all.Contains("感电");
                bool isPoison = all.Contains("毒") || all.Contains("生命") || all.Contains("病理") || all.Contains("中毒");
                bool isFrost = all.Contains("冰") || all.Contains("网安") || all.Contains("零信任") || all.Contains("寒冷");

                if (corePref == "fire") score += isFire ? 40f : (isElec ? 28f : (isPoison ? 18f : 6f));
                else if (corePref == "electric") score += isElec ? 40f : (isFire ? 28f : (isPoison ? 18f : 6f));
                else if (corePref == "poison") score += isPoison ? 40f : (isFire ? 28f : (isElec ? 18f : 6f));
                else score += isFrost ? 36f : (isFire ? 26f : 16f);
                return score;
            }

            // RewardDraftService.MakeNewWeaponOption 无论有无空槽都把 opensModal 设为 true
            bool isNewWeapon = title.Contains("新武器");
            if (avoidModal && opt.opensModal && !(isNewWeapon && hasFreeWeaponSlot)) score -= 220f;

            if (isNewWeapon)
            {
                float ws = ScoreWeapon("", title, 1);
                if (hasFreeWeaponSlot)
                {
                    int curCount = WeaponController.Instance != null ? WeaponController.Instance.Weapons.Count : 1;
                    // 前 3 槽迅速填满；第 4 槽避免塞低分武器稀释升级池
                    if (curCount <= 1) return score + ws + 120f;
                    if (curCount == 2) return score + ws + (ws >= 70f ? 95f : 40f);
                    return score + (ws >= 75f ? ws + 72f : ws * 0.4f);
                }
                return score + (ws >= 92f ? ws * 0.65f : -40f);
            }

            if (opt.isPart)
            {
                if (all.Contains("欧米伽") || all.Contains("固定变为0.15")) score += 165f;
                if (all.Contains("黑板擦喷口") || all.Contains("子弹数+3")) score += 155f;
                if (all.Contains("Desk Reject") || all.Contains("额外造成+40%")) score += 140f;
                if (all.Contains("双持钢笔") || all.Contains("攻击两次")) score += 125f;
                if (all.Contains("穿甲笔尖") || all.Contains("报销单")) score += 85f;
                if (all.Contains("液氮") || all.Contains("连击")) score += 65f;

                score += 34f;
                if (all.Contains("冷却−") || all.Contains("冷却-") || all.Contains("攻速")) score += 28f;
                if (all.Contains("伤害倍率+") || all.Contains("攻击") || all.Contains("暴击")) score += 24f;
                if (all.Contains("数量+") || all.Contains("连发") || all.Contains("弹道") || all.Contains("段数")) score += 30f;
                if (all.Contains("斩杀") || all.Contains("异常") || all.Contains("易伤") || all.Contains("穿透+")) score += 20f;
                if (all.Contains("冷却+") && !all.Contains("Desk Reject") && !all.Contains("伤害倍率+")) score -= 12f;
                return score;
            }

            float upgWs = ScoreWeapon("", title, 1);
            if (title.Contains("升级") || upgWs > 51f)
            {
                score += upgWs * 0.75f + 28f;
            }

            if (all.Contains("冷却") || all.Contains("攻速")) score += 24f;
            if (all.Contains("易伤") || all.Contains("爆燃") || all.Contains("引爆")) score += 24f;
            if (all.Contains("攻击") || all.Contains("伤害") || all.Contains("倍率")) score += 18f;
            if (all.Contains("暴击") || all.Contains("暴伤")) score += 17f;
            if (all.Contains("连锁") || all.Contains("电球") || all.Contains("燃烧") || all.Contains("自燃")) score += 16f;
            if (all.Contains("破甲") || all.Contains("防御降低") || all.Contains("穿透")) score += 14f;
            if (all.Contains("移速")) score += 10f;
            if (all.Contains("经验") || all.Contains("拾取")) score += 6f;

            if (hpRatio < 0.55f)
            {
                if (all.Contains("回血") || all.Contains("治疗") || all.Contains("护盾") || all.Contains("生命") || all.Contains("复活") || all.Contains("凤凰"))
                    score += 28f;
            }
            else if (all.Contains("凤凰") || all.Contains("复活"))
            {
                score += 12f;
            }

            return score;
        }
    }
}
