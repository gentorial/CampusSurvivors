#!/usr/bin/env node
/**
 * sync-data.mjs
 *
 * 从 Unity 工程源码与资产中自动提取全量游戏数值并同步必要美术素材到 wiki/：
 *   - Assets/Scripts/Data/DefaultContent.cs  → 敌人、技能、武器、配件、4 大元素核心
 *   - Assets/Scripts/Player/RelicState.cs    → 9 件圣遗物
 *   - Assets/Scripts/Data/GameConfig.cs      → 玩家基础属性、升级曲线、刷怪参数
 *   - Assets/Scripts/Core/DamageCalculator.cs→ 减伤常数与上限
 *   - Assets/Scripts/Player/PlayerTrinkets.cs→ 冷却缩减上限等
 *   - Assets/Resources/Maps/*.json           → 5 张地图尺寸、出生点、传送门与交互点位
 *   - Assets/Resources/Art/**                → 仅同步百科展示需要的 PNG
 */
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const __dirname = path.dirname(fileURLToPath(import.meta.url))
const wikiDir = path.resolve(__dirname, '..')
const repoRoot = path.resolve(wikiDir, '..')

const defaultContentPath = path.join(repoRoot, 'Assets/Scripts/Data/DefaultContent.cs')
const relicStatePath = path.join(repoRoot, 'Assets/Scripts/Player/RelicState.cs')
const gameConfigPath = path.join(repoRoot, 'Assets/Scripts/Data/GameConfig.cs')
const damageCalcPath = path.join(repoRoot, 'Assets/Scripts/Core/DamageCalculator.cs')
const trinketsPath = path.join(repoRoot, 'Assets/Scripts/Player/PlayerTrinkets.cs')
const runDirectorPath = path.join(repoRoot, 'Assets/Scripts/Spawning/RunDirector.cs')
const playerCtrlPath = path.join(repoRoot, 'Assets/Scripts/Player/PlayerController.cs')
const mapsDir = path.join(repoRoot, 'Assets/Resources/Maps')
const artSrcRoot = path.join(repoRoot, 'Assets/Resources/Art')
const fountainSpotsPath = path.join(artSrcRoot, 'Maps/fountain_spots.json')

const outDataPath = path.join(wikiDir, '.vitepress/data/game-data.json')
const outArtRoot = path.join(wikiDir, 'public/art')

// ── 通用源码解析工具 ────────────────────────────────────────────────

function stripComments(src) {
  // 去掉单行与多行注释，保留字符串字面量
  let out = ''
  let i = 0
  let inStr = false
  let strChar = ''
  while (i < src.length) {
    const ch = src[i]
    const next = src[i + 1]
    if (inStr) {
      out += ch
      if (ch === '\\' && i + 1 < src.length) {
        out += next
        i += 2
        continue
      }
      if (ch === strChar) inStr = false
      i++
      continue
    }
    if (ch === '"' || ch === "'") {
      inStr = true
      strChar = ch
      out += ch
      i++
      continue
    }
    if (ch === '/' && next === '/') {
      while (i < src.length && src[i] !== '\n') i++
      continue
    }
    if (ch === '/' && next === '*') {
      i += 2
      while (i < src.length && !(src[i] === '*' && src[i + 1] === '/')) i++
      i += 2
      continue
    }
    out += ch
    i++
  }
  return out
}

function extractMethodBody(src, methodName) {
  const idx = src.indexOf(methodName)
  if (idx < 0) throw new Error(`Method not found: ${methodName}`)
  const braceStart = src.indexOf('{', idx)
  if (braceStart < 0) throw new Error(`Brace not found for: ${methodName}`)
  let depth = 0
  let inStr = false
  for (let i = braceStart; i < src.length; i++) {
    const ch = src[i]
    if (inStr) {
      if (ch === '\\') { i++; continue }
      if (ch === '"') inStr = false
      continue
    }
    if (ch === '"') { inStr = true; continue }
    if (ch === '{') depth++
    else if (ch === '}') {
      depth--
      if (depth === 0) return src.slice(braceStart + 1, i)
    }
  }
  throw new Error(`Unclosed method body: ${methodName}`)
}

/** 找出方法体中所有 funcName(...) 调用的参数字符串 */
function findCalls(body, funcName) {
  const results = []
  const re = new RegExp(`(?<![A-Za-z0-9_.])${funcName}\\s*\\(`, 'g')
  let m
  while ((m = re.exec(body)) !== null) {
    const start = m.index + m[0].length
    let depth = 1
    let inStr = false
    let i = start
    for (; i < body.length; i++) {
      const ch = body[i]
      if (inStr) {
        if (ch === '\\') { i++; continue }
        if (ch === '"') inStr = false
        continue
      }
      if (ch === '"') { inStr = true; continue }
      if (ch === '(') depth++
      else if (ch === ')') {
        depth--
        if (depth === 0) break
      }
    }
    results.push(body.slice(start, i))
    re.lastIndex = i + 1
  }
  return results
}

/** 顶层逗号分割参数 */
function splitTopLevel(argStr) {
  const parts = []
  let cur = ''
  let paren = 0
  let brace = 0
  let bracket = 0
  let inStr = false
  for (let i = 0; i < argStr.length; i++) {
    const ch = argStr[i]
    if (inStr) {
      cur += ch
      if (ch === '\\' && i + 1 < argStr.length) { cur += argStr[++i]; continue }
      if (ch === '"') inStr = false
      continue
    }
    if (ch === '"') { inStr = true; cur += ch; continue }
    if (ch === '(') paren++
    else if (ch === ')') paren--
    else if (ch === '{') brace++
    else if (ch === '}') brace--
    else if (ch === '[') bracket++
    else if (ch === ']') bracket--
    else if (ch === ',' && paren === 0 && brace === 0 && bracket === 0) {
      if (cur.trim()) parts.push(cur.trim())
      cur = ''
      continue
    }
    cur += ch
  }
  if (cur.trim()) parts.push(cur.trim())
  return parts
}

function parseCsValue(raw) {
  if (raw == null) return null
  const s = raw.trim()
  if (s === 'null') return null
  if (s === 'true') return true
  if (s === 'false') return false
  if (s.startsWith('"') && s.endsWith('"')) {
    return JSON.parse(s)
  }
  // Color
  const colM = s.match(/^new\s+Color\(([^)]+)\)$/)
  if (colM) {
    const nums = colM[1].split(',').map((x) => parseFloat(x.replace(/f$/i, '').trim()))
    const [r, g, b, a = 1] = nums
    const hex = (v) => Math.round(Math.max(0, Math.min(1, v)) * 255).toString(16).padStart(2, '0')
    return `#${hex(r)}${hex(g)}${hex(b)}`
  }
  // SkillSpeed(x) & Mathf.Max(ProjectileSpeedFloor, SkillSpeed(x))
  const maxSpeedM = s.match(/^Mathf\.Max\(\s*ProjectileSpeedFloor\s*,\s*SkillSpeed\(\s*([0-9.]+)f?\s*\)\s*\)$/)
  if (maxSpeedM) {
    return Math.max(6, (parseFloat(maxSpeedM[1]) / 100) * 5)
  }
  const skillSpeedM = s.match(/^SkillSpeed\(\s*([0-9.]+)f?\s*\)$/)
  if (skillSpeedM) {
    return (parseFloat(skillSpeedM[1]) / 100) * 5
  }
  // 数组 new[] { ... }
  const arrM = s.match(/^new(?:\s+[A-Za-z0-9_<>]+)?\[\]\s*\{([\s\S]*)\}$/)
  if (arrM) {
    return splitTopLevel(arrM[1]).map(parseCsValue)
  }
  // PMod(PartStat.X, val)
  const pmodM = s.match(/^PMod\(\s*PartStat\.([A-Za-z0-9_]+)\s*,\s*([-0-9.]+)f?\s*\)$/)
  if (pmodM) {
    return { stat: pmodM[1], amount: parseFloat(pmodM[2]) }
  }
  // 数字（必须先于 Enum.Value，避免把 2.7f / 0.5f 误判成 Enum.Value）
  if (/^[-+]?(?:[0-9]+\.?[0-9]*|\.[0-9]+)f?$/i.test(s)) {
    return parseFloat(s.replace(/f$/i, ''))
  }
  // Enum.Value（两端必须以字母或下划线开头）
  const enumM = s.match(/^[A-Za-z_][A-Za-z0-9_]*\.([A-Za-z_][A-Za-z0-9_]*)$/)
  if (enumM) return enumM[1]
  return s
}

function parseCallArgs(argStr, paramNames) {
  const tokens = splitTopLevel(argStr)
  const out = {}
  let pos = 0
  for (const tok of tokens) {
    const namedM = tok.match(/^([A-Za-z_][A-Za-z0-9_]*)\s*:\s*([\s\S]+)$/)
    if (namedM) {
      out[namedM[1]] = parseCsValue(namedM[2])
    } else {
      const key = paramNames[pos++]
      if (key) out[key] = parseCsValue(tok)
    }
  }
  return out
}

function round(v, digits = 3) {
  if (typeof v !== 'number' || !Number.isFinite(v)) return v
  const p = 10 ** digits
  return Math.round(v * p) / p
}

// ── 素材同步辅助 ────────────────────────────────────────────────────

const syncedFiles = new Set()

function copyArtIfExists(relPath) {
  const norm = relPath.replace(/\\/g, '/')
  const src = path.join(artSrcRoot, norm)
  if (!fs.existsSync(src)) return null
  const dst = path.join(outArtRoot, norm)
  if (!syncedFiles.has(norm)) {
    fs.mkdirSync(path.dirname(dst), { recursive: true })
    fs.copyFileSync(src, dst)
    syncedFiles.add(norm)
  }
  return `/art/${norm}`
}

function resolveEnemyIcon(enemyId) {
  const candidates = [
    `Enemies/${enemyId}.png`,
    `Enemies/${enemyId}_0.png`,
    `Enemies/${enemyId}_idle_0.png`,
  ]
  if (enemyId === 'Enemy_A_BOSS_001') candidates.push('Enemies/Review/boss.png')
  if (enemyId === 'Enemy_B_BOSS_001') candidates.push('Enemies/Pigeon/boss.png')
  if (enemyId === 'Enemy_C_BOSS_001') candidates.push('Enemies/Statue/boss.png', 'Props/statue_guo.png')
  if (enemyId === 'Enemy_D_BOSS_001') candidates.push('Enemies/Canteen/boss.png')
  if (enemyId === 'Enemy_E_BOSS_001') candidates.push('Enemies/Soccer/boss.png')
  for (const c of candidates) {
    const got = copyArtIfExists(c)
    if (got) return got
  }
  // 模糊匹配 Enemies 目录下以 enemyId 开头的首帧 PNG
  const enemyArtDir = path.join(artSrcRoot, 'Enemies')
  if (fs.existsSync(enemyArtDir)) {
    const hit = fs.readdirSync(enemyArtDir).find((f) => f.startsWith(enemyId) && f.endsWith('.png'))
    if (hit) return copyArtIfExists(`Enemies/${hit}`)
  }
  return null
}

// ── 1. 解析 DefaultContent.cs ───────────────────────────────────────

const dcRaw = fs.readFileSync(defaultContentPath, 'utf8')
const dc = stripComments(dcRaw)

// 1.1 敌人
const enemyParams = [
  'id', 'name', 'rank', 'color',
  'sizePercent', 'hp', 'attack', 'defense', 'speedPercent',
  'contactDamage', 'contactInterval', 'xp', 'bonusXp',
  'physRes', 'elemRes', 'statusRes', 'kbRes', 'ctrlRes',
  'aggro', 'atkRange', 'retreatTrig', 'retreatDist',
  'mode', 'skills', 'weights', 'flying', 'waterOnly', 'bottomAligned',
]

const enemiesBody = extractMethodBody(dc, 'CreateEnemies()')
const mapPrefixInfo = {
  Enemy_A_: { mapId: 'sakura_avenue', mapName: '樱花大道', order: 1 },
  Enemy_B_: { mapId: 'water_hall', mapName: '水上报告厅', order: 2 },
  Enemy_C_: { mapId: 'guo_moruo_plaza', mapName: '郭沫若广场', order: 3 },
  Enemy_D_: { mapId: 'canteen', mapName: '食堂', order: 4 },
  Enemy_E_: { mapId: 'sports_field', mapName: '操场', order: 5 },
  Enemy_F_: { mapId: 'ktx_lab', mapName: 'KTX 实验大厅', order: 6 },
}

const enemies = findCalls(enemiesBody, 'Enemy').map((callStr) => {
  const a = parseCallArgs(callStr, enemyParams)
  const id = a.id
  const rank = a.rank || 'Normal'
  const diff = id.startsWith('Enemy_A_') ? 0.6 : 1.0

  let sizeMeters = (a.sizePercent / 100) * 1.45
  if (id.startsWith('Enemy_B_') && rank !== 'Boss') sizeMeters *= 1.25
  if (id.startsWith('Enemy_E_') && rank !== 'Boss') sizeMeters *= 1.25
  if (id.startsWith('Enemy_F_') && rank !== 'Boss') sizeMeters *= 1.10

  let maxHealth = a.hp * diff
  let attackPower = a.attack * diff
  let defense = a.defense * diff
  let contactDamage = a.contactDamage * diff

  if (id.startsWith('Enemy_B_') && rank !== 'Boss') {
    maxHealth *= 1.25
    attackPower *= 1.15
  }
  if (id.startsWith('Enemy_E_') && rank !== 'Boss') {
    maxHealth *= 1.25
  }
  if (id.startsWith('Enemy_C_') && rank !== 'Boss') {
    maxHealth *= 1.35
    attackPower *= 1.25
  }
  if (id.startsWith('Enemy_F_') && rank !== 'Boss') {
    maxHealth *= 8.0
    attackPower *= 2.5
    defense *= 1.5
    contactDamage *= 2.0
  }
  if (rank === 'Boss') {
    if (id.startsWith('Enemy_B_')) maxHealth *= 1.2
    if (id.startsWith('Enemy_C_')) maxHealth *= 1.3
  }

  const moveSpeed = (a.speedPercent / 100) * 5
  const spawnWeight = rank === 'Boss' ? 0.2 : rank === 'Elite' ? 3 : 10
  const prefix = Object.keys(mapPrefixInfo).find((p) => id.startsWith(p))
  const mInfo = prefix ? mapPrefixInfo[prefix] : { mapId: 'unknown', mapName: '未知', order: 99 }

  return {
    id,
    name: a.name,
    rank,
    color: a.color || '#ffffff',
    mapId: mInfo.mapId,
    mapName: mInfo.mapName,
    mapOrder: mInfo.order,
    icon: resolveEnemyIcon(id),
    rawHp: a.hp,
    rawAttack: a.attack,
    rawDefense: a.defense,
    rawContactDamage: a.contactDamage,
    regionDiff: diff,
    maxHealth: round(maxHealth, 1),
    attackPower: round(attackPower, 2),
    defense: round(defense, 2),
    moveSpeed: round(moveSpeed, 2),
    speedPercent: a.speedPercent,
    sizeMeters: round(sizeMeters, 2),
    sizePercent: a.sizePercent,
    contactDamage: round(contactDamage, 2),
    contactInterval: a.contactInterval,
    xpReward: a.xp,
    bonusXp: a.bonusXp,
    physicalResist: a.physRes ?? 0,
    elementResist: a.elemRes ?? 0,
    statusResist: a.statusRes ?? 0,
    knockbackResistance: a.kbRes ?? 0,
    controlResist: a.ctrlRes ?? 0,
    aggroRange: a.aggro ?? 10,
    attackRange: a.atkRange ?? 0,
    retreatTriggerRange: a.retreatTrig ?? 0,
    retreatDistance: a.retreatDist ?? 0,
    moveMode: a.mode || 'Chase',
    skills: a.skills || [],
    skillWeights: a.weights || [],
    flying: Boolean(a.flying),
    waterOnly: Boolean(a.waterOnly),
    bottomAligned: Boolean(a.bottomAligned),
    spawnWeight,
  }
})

// 1.2 敌人技能
const skillParams = [
  'id', 'shape', 'trigger',
  'cooldown', 'damagePercent', 'range', 'radius', 'angle', 'speed',
  'count', 'duration', 'windup', 'recovery', 'internalCooldown',
  'summonId', 'summonCount', 'color',
]
const skillsBody = extractMethodBody(dc, 'CreateSkills()')
const skillMetaNotes = {
  Enemy_skill_1: '向玩家发射单发标准弹幕',
  Enemy_skill_1_boss: '120° 扇形 6 连弹幕齐射',
  Enemy_skill_2: '死亡后分裂召唤 1 只烧卖',
  Enemy_skill_3: '停顿蓄力后高速冲刺',
  Enemy_skill_4: '死亡留下一片持续毒潭',
  Enemy_skill_5: '死亡后分裂召唤 2 只牛肉汤',
  Enemy_skill_6: '在玩家脚下生成预警地刺',
  Enemy_skill_7: '前方 120° 扇形重击',
  Enemy_skill_shot_fast: '快速单发点射',
  Enemy_skill_shot_heavy: '高倍率重型慢弹',
  Enemy_skill_scatter3: '60° 扇形三连散射弹幕',
  Enemy_skill_flash: '高速闪光单发弹',
  Enemy_skill_charge_long: '长距离重装蓄力冲锋',
  Enemy_skill_charge_short: '短距离突然突进冲撞',
  Enemy_skill_cone_wide: '前方 140° 宽扇形近战横扫',
  Enemy_skill_spike_fast: '较短前摇的脚下预警地刺',
  Enemy_skill_summon_bird: '召唤 1 只麻雀助战',
  Enemy_skill_summon_noodle: '召唤 1 只淮南牛肉汤助战',
  Enemy_skill_summon_runner: '召唤 1 只帅气大叔助战',
  Enemy_skill_basketball: '投掷高速大型篮球（直径 0.63m）',
  Enemy_skill_sonic_ring: '以自身为圆心释放声波冲击环',
  Enemy_skill_penguin_kick: '极短前摇（0.18s）高速飞踢突进',
  Enemy_skill_ally_heal: '为周围 4.5m 内友军恢复 8% 最大生命',
  Enemy_skill_ally_haste: '为周围 5.5m 内友军施加 4s 群体加速（+30%）',
  Enemy_skill_ally_rally: '为周围 5.0m 内友军回血 10% 并加攻 30%（5s）',
}

const skills = findCalls(skillsBody, 'Skill').map((callStr) => {
  const a = parseCallArgs(callStr, skillParams)
  const entry = {
    id: a.id,
    shape: a.shape,
    trigger: a.trigger,
    cooldown: a.cooldown ?? 0,
    damagePercent: a.damagePercent ?? 0,
    range: a.range ?? 0,
    radius: a.radius ?? 0,
    angle: a.angle ?? 0,
    speed: round(a.speed ?? 0, 2),
    count: a.count ?? 1,
    duration: a.duration ?? 0,
    windup: a.windup ?? 0,
    recovery: a.recovery ?? 0,
    internalCooldown: a.internalCooldown ?? 0,
    summonEnemyId: a.summonId || '',
    summonCount: a.summonCount ?? 1,
    note: skillMetaNotes[a.id] || '',
  }
  if (a.id === 'Enemy_skill_basketball') entry.projectileSize = 0.63
  if (a.id === 'Enemy_skill_ally_rally') entry.attackBuffPct = 30
  return entry
})

// 1.3 武器
const weaponParams = [
  'id', 'name', 'type',
  'damageMultiplier', 'cooldown', 'range', 'angle',
  'count', 'pierce', 'speed', 'trigger',
  'kbChance', 'kbForce', 'armorChance', 'armorValue',
  'duration', 'damageInterval', 'color', 'tier',
]
const weaponsBody = extractMethodBody(dc, 'CreateWeapons()')
const hintsMap = {}
for (const hm of weaponsBody.matchAll(/\{\s*"([^"]+)"\s*,\s*"([^"]+)"\s*\}/g)) {
  hintsMap[hm[1]] = hm[2]
}

// B_04 超计算机符号倍率
const weaponHelperBody = extractMethodBody(dc, 'private static WeaponConfig Weapon(')
const b04NamesM = weaponHelperBody.match(/var\s+names\s*=\s*new\[\]\s*\{([\s\S]*?)\};/)
const b04MultsM = weaponHelperBody.match(/var\s+mults\s*=\s*new\[\]\s*\{([\s\S]*?)\};/)
const b04SymbolGlyph = {
  cg0: '0', cg1: '1', cg2: '2', cg3: '3', cg4: '4', cg5: '5', cg6: '6', cg7: '7', cg8: '8', cg9: '9',
  sg_plus: '+', sg_minus: '-', sg_mul: '*', sg_div: '/', sg_pct: '%', sg_eq: '=',
  sg_brace: '{', sg_bracket: '[', sg_angle: '<', sg_and: '&', sg_or: '|',
  sg_not: '!', sg_semi: ';', sg_hash: '#', sg_at: '@',
}
let b04Symbols = []
if (b04NamesM && b04MultsM) {
  const b04Names = splitTopLevel(b04NamesM[1]).map(parseCsValue)
  const b04Mults = splitTopLevel(b04MultsM[1]).map(parseCsValue)
  b04Symbols = b04Names.map((sym, idx) => ({
    key: sym,
    glyph: b04SymbolGlyph[sym] || sym,
    multiplier: b04Mults[idx],
    icon: copyArtIfExists(`Bullets/${sym}.png`),
  }))
}

const weaponSpecialNotes = {
  B_04: '每 0.2s 极速发射 1 枚随机数字/编程符号弹，25 种符号各有固定伤害倍率（最低 / 0.25×，最高 @ 5.5×、! 6.0×，均值 2.48×）。',
  E_01: '公转半径 = 射程 × 1.5（3.0m），顺时针 300°/s 旋转，接触判定半径 0.95m，每 0.5s 判定一次伤害。',
  E_02: '校徽逆时针 210°/s 公转（公转半径 2.4m，接触判定半径 1.05m），接触敌人造成伤害的同时可直接摧毁敌方子弹。',
  C4_01: '向敌人脚下投掷充电宝炸弹，倒计时 3 秒后触发大范围爆破与强力击退。',
  D_02: '抛投保温杯砸地造成范围直伤（半径为水渍 ×0.6，可暴击与触发元素核心），落地铺开 2.8m 滚烫水渍持续 4s：每 0.5s 造成 0.32× 火焰持续伤害（立即首跳）、对敌人施加 60% 减速，玩家踩水获得 +60% 移速（离开缓冲 0.35s，多滩不叠加）。',
  F_01: '飞至 6.5m 射程尽头后自动折返，往返两段均可无限穿透命中路径上的所有敌人。',
  G_01: '高倍率（5.25×）重型爆炸弹幕，附带 60% 强击退（2.4m）与 50% 高额破甲（-4 防）。',
}

const weapons = findCalls(weaponsBody, 'Weapon').map((callStr) => {
  const a = parseCallArgs(callStr, weaponParams)
  const isOrbit = a.type === 'Orbit'
  const w = {
    id: a.id,
    name: a.name,
    type: a.type,
    tier: a.tier || 'Rare',
    icon: copyArtIfExists(`Weapons/${a.id}.png`),
    damageMultiplier: a.damageMultiplier,
    cooldown: a.cooldown,
    range: a.range,
    angle: a.angle,
    count: a.count,
    pierce: a.pierce,
    projectileSpeed: a.speed,
    triggerFactor: a.trigger,
    knockbackChance: a.kbChance,
    knockbackForce: a.kbForce,
    armorBreakChance: a.armorChance,
    armorBreakValue: a.armorValue,
    duration: a.duration ?? 0,
    damageInterval: a.damageInterval ?? 0,
    color: a.color || '#72bfff',
    cardHint: hintsMap[a.id] || '',
    specialNote: weaponSpecialNotes[a.id] || '',
  }
  if (isOrbit) {
    w.orbitRadius = round(a.range * 1.5, 2)
    w.orbitSpinSpeed = a.id === 'E_02' ? -210 : 300
    w.orbitHitRadius = a.id === 'E_02' ? 1.05 : 0.95
    w.orbitBlocksBullets = a.id === 'E_02'
  }
  if (a.id === 'B_04') {
    w.altSymbols = b04Symbols
    const avg = b04Symbols.reduce((acc, s) => acc + s.multiplier, 0) / Math.max(1, b04Symbols.length)
    w.avgMultiplier = round(avg, 2)
  }
  return w
})

// 1.4 配件
const partParams = [
  'id', 'name', 'rarity', 'price', 'anyWeapon',
  'type', 'mods', 'desc',
  'reverseShot', 'extraStrike', 'randomDirection',
  'fixedCooldown', 'xpPerHit', 'xpOnKillPct',
  'crowdThreshold', 'crowdDamagePct', 'crowdDuration',
  'statusTargetDamagePct', 'cleanTargetDamagePct',
  'damagePctPerPart', 'rangePctPerPart',
  'hitStreakMaxStacks', 'hitStreakDamagePct', 'hitStreakCooldownPct', 'hitStreakDuration',
  'critChanceBonus', 'executeThreshold', 'executeDamagePct',
]
const partsBody = extractMethodBody(dc, 'CreateWeaponParts()')
const rarityPriceFactor = { Common: 1.0, Rare: 1.6, Epic: 2.4, Legendary: 3.2 }

const parts = findCalls(partsBody, 'Part').map((callStr) => {
  const a = parseCallArgs(callStr, partParams)
  const rarity = a.rarity || 'Common'
  return {
    id: a.id,
    name: a.name,
    rarity,
    basePrice: a.price,
    rarityPriceFactor: rarityPriceFactor[rarity] ?? 1.0,
    anyWeapon: Boolean(a.anyWeapon),
    weaponType: a.anyWeapon ? 'Any' : (a.type || 'Melee'),
    icon: copyArtIfExists(`Parts/${a.id}.png`),
    modifiers: a.mods || [],
    description: a.desc || '',
    reverseShot: Boolean(a.reverseShot),
    extraStrike: Boolean(a.extraStrike),
    randomDirection: Boolean(a.randomDirection),
    fixedCooldown: a.fixedCooldown ?? 0,
    xpPerHit: a.xpPerHit ?? 0,
    xpOnKillPct: a.xpOnKillPct ?? 0,
    crowdThreshold: a.crowdThreshold ?? 0,
    crowdDamagePct: a.crowdThreshold ? (a.crowdDamagePct ?? 0.7) : 0,
    crowdDuration: a.crowdThreshold ? (a.crowdDuration ?? 2) : 0,
    statusTargetDamagePct: a.statusTargetDamagePct ?? 0,
    cleanTargetDamagePct: a.cleanTargetDamagePct ?? 0,
    damagePctPerPart: a.damagePctPerPart ?? 0,
    rangePctPerPart: a.rangePctPerPart ?? 0,
    hitStreakMaxStacks: a.hitStreakMaxStacks ?? 0,
    hitStreakDamagePct: a.hitStreakMaxStacks ? (a.hitStreakDamagePct ?? 0) : 0,
    hitStreakCooldownPct: a.hitStreakMaxStacks ? (a.hitStreakCooldownPct ?? 0) : 0,
    hitStreakDuration: a.hitStreakMaxStacks ? (a.hitStreakDuration ?? 2.5) : 0,
    critChanceBonus: a.critChanceBonus ?? 0,
    executeThreshold: a.executeThreshold ?? 0,
    executeDamagePct: a.executeThreshold ? (a.executeDamagePct ?? 0) : 0,
  }
})

// 1.5 四大元素核心
const nodeParams = [
  'id', 'name', 'branch', 'branchIndex', 'tier',
  'effect', 'description', 'ranks', 'extras', 'maxValue', 'maxDesc', 'branchTag',
]

function parseCoreTree(methodSig) {
  const body = extractMethodBody(dc, methodSig)
  const props = {}
  for (const pm of body.matchAll(/tree\.([A-Za-z0-9_]+)\s*=\s*([^;\n]+);/g)) {
    const key = pm[1]
    if (key === 'nodes') continue
    props[key] = parseCsValue(pm[2])
  }
  const nodes = findCalls(body, 'Node').map((callStr) => {
    const a = parseCallArgs(callStr, nodeParams)
    return {
      id: a.id,
      name: a.name,
      branchName: a.branch,
      branchIndex: a.branchIndex,
      tier: a.tier,
      effect: a.effect,
      description: a.description,
      rankValues: a.ranks || [],
      extraValues: a.extras || [],
      maxRankValue: a.maxValue ?? 0,
      maxRankDescription: a.maxDesc || '',
      branchTag: a.branchTag || '',
    }
  })
  return {
    coreType: props.coreType,
    faculty: props.faculty,
    coreName: props.coreName,
    rootStats: props,
    nodes,
  }
}

const cores = [
  parseCoreTree('CreateTalentTree()'),
  parseCoreTree('CreateFireTalentTree()'),
  parseCoreTree('CreatePoisonTalentTree()'),
  parseCoreTree('CreateElectricTalentTree()'),
]

// ── 2. 解析 RelicState.cs ───────────────────────────────────────────

const rpRaw = fs.readFileSync(relicStatePath, 'utf8')
const rp = stripComments(rpRaw)
const relics = []
for (const rm of rp.matchAll(/new\s+Relic\s*\{\s*id\s*=\s*"([^"]+)"\s*,\s*name\s*=\s*"([^"]+)"\s*,\s*desc\s*=\s*"([^"]+)"\s*,\s*icon\s*=\s*"([^"]+)"\s*\}/g)) {
  relics.push({
    id: rm[1],
    name: rm[2],
    desc: rm[3],
    icon: copyArtIfExists(`Relics/${rm[4]}.png`),
  })
}

// ── 3. 解析全局数值与公式常数 ───────────────────────────────────────

const gc = stripComments(fs.readFileSync(gameConfigPath, 'utf8'))
const dmgCalc = stripComments(fs.readFileSync(damageCalcPath, 'utf8'))
const trinkets = stripComments(fs.readFileSync(trinketsPath, 'utf8'))
const director = stripComments(fs.readFileSync(runDirectorPath, 'utf8'))
const playerCtrl = stripComments(fs.readFileSync(playerCtrlPath, 'utf8'))

function readFieldFloat(src, name, fallback = 0) {
  const m = src.match(new RegExp(`(?:public|private)\\s+(?:const\\s+)?(?:float|int)\\s+${name}\\s*=\\s*([-0-9.]+)f?\\s*;`))
  return m ? parseFloat(m[1]) : fallback
}

function readBigWaveCounts(src) {
  const m = src.match(/BigWaveCountFor\s*\([^)]*\)\s*\{([\s\S]*?)\}/)
  if (!m) return { tier1: 20, tier2: 28, tier3Plus: 36 }
  const body = m[1]
  const t1 = body.match(/case\s+1\s*:\s*return\s+(\d+)/)
  const t2 = body.match(/case\s+2\s*:\s*return\s+(\d+)/)
  const td = body.match(/default\s*:\s*return\s+(\d+)/)
  return {
    tier1: t1 ? parseInt(t1[1], 10) : 20,
    tier2: t2 ? parseInt(t2[1], 10) : 28,
    tier3Plus: td ? parseInt(td[1], 10) : 36,
  }
}

const bigWaveByTier = readBigWaveCounts(director)

const globals = {
  player: {
    moveSpeed: readFieldFloat(gc, 'playerMoveSpeed', 5),
    maxHealth: readFieldFloat(gc, 'playerMaxHealth', 100),
    maxHealthPerLevel: readFieldFloat(gc, 'playerMaxHealthPerLevel', 2),
    radius: readFieldFloat(gc, 'playerRadius', 0.32),
    pickupRadius: readFieldFloat(gc, 'pickupRadius', 2.6),
    invulnerableDuration: readFieldFloat(gc, 'invulnerableDuration', 0.5),
    baseAttack: readFieldFloat(gc, 'playerBaseAttack', 10),
    attackPerLevel: readFieldFloat(gc, 'playerAttackPerLevel', 0.15),
    baseDefense: readFieldFloat(gc, 'playerBaseDefense', 0),
    defensePerLevel: readFieldFloat(gc, 'playerDefensePerLevel', 1),
    critChance: readFieldFloat(gc, 'playerCritChance', 0.05),
    critMultiplier: readFieldFloat(gc, 'playerCritMultiplier', 1.5),
    maxWeaponSlots: readFieldFloat(gc, 'maxWeaponSlots', 4),
    defaultWeaponIds: ['A_01'],
  },
  progression: {
    baseXpToLevel: readFieldFloat(gc, 'baseXpToLevel', 5),
    xpExponent: 1.5,
    levelXpScale: readFieldFloat(playerCtrl, 'LevelXpScale', 1.25),
    xpPerOrb: readFieldFloat(gc, 'xpPerOrb', 1),
    spawnStartInterval: readFieldFloat(gc, 'spawnStartInterval', 1.1),
    spawnMinInterval: readFieldFloat(gc, 'spawnMinInterval', 0.22),
    spawnRampSeconds: readFieldFloat(gc, 'spawnRampSeconds', 240),
    startMaxAlive: readFieldFloat(gc, 'startMaxAlive', 15),
    finalMaxAlive: readFieldFloat(gc, 'finalMaxAlive', 80),
    spawnSafeRadius: readFieldFloat(gc, 'spawnSafeRadius', 12),
    bigWaveTime: readFieldFloat(director, 'BigWaveTime', 120),
    bigWaveCount: bigWaveByTier.tier2,
    bigWaveCounts: bigWaveByTier,
    bossTime: readFieldFloat(director, 'BossTime', 240),
  },
  formulas: {
    defenseConstant: readFieldFloat(dmgCalc, 'DefenseConstant', 100),
    maxCooldownReduction: readFieldFloat(trinkets, 'MaxCooldownReduction', 0.7),
  },
}

// ── 4. 解析 5 张地图 JSON + 机制点位 ────────────────────────────────

const fountainJson = fs.existsSync(fountainSpotsPath)
  ? JSON.parse(fs.readFileSync(fountainSpotsPath, 'utf8'))
  : null

const mapOrder = [
  {
    id: 'sakura_avenue',
    slug: 'sakura-avenue',
    tierLabel: '难度 Ⅰ · 入门',
    bossId: 'Enemy_A_BOSS_001',
    regionNote: '首图整体难度系数 ×0.60（血量、攻击、防御、碰撞伤害均降低 40%）',
    mechanic: '电瓶车沿大道上下穿行（移速 4.2 m/s、半径 0.95m，撞飞并伤害敌我）；从樱花树下经过会掉落回血 5% 最大生命的樱花瓣。',
    bossTrigger: '穿过全部 8 棵樱花树 → 「岁月如流，转眼到了期中」，提前召出「期中考试」。',
  },
  {
    id: 'water_hall',
    slug: 'water-hall',
    tierLabel: '难度 Ⅱ · 水域',
    bossId: 'Enemy_B_BOSS_001',
    regionNote: '非 BOSS 怪血量 ×1.25、攻击 ×1.15、体积 ×1.25；BOSS 血量 ×1.20',
    mechanic: '大片水域地形（水禽仅在水路活动，飞鸟无视障碍）；两座喷泉每 8 秒喷发一次（半径 3.4m），清除范围内敌方子弹并将敌人震浮空 2 秒。',
    bossTrigger: '无快捷机关，推进波次计时至 4:00 自动迎战「鸽王」。',
  },
  {
    id: 'guo_moruo_plaza',
    slug: 'guo-moruo-plaza',
    tierLabel: '难度 Ⅱ · 阵地',
    bossId: 'Enemy_C_BOSS_001',
    regionNote: '非 BOSS 怪血量 ×1.35、攻击 ×1.25；BOSS 血量 ×1.30',
    mechanic: '广场敌群以群体回血、加速、加攻光环见长，拖越久越难清场，需优先集火辅助单位。',
    bossTrigger: '撞击中央郭沫若雕像 3 次（每次触发后有 10s 黄色光圈冷却），雕像本体苏醒成为 BOSS。',
  },
  {
    id: 'canteen',
    slug: 'canteen',
    tierLabel: '难度 Ⅲ · 室内高压',
    bossId: 'Enemy_D_BOSS_001',
    regionNote: '标准难度 ×1.00，高密度近战爆发与冲锋怪',
    mechanic: '紧凑室内 8 张餐桌阵（6 张长桌 + 2 张圆桌），敌群贴脸快，适合绕桌卡位与控场。',
    bossTrigger: '踩遍全部 8 张餐桌 → 「BOSS 已被激怒，提前刷出」，立即迎战「食堂阿姨」。',
  },
  {
    id: 'sports_field',
    slug: 'sports_field',
    tierLabel: '难度 Ⅲ · 极速竞技',
    bossId: 'Enemy_E_BOSS_001',
    regionNote: '非 BOSS 怪血量 ×1.25、体积 ×1.25',
    mechanic: '持续移动每秒 +5% 移速（停下清零，上限 +50%，独立乘区）；每间隔 10s 随机开启 15s「体测」（1000米跑 / 仰卧起坐 / 立定跳远）。',
    bossTrigger: '沿跑道环带跑满 3 圈校园跑（顺/逆时针皆可）提前召出「狂野足球」；实战中可引诱其冲进球门触发 7s 超长易伤眩晕。',
  },
  {
    id: 'ktx_lab',
    slug: 'ktx-lab',
    tierLabel: '难度 Ⅳ · 聚变终局',
    bossId: 'Enemy_F_BOSS_001',
    regionNote: '非 BOSS 怪血量 ×8.00、攻击 ×2.50、防御 ×1.50、碰伤 ×2.00、体积 ×1.10；BOSS 设 65%/30% 双锁血转阶段',
    mechanic: '左右 25MJ 脉冲电容柜每 22s 沿水平电缆槽放电 3s（预警 2.5s），敌我皆受电伤，可引怪入槽借刀清场。',
    bossTrigger: '在四角 4 座激光/微波诊断台各站立读条 2.0s 完成校准 → 「诊断就绪，兆安培放电启动！」，提前唤醒终极首领「KTX · 科大一环」。',
  },
]

const maps = mapOrder.map((meta) => {
  const jPath = path.join(mapsDir, `${meta.id}.json`)
  const raw = JSON.parse(fs.readFileSync(jPath, 'utf8'))
  const widthMeters = round((raw.widthTiles * raw.tilePixels) / 32, 2)
  const heightMeters = round((raw.heightTiles * raw.tilePixels) / 32, 2)
  const bgArt = copyArtIfExists(`Maps/${meta.id}.png`)

  const entry = {
    id: meta.id,
    slug: meta.slug,
    name: raw.displayName,
    tier: raw.tier || (meta.id === 'sakura_avenue' ? 1 : (meta.id === 'water_hall' || meta.id === 'guo_moruo_plaza' ? 2 : 3)),
    tierLabel: meta.tierLabel,
    widthMeters,
    heightMeters,
    widthTiles: raw.widthTiles,
    heightTiles: raw.heightTiles,
    tilePixels: raw.tilePixels,
    image: bgArt,
    spawn: raw.spawn || { x: 0, y: 0 },
    portals: (raw.portals || []).map((p) => ({
      target: p.target,
      label: p.label,
      tier: p.tier,
      rect: p.rect,
      spawnAt: p.spawnAt,
    })),
    water: raw.water || [],
    treeZones: raw.treeZones || [],
    tableZones: raw.tableZones || [],
    statue: raw.statue || null,
    track: raw.track || null,
    goalZones: raw.goalZones || [],
    diagnosticStations: raw.diagnosticStations || [],
    fountains: meta.id === 'water_hall' && fountainJson
      ? fountainJson.world.map(([x, y], i) => ({ x, y, radius: 3.4, label: `喷泉 ${i + 1}` }))
      : [],
    bossId: meta.bossId,
    regionNote: meta.regionNote,
    mechanic: meta.mechanic,
    bossTrigger: meta.bossTrigger,
  }
  return entry
})

// 同步一些公共 UI 素材（例如校徽、卡牌框、主角图标等）
copyArtIfExists('Weapons/ustc_logo.png')
copyArtIfExists('UI/title_ustc.png')

const output = {
  generatedAt: new Date().toISOString(),
  counts: {
    weapons: weapons.length,
    parts: parts.length,
    cores: cores.length,
    coreNodes: cores.reduce((s, c) => s + c.nodes.length, 0),
    relics: relics.length,
    enemies: enemies.length,
    skills: skills.length,
    maps: maps.length,
  },
  globals,
  weapons,
  parts,
  cores,
  relics,
  enemies,
  skills,
  maps,
}

// ── 5. 强类型校验（严防任何数字字段解析失败或出现 NaN）──────────

function assertFiniteNum(ctx, val) {
  if (typeof val !== 'number' || !Number.isFinite(val)) {
    throw new Error(`[sync-data] Invalid numeric field at ${ctx}: ${JSON.stringify(val)}`)
  }
}

for (const w of weapons) {
  for (const k of ['damageMultiplier', 'cooldown', 'range', 'angle', 'count', 'pierce', 'projectileSpeed', 'triggerFactor', 'knockbackChance', 'knockbackForce', 'armorBreakChance', 'armorBreakValue', 'duration', 'damageInterval']) {
    assertFiniteNum(`weapon.${w.id}.${k}`, w[k])
  }
  if (w.id === 'B_04') {
    if (!w.altSymbols || w.altSymbols.length < 25) {
      throw new Error(`[sync-data] B_04 altSymbols missing or incomplete: ${w.altSymbols?.length}`)
    }
    assertFiniteNum('weapon.B_04.avgMultiplier', w.avgMultiplier)
    if (w.avgMultiplier <= 0) throw new Error('[sync-data] B_04 avgMultiplier must be > 0')
  }
  if (w.altSymbols) {
    for (const sym of w.altSymbols) assertFiniteNum(`weapon.${w.id}.alt.${sym.key}`, sym.multiplier)
  }
}
for (const p of parts) {
  assertFiniteNum(`part.${p.id}.basePrice`, p.basePrice)
  for (const m of p.modifiers) assertFiniteNum(`part.${p.id}.mod.${m.stat}`, m.amount)
}
for (const c of cores) {
  for (const n of c.nodes) {
    for (const v of n.rankValues) assertFiniteNum(`core.${c.coreType}.${n.id}.rank`, v)
    for (const v of n.extraValues) assertFiniteNum(`core.${c.coreType}.${n.id}.extra`, v)
  }
}
for (const e of enemies) {
  for (const k of ['maxHealth', 'attackPower', 'defense', 'moveSpeed', 'sizeMeters', 'contactDamage', 'contactInterval', 'xpReward', 'bonusXp', 'physicalResist', 'elementResist', 'statusResist', 'knockbackResistance', 'controlResist', 'aggroRange', 'attackRange', 'spawnWeight']) {
    assertFiniteNum(`enemy.${e.id}.${k}`, e[k])
  }
}
for (const s of skills) {
  for (const k of ['cooldown', 'damagePercent', 'range', 'radius', 'angle', 'speed', 'count', 'duration', 'windup', 'recovery', 'internalCooldown']) {
    assertFiniteNum(`skill.${s.id}.${k}`, s[k])
  }
}

fs.mkdirSync(path.dirname(outDataPath), { recursive: true })
fs.writeFileSync(outDataPath, JSON.stringify(output, null, 2), 'utf8')

console.log(`[sync-data] Generated ${path.relative(repoRoot, outDataPath)}`)
console.log(
  `[sync-data] Weapons=${output.counts.weapons}, Parts=${output.counts.parts}, ` +
  `Cores=${output.counts.cores}(${output.counts.coreNodes} nodes), Relics=${output.counts.relics}, ` +
  `Enemies=${output.counts.enemies}, Skills=${output.counts.skills}, Maps=${output.counts.maps}, ` +
  `Art files synced=${syncedFiles.size}`
)
