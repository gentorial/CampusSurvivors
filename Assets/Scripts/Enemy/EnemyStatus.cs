using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 带到期时间的单值减益（取最大值、自动过期）。
    ///
    /// 【根因消除】
    ///  旧代码把数值与到期时间拆成两枚裸 public float，调用方写 Mathf.Max(old, new)
    ///  时容易遗漏过期判定导致旧高值污染新减益。封装为值类型后，读写都按时刻 now 判定过期，
    ///  过期污染在结构上不可能发生。
    /// </summary>
    public struct TimedMaxStat
    {
        private float value;
        private float until;

        /// <summary>在时刻 now 的有效值；已过期自动返回 0。</summary>
        public float Active(float now) => now < until ? value : 0f;

        /// <summary>当前是否处于有效期内。</summary>
        public bool IsActive(float now) => now < until && value > 0f;

        /// <summary>施加或刷新：未过期时保留较高值与较晚到期时间，已过期则直接用新值覆盖。</summary>
        public void ApplyMax(float newValue, float duration, float now)
        {
            if (newValue <= 0f || duration <= 0f) return;

            float current = now < until ? value : 0f;
            float newUntil = now + duration;

            value = Mathf.Max(current, newValue);
            until = now < until ? Mathf.Max(until, newUntil) : newUntil;
        }

        /// <summary>减速专用（自动限幅 0~1）：未过期时保留较强减速与较晚到期时间。</summary>
        public void ApplySlow(float newValue, float duration, float now)
        {
            ApplyMax(Mathf.Clamp01(newValue), duration, now);
        }

        /// <summary>重置归零。</summary>
        public void Reset()
        {
            value = 0f;
            until = 0f;
        }
    }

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

        /// <summary>破甲（自动过期、取最大值）</summary>
        public TimedMaxStat ArmorPierce;

        /// <summary>额外减速（冰霜地面等，自动过期、取最大值）</summary>
        public TimedMaxStat ExtraSlow;

        /// <summary>下一次允许触发寒冷的时间（内置 CD）</summary>
        public float NextColdAllowedTime;

        /// <summary>冻结期间是否已经结算过「冻结结束」事件</summary>
        public bool FreezeEndHandled;

        /// <summary>是否处于冰霜地面上的到期时间戳（冰 3-4 蜜罐标记用）</summary>
        public float FrostGroundUntil;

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
        public TimedMaxStat BonusVulnerability;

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
        public TimedMaxStat ResistDown;

        /// <summary>中毒易伤（2-4，取最大值不叠加）</summary>
        public TimedMaxStat PoisonVuln;

        /// <summary>受到状态伤害加成（4-3 传播减益）</summary>
        public TimedMaxStat StatusDamageTakenUp;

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

        /// <summary>受到雷伤提升（3-4 满级：电球击中后施加）</summary>
        public TimedMaxStat ElectricAmp;

        public bool IsShocked => ShockStacks > 0;

        /// <summary>当前生效的雷伤提升</summary>
        public float ActiveElectricAmp(float now) => ElectricAmp.Active(now);

        public bool IsFrozen(float now) => now < FreezeUntil;

        /// <summary>是否带有任意元素异常状态（寒冷 / 冻结 / 燃烧 / 余烬 / 中毒 / 感电）。</summary>
        public bool HasAnyElementalStatus(float now)
        {
            return ColdStacks > 0
                || IsFrozen(now)
                || IsBurning
                || EmberStacks > 0
                || IsPoisoned
                || ShockStacks > 0;
        }

        public bool IsSilenced(float now) => now < SilenceUntil;

        /// <summary>当前是否位于冰霜地面上。</summary>
        public bool IsOnFrostGround(float now) => now < FrostGroundUntil;

        /// <summary>当前破甲是否生效</summary>
        public float ActiveArmorPierce(float now) => ArmorPierce.Active(now);

        /// <summary>额外减速是否生效</summary>
        public float ActiveExtraSlow(float now) => ExtraSlow.Active(now);

        /// <summary>施加额外减速（冰霜地面/光环等），与寒冷减速叠加。</summary>
        public void ApplySlow(float slow, float duration)
        {
            if (slow <= 0f || duration <= 0f) return;

            ExtraSlow.ApplySlow(slow, duration, Time.time);
        }

        /// <summary>破甲：临时削防（武器破甲、剧毒传播减益共用）。</summary>
        public void ApplyArmorPierce(float value, float duration)
        {
            if (value <= 0f) return;

            ArmorPierce.ApplyMax(value, Mathf.Max(0.2f, duration), Time.time);
        }

        public void Reset()
        {
            ColdStacks = 0;
            ColdExpireTime = 0f;
            FreezeUntil = 0f;
            FreezeStartTime = 0f;
            SilenceUntil = 0f;
            ArmorPierce.Reset();
            ExtraSlow.Reset();
            NextColdAllowedTime = 0f;
            FreezeEndHandled = true;
            FrostGroundUntil = 0f;

            // 火焰状态必须一起清：池化对象如果残留燃烧层，
            // 下次取出来会凭空开始掉血（而且看起来像是"新怪自己烧起来了"）
            Burn.Reset();
            EmberStacks = 0;
            EmberExpireTime = 0f;
            NextBurnAllowedTime = 0f;
            NextExplosionTime = 0f;
            BonusVulnerability.Reset();

            // 中毒状态同理：池化残留会让新怪凭空持续掉血
            PoisonStacks = 0;
            PoisonExpireTime = 0f;
            NextPoisonTick = 0f;
            NextPoisonAllowedTime = 0f;
            NextPoisonSpreadTime = 0f;
            NextEmberRelightTime = 0f;

            ResistDown.Reset();
            PoisonVuln.Reset();
            StatusDamageTakenUp.Reset();

            // 感电状态同样要清，否则池化后新怪凭空带电
            ShockStacks = 0;
            ShockExpireTime = 0f;
            NextShockAllowedTime = 0f;
            NextChainTime = 0f;
            NextChargeOnChainTime = 0f;
            NextOrbInterruptTime = 0f;
            ElectricAmp.Reset();
        }

        /// <summary>寒冷是否已过期（过期后层数清零）</summary>
        public bool ColdExpired(float now) => ColdStacks > 0 && now >= ColdExpireTime;
    }
}
