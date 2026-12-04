using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 敌人身上的状态效果：寒冷 / 冻结 / 沉默 / 破甲 / 减速。
    ///
    /// 【为什么是普通 class 而不是 MonoBehaviour】
    ///  状态每帧只是几个浮点数比较，挂一个组件上去是浪费。
    ///  敌人从池里取出时 Spawn() 里 Reset() 一次即可，
    ///  也不会有「组件残留状态」这种池化经典 bug。
    /// </summary>
    public sealed class EnemyStatus
    {
        /// <summary>寒冷叠层（0 ~ coldMaxStacks）</summary>
        public int ColdStacks;

        /// <summary>寒冷到期时间</summary>
        public float ColdExpireTime;

        /// <summary>冻结到期时间</summary>
        public float FreezeUntil;

        /// <summary>冻结开始时间（用于判断「冻结结束」事件）</summary>
        public float FreezeStartTime;

        /// <summary>沉默到期时间</summary>
        public float SilenceUntil;

        /// <summary>破甲数值与到期时间</summary>
        public float ArmorPierce;
        public float ArmorPierceUntil;

        /// <summary>额外减速（冰霜地面等），与寒冷减速叠加</summary>
        public float ExtraSlow;
        public float ExtraSlowUntil;

        /// <summary>下一次允许触发寒冷的时间（内置 CD）</summary>
        public float NextColdAllowedTime;

        /// <summary>冻结期间是否已经结算过「冻结结束」事件</summary>
        public bool FreezeEndHandled;

        // ── 火焰（火焰核心）──

        /// <summary>燃烧层：每层独立计时、独立跳伤</summary>
        public readonly BurnStack Burn = new BurnStack();

        /// <summary>余烬层数</summary>
        public int EmberStacks;

        /// <summary>余烬到期时间</summary>
        public float EmberExpireTime;

        /// <summary>下一次允许点火的时间（内置 CD）</summary>
        public float NextBurnAllowedTime;

        /// <summary>下一次允许爆炸的时间（爆炸内置 CD）</summary>
        public float NextExplosionTime;

        /// <summary>额外易伤（2-1 满级：爆炸后 3 秒燃烧易伤）</summary>
        public float BonusVulnerability;

        public float BonusVulnerabilityUntil;

        /// <summary>是否正在燃烧</summary>
        public bool IsBurning => Burn.IsBurning;

        // ── 剧毒 ──

        /// <summary>中毒层数</summary>
        public int PoisonStacks;

        /// <summary>中毒到期时间</summary>
        public float PoisonExpireTime;

        /// <summary>下一次毒伤跳伤时间</summary>
        public float NextPoisonTick;

        /// <summary>下一次允许上毒的时间（内置 CD）</summary>
        public float NextPoisonAllowedTime;

        /// <summary>下一次允许「状态伤害传播中毒」的时间（4-1 内置 CD）</summary>
        public float NextPoisonSpreadTime;

        /// <summary>下一次允许「余烬重燃」的时间（火 2-3 内置 CD）</summary>
        public float NextEmberRelightTime;

        /// <summary>元素抗性削减（2-3 / 4-3 传播时施加）</summary>
        public float ResistDown;
        public float ResistDownUntil;

        /// <summary>中毒易伤（2-4，取最大值不叠加）</summary>
        public float PoisonVuln;
        public float PoisonVulnUntil;

        /// <summary>受到状态伤害加成（4-3 传播减益）</summary>
        public float StatusDamageTakenUp;
        public float StatusDamageTakenUpUntil;

        public bool IsPoisoned => PoisonStacks > 0;

        // ── 电 ──

        /// <summary>感电层数</summary>
        public int ShockStacks;

        /// <summary>感电到期时间（叠层刷新，不像燃烧/毒那样每层独立）</summary>
        public float ShockExpireTime;

        /// <summary>下一次允许感电的时间（内置 CD）</summary>
        public float NextShockAllowedTime;

        /// <summary>下一次允许连锁的时间（连锁内置 CD）</summary>
        public float NextChainTime;

        /// <summary>下一次允许「连锁获得充能」的时间（3-3 内置 CD）</summary>
        public float NextChargeOnChainTime;

        /// <summary>下一次允许电球打断的时间（打断内置 CD）</summary>
        public float NextOrbInterruptTime;

        /// <summary>受到雷伤提升（4-4 满级：电球击中后施加）</summary>
        public float ElectricAmp;
        public float ElectricAmpUntil;

        public bool IsShocked => ShockStacks > 0;

        /// <summary>当前生效的雷伤提升</summary>
        public float ActiveElectricAmp(float now) => now < ElectricAmpUntil ? ElectricAmp : 0f;

        public bool IsFrozen(float now) => now < FreezeUntil;

        public bool IsSilenced(float now) => now < SilenceUntil;

        /// <summary>当前破甲是否生效</summary>
        public float ActiveArmorPierce(float now) => now < ArmorPierceUntil ? ArmorPierce : 0f;

        /// <summary>额外减速是否生效</summary>
        public float ActiveExtraSlow(float now) => now < ExtraSlowUntil ? ExtraSlow : 0f;

        public void Reset()
        {
            ColdStacks = 0;
            ColdExpireTime = 0f;
            FreezeUntil = 0f;
            FreezeStartTime = 0f;
            SilenceUntil = 0f;
            ArmorPierce = 0f;
            ArmorPierceUntil = 0f;
            ExtraSlow = 0f;
            ExtraSlowUntil = 0f;
            NextColdAllowedTime = 0f;
            FreezeEndHandled = true;

            // 火焰状态必须一起清：池化对象如果残留燃烧层，
            // 下次取出来会凭空开始掉血（而且看起来像是"新怪自己烧起来了"）
            Burn.Reset();
            EmberStacks = 0;
            EmberExpireTime = 0f;
            NextBurnAllowedTime = 0f;
            NextExplosionTime = 0f;
            BonusVulnerability = 0f;
            BonusVulnerabilityUntil = 0f;

            // 中毒状态同理：池化残留会让新怪凭空持续掉血
            PoisonStacks = 0;
            PoisonExpireTime = 0f;
            NextPoisonTick = 0f;
            NextPoisonAllowedTime = 0f;
            NextPoisonSpreadTime = 0f;
            NextEmberRelightTime = 0f;

            ResistDown = 0f;
            ResistDownUntil = 0f;
            PoisonVuln = 0f;
            PoisonVulnUntil = 0f;
            StatusDamageTakenUp = 0f;
            StatusDamageTakenUpUntil = 0f;

            // 感电状态同样要清，否则池化后新怪凭空带电
            ShockStacks = 0;
            ShockExpireTime = 0f;
            NextShockAllowedTime = 0f;
            NextChainTime = 0f;
            NextChargeOnChainTime = 0f;
            NextOrbInterruptTime = 0f;
            ElectricAmp = 0f;
            ElectricAmpUntil = 0f;
        }

        /// <summary>寒冷是否已过期（过期后层数清零）</summary>
        public bool ColdExpired(float now) => ColdStacks > 0 && now >= ColdExpireTime;
    }
}
