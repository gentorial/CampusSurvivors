<script setup lang="ts">
import { computed, ref } from 'vue'
import { Calculator, RotateCcw } from 'lucide-vue-next'
import gameData from '../../data/game-data.json'

const { player, formulas } = gameData.globals

const playerLevel = ref(10)
const bonusAttackPct = ref(0)
const weaponMult = ref(1.2)
const critChance = ref(Math.round(player.critChance * 100))
const critMult = ref(player.critMultiplier)

const frostPct = ref(25)
const firePct = ref(0)
const poisonPct = ref(0)
const electricPct = ref(0)
const elemDamageBonus = ref(0)

const targetEnemyId = ref('CUSTOM')
const targetDefense = ref(20)
const armorBreak = ref(0)
const targetPhysRes = ref(10)
const targetElemRes = ref(10)
const targetVulnPct = ref(0)

function resetAll() {
  playerLevel.value = 10
  bonusAttackPct.value = 0
  weaponMult.value = 1.2
  critChance.value = Math.round(player.critChance * 100)
  critMult.value = player.critMultiplier
  frostPct.value = 25; firePct.value = 0; poisonPct.value = 0; electricPct.value = 0
  elemDamageBonus.value = 0
  targetEnemyId.value = 'CUSTOM'
  targetDefense.value = 20; armorBreak.value = 0
  targetPhysRes.value = 10; targetElemRes.value = 10; targetVulnPct.value = 0
}

function applyEnemyPreset() {
  const e = gameData.enemies.find((x) => x.id === targetEnemyId.value)
  if (!e) return
  targetDefense.value = e.defense
  targetPhysRes.value = e.physicalResist
  targetElemRes.value = e.elementResist
}

function resistMultiplier(resistPercent: number): number {
  const r = resistPercent / 100
  if (r < 0) return 1 - r / 2
  if (r < 0.75) return 1 - r
  return 1 / (1 + 4 * r)
}

const calc = computed(() => {
  const baseAtk = player.baseAttack * (1 + Math.max(0, playerLevel.value - 1) * player.attackPerLevel)
  const atk = baseAtk * (1 + bonusAttackPct.value / 100)
  const rawHit = atk * weaponMult.value

  let f = Math.max(0, Math.min(1, frostPct.value / 100))
  let fi = Math.max(0, Math.min(1, firePct.value / 100))
  let po = Math.max(0, Math.min(1, poisonPct.value / 100))
  let el = Math.max(0, Math.min(1, electricPct.value / 100))
  let totalElem = f + fi + po + el
  const compressed = totalElem > 1
  if (compressed) {
    const inv = 1 / totalElem
    f *= inv; fi *= inv; po *= inv; el *= inv
    totalElem = 1
  }

  const effDef = Math.max(0, targetDefense.value - Math.max(0, armorBreak.value))
  const defMit = effDef / (effDef + formulas.defenseConstant)
  const pScale = resistMultiplier(targetPhysRes.value)
  const eScale = resistMultiplier(targetElemRes.value)

  const physPart = rawHit * (1 - totalElem) * (1 - defMit) * pScale
  const elemPart = rawHit * totalElem * eScale * (1 + elemDamageBonus.value / 100)
  const vulnScale = 1 + Math.max(0, targetVulnPct.value) / 100
  const nonCritTotal = (physPart + elemPart) * vulnScale
  const critTotal = nonCritTotal * critMult.value
  const cc = Math.max(0, Math.min(1, critChance.value / 100))
  const expectedTotal = nonCritTotal * (1 - cc) + critTotal * cc

  return {
    atk: Number(atk.toFixed(2)),
    rawHit: Number(rawHit.toFixed(2)),
    effDef: Number(effDef.toFixed(1)),
    defMitPct: Number((defMit * 100).toFixed(1)),
    compressed,
    physRatioPct: Math.round((1 - totalElem) * 100),
    elemRatioPct: Math.round(totalElem * 100),
    physPart: Number((physPart * vulnScale).toFixed(2)),
    elemPart: Number((elemPart * vulnScale).toFixed(2)),
    nonCritTotal: Number(nonCritTotal.toFixed(2)),
    critTotal: Number(critTotal.toFixed(2)),
    expectedTotal: Number(expectedTotal.toFixed(2)),
  }
})

// 防御减伤曲线 SVG 坐标 (d = 0..150)
const curvePath = computed(() => {
  const pts: string[] = []
  for (let d = 0; d <= 150; d += 5) {
    const x = 40 + (d / 150) * 420
    const mit = d / (d + formulas.defenseConstant)
    const y = 150 - mit * 200
    pts.push(`${d === 0 ? 'M' : 'L'}${x.toFixed(1)},${y.toFixed(1)}`)
  }
  return pts.join(' ')
})

const currentDot = computed(() => {
  const d = Math.min(150, calc.value.effDef)
  const x = 40 + (d / 150) * 420
  const mit = d / (d + formulas.defenseConstant)
  const y = 150 - mit * 200
  return { x, y }
})
</script>

<template>
  <div class="cs-panel">
    <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 12px">
      <div style="display: flex; align-items: center; gap: 7px; font-size: 16px; font-weight: 700">
        <Calculator :size="17" /> 伤害与防御减伤实时计算器
      </div>
      <button class="cs-ghost-btn" title="恢复默认值" @click="resetAll">
        <RotateCcw :size="14" /> 重置
      </button>
    </div>

    <div class="calc-grid">
      <div class="calc-group">
        <div class="calc-title">进攻端面板</div>
        <label class="calc-row">
          <span>玩家等级（每级 +{{ Math.round(player.attackPerLevel * 100) }}% 基础攻）</span>
          <input v-model.number="playerLevel" type="number" min="1" max="100" class="cs-input" />
        </label>
        <label class="calc-row">
          <span>额外攻击加成 (%)</span>
          <input v-model.number="bonusAttackPct" type="number" step="5" class="cs-input" />
        </label>
        <label class="calc-row">
          <span>武器单发倍率 (×)</span>
          <input v-model.number="weaponMult" type="number" step="0.1" min="0.1" class="cs-input" />
        </label>
        <label class="calc-row">
          <span>暴击率 (%) / 暴伤倍率 (×)</span>
          <div style="display: flex; gap: 6px">
            <input v-model.number="critChance" type="number" min="0" max="100" class="cs-input" style="width: 72px" />
            <input v-model.number="critMult" type="number" step="0.1" min="1" class="cs-input" style="width: 72px" />
          </div>
        </label>
        <label class="calc-row">
          <span>元素增伤（圣遗物/天赋 %）</span>
          <input v-model.number="elemDamageBonus" type="number" step="5" class="cs-input" />
        </label>
        <div style="display: grid; grid-template-columns: repeat(4, 1fr); gap: 6px; margin-top: 6px">
          <label class="elem-in"><span class="cs-elem-Frost">冰附加%</span><input v-model.number="frostPct" type="number" min="0" max="100" class="cs-input" /></label>
          <label class="elem-in"><span class="cs-elem-Fire">火附加%</span><input v-model.number="firePct" type="number" min="0" max="100" class="cs-input" /></label>
          <label class="elem-in"><span class="cs-elem-Poison">毒附加%</span><input v-model.number="poisonPct" type="number" min="0" max="100" class="cs-input" /></label>
          <label class="elem-in"><span class="cs-elem-Electric">雷附加%</span><input v-model.number="electricPct" type="number" min="0" max="100" class="cs-input" /></label>
        </div>
      </div>

      <div class="calc-group">
        <div class="calc-title">目标防御与抗性</div>
        <label class="calc-row">
          <span>快速套用游戏内敌人</span>
          <select v-model="targetEnemyId" class="cs-select" style="max-width: 190px" @change="applyEnemyPreset">
            <option value="CUSTOM">自定义目标</option>
            <option v-for="e in gameData.enemies" :key="e.id" :value="e.id">
              [{{ e.mapName }}] {{ e.name }} (防{{ e.defense }})
            </option>
          </select>
        </label>
        <label class="calc-row">
          <span>目标防御力</span>
          <input v-model.number="targetDefense" type="number" min="0" class="cs-input" />
        </label>
        <label class="calc-row">
          <span>破甲降防值</span>
          <input v-model.number="armorBreak" type="number" min="0" class="cs-input" />
        </label>
        <label class="calc-row">
          <span>物理抗性 (%)（负值=弱点）</span>
          <input v-model.number="targetPhysRes" type="number" min="-100" max="200" class="cs-input" />
        </label>
        <label class="calc-row">
          <span>元素抗性 (%)（负值=弱点）</span>
          <input v-model.number="targetElemRes" type="number" min="-100" max="200" class="cs-input" />
        </label>
        <label class="calc-row">
          <span>目标易伤加成 (%)（如燃烧/眩晕）</span>
          <input v-model.number="targetVulnPct" type="number" min="0" class="cs-input" />
        </label>
      </div>
    </div>

    <div class="cs-stat-strip" style="margin-top: 14px">
      <div class="cs-stat-box">
        <div class="label">当前面板攻击 / 未减伤原值</div>
        <div class="value">{{ calc.atk }} / {{ calc.rawHit }}</div>
      </div>
      <div class="cs-stat-box">
        <div class="label">有效防御 / 物理减伤</div>
        <div class="value">{{ calc.effDef }} ({{ calc.defMitPct }}%)</div>
      </div>
      <div class="cs-stat-box">
        <div class="label">物理段 ({{ calc.physRatioPct }}%) + 元素段 ({{ calc.elemRatioPct }}%)</div>
        <div class="value">{{ calc.physPart }} + {{ calc.elemPart }}</div>
      </div>
      <div class="cs-stat-box" style="border-color: var(--vp-c-brand-1)">
        <div class="label">期望单发实伤（不暴 / 暴击）</div>
        <div class="value" style="color: #7bb9ff">{{ calc.expectedTotal }}</div>
        <div class="cs-muted cs-mono" style="font-size: 12px">{{ calc.nonCritTotal }} / {{ calc.critTotal }}</div>
      </div>
    </div>

    <div v-if="calc.compressed" class="cs-note" style="color: #f5b942">
      提示：四元素附加总和超过 100%，引擎已按比例自动压缩归一化为总和 100%（物理段降为 0%）。
    </div>

    <div style="margin-top: 14px">
      <div class="cs-muted" style="margin-bottom: 6px">防御减伤曲线：d / (d + {{ formulas.defenseConstant }})（红点为当前有效防御）</div>
      <svg viewBox="0 0 490 175" style="width: 100%; max-width: 560px; border-radius: 8px; border: 1px solid var(--cs-border)">
        <line x1="40" y1="150" x2="460" y2="150" stroke="rgba(148,163,184,0.35)" />
        <line x1="40" y1="20" x2="40" y2="150" stroke="rgba(148,163,184,0.35)" />
        <line x1="40" y1="50" x2="460" y2="50" stroke="rgba(148,163,184,0.18)" stroke-dasharray="4 4" />
        <text x="6" y="153" fill="var(--cs-text-sub)" font-size="10">0%</text>
        <text x="6" y="103" fill="var(--cs-text-sub)" font-size="10">25%</text>
        <text x="6" y="53" fill="var(--cs-text-sub)" font-size="10">50%</text>
        <text x="115" y="167" fill="var(--cs-text-sub)" font-size="10">30防</text>
        <text x="172" y="167" fill="var(--cs-text-sub)" font-size="10">50防</text>
        <text x="310" y="167" fill="var(--cs-text-sub)" font-size="10">100防</text>
        <text x="442" y="167" fill="var(--cs-text-sub)" font-size="10">150</text>
        <path :d="curvePath" fill="none" stroke="#5ea8ff" stroke-width="2.2" />
        <circle :cx="currentDot.x" :cy="currentDot.y" r="5" fill="#ff5c6c" stroke="#fff" stroke-width="1.5" />
      </svg>
    </div>
  </div>
</template>

<style scoped>
.calc-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(300px, 1fr));
  gap: 16px;
}
.calc-group {
  border: 1px solid var(--cs-border);
  border-radius: 8px;
  padding: 14px;
  background: transparent;
}
.calc-title {
  font-weight: 700;
  font-size: 14px;
  margin-bottom: 10px;
  color: var(--vp-c-brand-2);
}
.calc-row {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 8px;
  margin-bottom: 8px;
  font-size: 13px;
}
.calc-row input[type='number'] {
  width: 96px;
}
.elem-in {
  display: flex;
  flex-direction: column;
  gap: 4px;
  font-size: 12px;
}
.elem-in input {
  width: 100%;
}
</style>
