using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 伤害结算管线。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【公式来自设计文档第 10 节「平衡边界」】
    ///
    ///   · 物理伤害：受防御力减伤，再乘（1 - 物理抗性%）
    ///   · 冰/状态伤害：**不受防御力减伤**，只受元素抗性影响
    ///   · 破甲：临时降低防御力，直接参与上面的防御力计算
    ///
    /// 【防御力为什么用除法曲线 d/(d+K) 而不是直接减法】
    ///  减法模型在高防御时会变成「完全免疫」，
    ///  除法曲线永远不会到 100%，只会越来越接近，
    ///  而且每点防御的收益递减 —— 这样后期堆防御不会失控。
    ///  K = 100 意味着：防御 100 减伤 50%，防御 300 减伤 75%。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public static class DamageCalculator
    {
        /// <summary>防御力曲线的半衰常数。越大越难堆减伤。</summary>
        public const float DefenseConstant = 100f;

        /// <summary>
        /// 三段式抗性倍率（参考原神抗性区，r = resistPercent / 100）：
        ///   · r &lt; 0       → 1 - r / 2       （负抗性收益减半，防减抗叠爆）
        ///   · 0 &lt;= r &lt; 0.75 → 1 - r         （线性减伤）
        ///   · r &gt;= 0.75   → 1 / (1 + 4 * r) （高抗平滑衰减，天然不免疫）
        /// </summary>
        public static float ResistMultiplier(float resistPercent)
        {
            float r = resistPercent * 0.01f;

            if (r < 0f) return 1f - r * 0.5f;
            if (r < 0.75f) return 1f - r;

            return 1f / (1f + 4f * r);
        }

        /// <summary>物理部分结算</summary>
        public static float Physical(float amount, float defense, float physicalResist)
        {
            if (amount <= 0f) return 0f;

            float d = Mathf.Max(0f, defense);
            float mitigation = d / (d + DefenseConstant);

            return amount * (1f - mitigation) * ResistMultiplier(physicalResist);
        }

        /// <summary>
        /// 元素 / 状态伤害结算（不走防御力）。
        ///
        /// 冰和火走**同一条**管线：都只看元素抗性。
        /// 这不是偷懒 —— 设计文档第 9 节明确写了
        /// 「燃烧伤害不受防御力减伤，但受元素抗性影响」，和冰霜是同一句话。
        /// 所以这里不需要按元素分支，传入的是已经选好的 elementResist。
        /// </summary>
        public static float Elemental(float amount, float elementResist)
        {
            if (amount <= 0f) return 0f;

            return amount * ResistMultiplier(elementResist);
        }

        /// <summary>冰元素结算（Elemental 的历史别名，保持旧调用点可读）</summary>
        public static float Frost(float amount, float elementResist) => Elemental(amount, elementResist);

        /// <summary>
        /// 结算一整次伤害（含冰元素附加拆分）。
        ///
        /// armorPierce 由调用方传入当前生效的破甲值，这里不持有状态 ——
        /// 破甲是「目标身上的一段临时状态」，归目标管。
        /// </summary>
        public static float Total(
            in DamageInfo info,
            float defense,
            float physicalResist,
            float elementResist,
            float armorPierce = 0f)
        {
            float amount = info.Amount;

            if (amount <= 0f) return 0f;

            float effectiveDefense = Mathf.Max(0f, defense - Mathf.Max(0f, armorPierce));

            // 持续伤害 / 纯元素伤害：不吃防御力
            if (info.IsDot
                || info.Element == ElementType.Frost
                || info.Element == ElementType.Fire
                || info.Element == ElementType.Poison
                || info.Element == ElementType.Electric)
            {
                return Elemental(amount, elementResist);
            }

            float frostPortion = Mathf.Clamp01(info.FrostPortion);
            float firePortion = Mathf.Clamp01(info.FirePortion);
            float poisonPortion = Mathf.Clamp01(info.PoisonPortion);
            float electricPortion = Mathf.Clamp01(info.ElectricPortion);

            // 四段元素附加加起来超过 100% 时按比例压低，避免凭空多出伤害
            float totalElement = frostPortion + firePortion + poisonPortion + electricPortion;

            if (totalElement > 1f)
            {
                float inv = 1f / totalElement;

                frostPortion *= inv;
                firePortion *= inv;
                poisonPortion *= inv;
                electricPortion *= inv;

                totalElement = 1f;
            }

            // 没有元素附加 → 纯物理
            if (totalElement <= 0.0001f)
            {
                return Physical(amount, effectiveDefense, physicalResist);
            }

            // 拆成若干段分别结算：物理吃防御，元素吃元素抗性
            float physicalAmount = amount * (1f - totalElement);

            float result = Physical(physicalAmount, effectiveDefense, physicalResist);

            if (frostPortion > 0.0001f) result += Elemental(amount * frostPortion, elementResist);
            if (firePortion > 0.0001f) result += Elemental(amount * firePortion, elementResist);
            if (poisonPortion > 0.0001f) result += Elemental(amount * poisonPortion, elementResist);
            if (electricPortion > 0.0001f) result += Elemental(amount * electricPortion, elementResist);

            return result;
        }

        /// <summary>玩家受到的伤害（玩家只有护甲，没有抗性表）</summary>
        public static float AgainstPlayer(float amount, float armor)
        {
            if (amount <= 0f) return 0f;

            float d = Mathf.Max(0f, armor);
            float mitigation = d / (d + DefenseConstant);

            return amount * (1f - mitigation);
        }
    }
}
