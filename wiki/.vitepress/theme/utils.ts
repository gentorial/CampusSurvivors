import { withBase } from 'vitepress'

export function artUrl(rel: string | null | undefined): string {
  if (!rel) return ''
  return withBase(rel)
}

export const WEAPON_TYPE_LABEL: Record<string, string> = {
  Melee: '挥砍',
  Barrage: '弹幕',
  Pierce: '穿刺',
  Ground: '地面',
  Orbit: '环绕',
  C4: '放置爆炸',
  Boomerang: '回旋',
  Any: '通用',
}

export const TIER_LABEL: Record<string, string> = {
  Core: '基础',
  Common: '普通',
  Rare: '稀有',
  Epic: '史诗',
  Legendary: '传说',
  Normal: '普通',
  Elite: '精英',
  Boss: 'BOSS',
}

export const CORE_LABEL: Record<string, string> = {
  Frost: '冰霜',
  Fire: '火焰',
  Poison: '剧毒',
  Electric: '雷电',
}

export const MOVE_MODE_LABEL: Record<string, string> = {
  Chase: '追踪',
  Orbit: '围绕',
  Wander: '游荡',
}

export const SKILL_SHAPE_LABEL: Record<string, string> = {
  Projectile: '弹幕',
  Dash: '冲刺',
  Cone: '扇形近战',
  GroundSpike: '预警地刺',
  PoisonPool: '死亡毒潭',
  Summon: '召唤',
  Ring: '环形冲击',
  AllyBuff: '友军光环',
}

export const PART_STAT_LABEL: Record<string, { label: string; pct: boolean; unit?: string }> = {
  DamagePct: { label: '伤害倍率', pct: true },
  CooldownPct: { label: '冷却时间', pct: true },
  Count: { label: '数量', pct: false },
  Pierce: { label: '穿透', pct: false },
  RangePct: { label: '射程/范围', pct: true },
  SpreadDeg: { label: '散射角', pct: false, unit: '°' },
  DurationPct: { label: '持续时间', pct: true },
  DamageIntervalPct: { label: '伤害间隔', pct: true },
  KnockbackChance: { label: '击退概率', pct: true },
  ArmorBreakChance: { label: '破甲概率', pct: true },
  CoreTrigger: { label: '核心触发率', pct: true },
}

export function formatPartMod(stat: string, amount: number): string {
  const meta = PART_STAT_LABEL[stat] || { label: stat, pct: false }
  const val = meta.pct ? amount * 100 : amount
  const sign = val >= 0 ? '+' : '−'
  const abs = Number(Math.abs(val).toFixed(2))
  const suffix = meta.pct ? '%' : (meta.unit || '')
  return `${meta.label} ${sign}${abs}${suffix}`
}

export function formatTalentValue(effect: string, value: number): string {
  const num = Number(value.toFixed(2))
  // 与游戏内 UiFlatKit.IsPercentEffect 显式白名单保持一致，避免非百分比节点被放大 100 倍
  const intervalSecEffects = new Set(['SilenceAura', 'SlowAura'])
  const durSecEffects = new Set(['SilenceOnFreeze', 'FrostTrail'])
  const addSecEffects = new Set(['ColdDuration', 'BurnDuration', 'PoisonDuration', 'ShockDuration', 'OrbInterrupt'])
  const meterEffects = new Set([
    'FrostDeathSpread', 'BurnDeathSpread', 'PoisonOverflowSpread',
    'PoisonDeathSpread', 'PoisonDeathDebuffSpread', 'ChainRadius',
  ])
  const stackEffects = new Set(['FreezeBreakOnHit', 'RetaliateCold', 'ShieldBurst', 'ExplosionSpreadBurn'])
  const healEffects = new Set(['HealOnFrozenKill', 'HealOnBurningKill'])

  if (intervalSecEffects.has(effect)) return `每 ${num}s`
  if (durSecEffects.has(effect)) return `${num}s`
  if (addSecEffects.has(effect)) return `+${num}s`
  if (meterEffects.has(effect)) return `${num}m`
  if (stackEffects.has(effect)) return `${num} 层`
  if (healEffects.has(effect)) return `+${num} 血`
  if (effect === 'IceShield') return `${num} 护盾`
  if (effect === 'SilenceStatusDamage') return `+${num}`
  if (effect === 'EmberDps') return `+${num}/s`
  if (effect === 'BurnEmberFlat') return `+${num}`
  if (effect === 'ExplosionConsumeDamage') return `${num}/3`
  if (effect === 'PoisonDefenseDown') return `−${num} 防`
  if (effect === 'PoisonChainSpread') return `${num} 次`
  if (effect === 'PoisonSpreadDebuff') return `第 ${num} 档`
  if (effect === 'ChainExtraJumps') return `+${num} 跳/层`
  if (effect === 'OrbChargeReduction') return `−${num} 点`
  if (effect === 'OrbExtraShots') return `+${num} 颗`

  const percentEffects = new Set([
    'ColdChance', 'FrostExtraStack', 'SilenceFrostConvert', 'ColdSlowBoost',
    'FrostGroundExtraStack', 'DamageVsFrozen', 'ColdFrostConvert', 'FreezeExplosion',
    'BurnChance', 'FireExtraStack', 'EmberVulnerability', 'EmberOnFireHit',
    'EmberFireConvert', 'IgniteExplosion', 'ExplosionDamage', 'BurnEmberDamage',
    'BurnTargetFireConvert', 'BurnVulnerability', 'LowHealthDamage', 'BurningState', 'PhoenixNirvana',
    'PoisonChance', 'PoisonExtraStack', 'PoisonSpreadRadius', 'PoisonSpreadResist',
    'PoisonSpreadVuln', 'PoisonResistDown', 'PoisonStatusDamage', 'PoisonElementConvert', 'PoisonStatusSpread',
    'ShockChance', 'ShockExtraStack', 'ShockAmplifyPerStack', 'ChainDamageRatio',
    'ChainDamageVsShocked', 'OrbChargeOnKillChance', 'OrbChargeFromDeath', 'OrbChargeOnChain',
    'OrbDamageRatio', 'OrbDamageVsShocked',
  ])
  if (percentEffects.has(effect)) return `+${Number((value * 100).toFixed(1))}%`
  return `${num}`
}

export function calcWeaponRawDps(w: {
  id: string
  type: string
  damageMultiplier: number
  avgMultiplier?: number
  cooldown: number
  count: number
  duration?: number
  damageInterval?: number
}): number {
  const mult = w.id === 'B_04' && w.avgMultiplier ? w.avgMultiplier : w.damageMultiplier
  const cnt = Math.max(1, w.count || 1)
  if (w.type === 'Orbit') {
    // OrbitWeapon.TickDamage: dps = baseDamage * 2.0 * rateScale（与 damageInterval 资产值无关）
    return Number((mult * 2).toFixed(2))
  }
  if (w.type === 'Ground') {
    const dur = Math.max(0.3, w.duration || 2)
    const iv = Math.max(0.1, w.damageInterval || 0.5)
    const cd = Math.max(0.05, w.cooldown)
    if (w.id === 'D_02') {
      // WaterCupLob：落地 1.0× 直伤 + 水渍立即首跳与周期跳（每跳 0.32×）
      const ticks = Math.floor(dur / iv) + 1
      return Number(((mult * (1 + ticks * 0.32) * cnt) / cd).toFixed(2))
    }
    // D_01：WeaponController.FireGround 每跳系数 0.4×
    const ticks = Math.floor(dur / iv)
    return Number(((mult * 0.4 * ticks * cnt) / cd).toFixed(2))
  }
  if (w.type === 'Boomerang') {
    return Number(((mult * 2 * cnt) / Math.max(0.05, w.cooldown)).toFixed(2))
  }
  return Number(((mult * cnt) / Math.max(0.05, w.cooldown)).toFixed(2))
}
