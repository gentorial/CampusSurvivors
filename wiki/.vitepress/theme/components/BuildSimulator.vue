<script setup lang="ts">
import { computed, ref } from 'vue'
import { RotateCcw, Swords } from 'lucide-vue-next'
import gameData from '../../data/game-data.json'
import { artUrl, TIER_LABEL, WEAPON_TYPE_LABEL } from '../utils'

const selectedWeaponId = ref('A_01')
const selectedPartIds = ref<string[]>([])
const selectedRelicIds = ref<string[]>([])
const playerLevel = ref(15)
const highHealth = ref(true)

const weapon = computed(() => gameData.weapons.find((w) => w.id === selectedWeaponId.value) || gameData.weapons[0])

const compatibleParts = computed(() =>
  gameData.parts.filter((p) => p.anyWeapon || p.weaponType === weapon.value.type),
)

function switchWeapon(id: string) {
  selectedWeaponId.value = id
  const w = gameData.weapons.find((x) => x.id === id)
  if (!w) return
  selectedPartIds.value = selectedPartIds.value.filter((pid) => {
    const p = gameData.parts.find((x) => x.id === pid)
    return p && (p.anyWeapon || p.weaponType === w.type)
  })
}

function clearBuild() {
  selectedPartIds.value = []
  selectedRelicIds.value = []
}

function togglePart(id: string) {
  const i = selectedPartIds.value.indexOf(id)
  if (i >= 0) selectedPartIds.value.splice(i, 1)
  else selectedPartIds.value.push(id)
}

function toggleRelic(id: string) {
  const i = selectedRelicIds.value.indexOf(id)
  if (i >= 0) selectedRelicIds.value.splice(i, 1)
  else selectedRelicIds.value.push(id)
}

const sim = computed(() => {
  const w = weapon.value
  const parts = gameData.parts.filter((p) => selectedPartIds.value.includes(p.id))
  const hasRelic = (id: string) => selectedRelicIds.value.includes(id)

  let dmgPct = 0
  let cdPct = 0
  let countAdd = 0
  let pierceAdd = 0
  let rangePct = 0
  let triggerAdd = 0
  let kbAdd = 0
  let abAdd = 0
  let extraStrikes = 1
  let fixedCd = 0
  let reverseShot = false

  for (const p of parts) {
    for (const m of p.modifiers) {
      if (m.stat === 'DamagePct') dmgPct += m.amount
      if (m.stat === 'CooldownPct') cdPct += m.amount
      if (m.stat === 'Count') countAdd += m.amount
      if (m.stat === 'Pierce') pierceAdd += m.amount
      if (m.stat === 'RangePct') rangePct += m.amount
      if (m.stat === 'CoreTrigger') triggerAdd += m.amount
      if (m.stat === 'KnockbackChance') kbAdd += m.amount
      if (m.stat === 'ArmorBreakChance') abAdd += m.amount
    }
    if (p.extraStrike) extraStrikes += 1
    if (p.fixedCooldown > 0) fixedCd = p.fixedCooldown
    if (p.reverseShot) reverseShot = true
  }

  // 圣遗物
  let atkPct = 0
  let weaponDmgPct = 0
  let relicCdScale = 1
  let critChance = gameData.globals.player.critChance
  let critMult = gameData.globals.player.critMultiplier

  if (hasRelic('r03')) relicCdScale *= 0.6
  if (hasRelic('r05')) {
    if (w.type === 'Melee' || w.type === 'Pierce') extraStrikes += 1
    if (w.type === 'Orbit') weaponDmgPct += 0.75
  }
  if (hasRelic('r06')) atkPct += 0.8
  if (hasRelic('r07') && highHealth.value) {
    relicCdScale *= 0.7
    weaponDmgPct += 0.2
  }
  if (hasRelic('r09')) {
    critChance += 0.4
    critMult += 0.3
  }

  const baseAtk = gameData.globals.player.baseAttack * (1 + (playerLevel.value - 1) * gameData.globals.player.attackPerLevel)
  const finalAtk = baseAtk * (1 + atkPct) * (1 + weaponDmgPct)

  const baseMult = w.id === 'B_04' && w.avgMultiplier ? w.avgMultiplier : w.damageMultiplier
  const finalMult = Math.max(0.1, baseMult * (1 + dmgPct))
  const finalCount = Math.max(1, Math.round(w.count + countAdd)) + (reverseShot ? 1 : 0)
  const finalPierce = w.pierce < 0 ? '无限' : String(Math.max(0, Math.round(w.pierce + pierceAdd)))
  const finalRange = Number((w.range * Math.max(0.2, 1 + rangePct)).toFixed(2))
  const finalTrigger = Number(Math.max(0.05, w.triggerFactor + triggerAdd).toFixed(2))

  // 冷却缩减上限 70%（非锁定冷却时）
  const rawCdFactor = Math.max(1 - gameData.globals.formulas.maxCooldownReduction, (1 + cdPct) * relicCdScale)
  const finalCd = w.type === 'Orbit'
    ? Math.max(0.1, w.damageInterval || 0.5)
    : (fixedCd > 0 ? fixedCd : Math.max(0.05, w.cooldown * rawCdFactor))

  const singleHit = finalAtk * finalMult
  const critExpectScale = 1 + Math.min(1, critChance) * (critMult - 1)
  const hitsPerCycle = w.type === 'Boomerang' ? finalCount * 2 * extraStrikes : finalCount * extraStrikes
  const rawDps = (singleHit * hitsPerCycle * critExpectScale) / finalCd

  return {
    finalAtk: Number(finalAtk.toFixed(1)),
    finalMult: Number(finalMult.toFixed(2)),
    finalCd: Number(finalCd.toFixed(2)),
    finalCount,
    extraStrikes,
    finalPierce,
    finalRange,
    finalTrigger,
    kbPct: Math.min(100, Math.round((w.knockbackChance + kbAdd) * 100)),
    abPct: Math.min(100, Math.round((w.armorBreakChance + abAdd) * 100)),
    singleHit: Number(singleHit.toFixed(1)),
    dps: Number(rawDps.toFixed(1)),
    hitCap: rawCdFactor <= 0.3001 && fixedCd === 0,
  }
})
</script>

<template>
  <div class="cs-panel">
    <div style="display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 10px; margin-bottom: 12px">
      <strong style="display: inline-flex; align-items: center; gap: 7px; font-size: 16px">
        <Swords :size="17" /> 构筑模拟器
      </strong>
      <div style="display: flex; align-items: center; gap: 10px; font-size: 13px">
        <label>等级 <input v-model.number="playerLevel" type="number" min="1" max="80" class="cs-input" style="width: 64px" /></label>
        <label style="display: flex; align-items: center; gap: 4px; cursor: pointer">
          <input v-model="highHealth" type="checkbox" /> 血量 &gt; 50%
        </label>
        <button class="cs-ghost-btn" title="清空已选配件与圣遗物" @click="clearBuild">
          <RotateCcw :size="14" /> 清空
        </button>
      </div>
    </div>

    <div class="cs-muted" style="margin-bottom: 6px">1. 选择主武器：</div>
    <div class="cs-chip-group" style="margin-bottom: 14px">
      <button
        v-for="w in gameData.weapons"
        :key="w.id"
        class="cs-chip"
        :class="{ active: selectedWeaponId === w.id }"
        @click="switchWeapon(w.id)"
      >
        {{ w.name }} <span class="cs-muted">({{ WEAPON_TYPE_LABEL[w.type] }})</span>
      </button>
    </div>

    <div class="cs-muted" style="margin-bottom: 6px">2. 勾选适配配件（自动过滤仅显示可用于「{{ WEAPON_TYPE_LABEL[weapon.type] }}」的配件）：</div>
    <div class="cs-chip-group" style="margin-bottom: 14px">
      <button
        v-for="p in compatibleParts"
        :key="p.id"
        class="cs-chip"
        :class="{ active: selectedPartIds.includes(p.id) }"
        :title="p.description"
        @click="togglePart(p.id)"
      >
        <span :class="`cs-tier-${p.rarity}`">■</span> {{ p.name }}
      </button>
    </div>

    <div class="cs-muted" style="margin-bottom: 6px">3. 勾选生效圣遗物：</div>
    <div class="cs-chip-group" style="margin-bottom: 14px">
      <button
        v-for="r in gameData.relics"
        :key="r.id"
        class="cs-chip"
        :class="{ active: selectedRelicIds.includes(r.id) }"
        :title="r.desc"
        @click="toggleRelic(r.id)"
      >
        {{ r.name }}
      </button>
    </div>

    <div class="cs-stat-strip">
      <div class="cs-stat-box">
        <div class="label">最终单发伤害（未暴击）</div>
        <div class="value">{{ sim.singleHit }}</div>
        <div class="cs-muted cs-mono" style="font-size: 12px">{{ sim.finalAtk }} × {{ sim.finalMult }}×</div>
      </div>
      <div class="cs-stat-box">
        <div class="label">{{ weapon.type === 'Orbit' ? '接触判定间隔' : '最终攻击冷却' }}</div>
        <div class="value">{{ sim.finalCd }}s</div>
        <div v-if="sim.hitCap" class="cs-muted" style="font-size: 11px; color: #f5b942">已触发 70% 冷却缩减上限</div>
      </div>
      <div class="cs-stat-box">
        <div class="label">单轮发数 × 段数 / 穿透</div>
        <div class="value">{{ sim.finalCount }} × {{ sim.extraStrikes }} / {{ sim.finalPierce }}</div>
        <div class="cs-muted cs-mono" style="font-size: 12px">射程 {{ sim.finalRange }}m · 触发 {{ sim.finalTrigger }}×</div>
      </div>
      <div class="cs-stat-box" style="border-color: var(--cs-tier-legendary)">
        <div class="label">理论对单期望 DPS（含暴击）</div>
        <div class="value" style="color: #f5b942">{{ sim.dps }} /s</div>
        <div class="cs-muted cs-mono" style="font-size: 12px">击退 {{ sim.kbPct }}% · 破甲 {{ sim.abPct }}%</div>
      </div>
    </div>
  </div>
</template>
