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
  const secEffects = new Set([
    'SilenceOnFreeze', 'SlowAura', 'OrbInterrupt', 'ColdDuration', 'BurnDuration', 'PoisonDuration', 'ShockDuration',
  ])
  const meterEffects = new Set([
    'PoisonDeathSpread', 'ChainRadius', 'PoisonSpreadRadius',
  ])
  const flatEffects = new Set([
    'EmberDps', 'ExplosionSpreadBurn', 'PoisonDefenseDown', 'PoisonSpreadDebuff', 'BurnEmberFlat', 'OrbExtraShots',
  ])
  if (secEffects.has(effect)) return `${value}s`
  if (meterEffects.has(effect)) return `${value}m`
  if (flatEffects.has(effect)) {
    if (effect === 'EmberDps') return `+${value}/s`
    if (effect === 'ExplosionSpreadBurn') return `${value} 层`
    if (effect === 'PoisonDefenseDown') return `−${value} 防`
    return `+${value}`
  }
  return `+${Number((value * 100).toFixed(1))}%`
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
  if (w.type === 'Orbit') {
    const iv = Math.max(0.1, w.damageInterval || 0.5)
    return Number((mult / iv).toFixed(2))
  }
  if (w.type === 'Ground') {
    const dur = Math.max(0.5, w.duration || 2)
    const iv = Math.max(0.1, w.damageInterval || 0.5)
    const ticks = Math.floor(dur / iv)
    const cd = Math.max(0.05, w.cooldown)
    return Number(((mult * ticks) / cd).toFixed(2))
  }
  if (w.type === 'Boomerang') {
    return Number(((mult * 2 * w.count) / Math.max(0.05, w.cooldown)).toFixed(2))
  }
  return Number(((mult * w.count) / Math.max(0.05, w.cooldown)).toFixed(2))
}
