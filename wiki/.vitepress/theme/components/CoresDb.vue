<script setup lang="ts">
import { computed, ref } from 'vue'
import { Flame, FlaskConical, Snowflake, Zap } from 'lucide-vue-next'
import gameData from '../../data/game-data.json'
import { CORE_LABEL, formatTalentValue } from '../utils'

const activeIdx = ref(0)
const activeCore = computed(() => gameData.cores[activeIdx.value])

const coreIcons: Record<string, any> = {
  Frost: Snowflake,
  Fire: Flame,
  Poison: FlaskConical,
  Electric: Zap,
}

const branches = computed(() => {
  const groups: Record<number, typeof activeCore.value.nodes> = {}
  for (const n of activeCore.value.nodes) {
    if (!groups[n.branchIndex]) groups[n.branchIndex] = []
    groups[n.branchIndex].push(n)
  }
  return Object.keys(groups)
    .map(Number)
    .sort((a, b) => a - b)
    .map((i) => ({
      index: i,
      name: groups[i]?.[0]?.branchName || `分支 ${i + 1}`,
      nodes: (groups[i] || []).slice().sort((a, b) => a.tier - b.tier),
    }))
})

const branchRowSpan = computed(() => {
  const maxNodes = branches.value.reduce((m, br) => Math.max(m, br.nodes.length), 0)
  return Math.max(2, maxNodes + 1)
})

const rootMetrics = computed(() => {
  const c = activeCore.value
  const r: Record<string, any> = c.rootStats
  if (c.coreType === 'Frost') {
    return [
      { k: '元素附加', v: `${Math.round(r.frostConvertRatio * 100)}%` },
      { k: '寒冷触发', v: `${Math.round(r.baseColdChance * 100)}%` },
      { k: '减速 / 持续', v: `${Math.round(r.coldSlow * 100)}% / ${r.coldDuration}s` },
      { k: '满层冻结', v: `${r.coldMaxStacks} 层 → ${r.freezeDuration}s` },
      { k: '内置触发 CD', v: `${r.coldInternalCooldown}s` },
      { k: '冻结 / 沉默上限', v: `${r.freezeDurationCap}s / ${r.silenceDurationCap}s` },
    ]
  }
  if (c.coreType === 'Fire') {
    return [
      { k: '元素附加', v: `${Math.round(r.fireConvertRatio * 100)}%` },
      { k: '燃烧触发', v: `${Math.round(r.baseBurnChance * 100)}%` },
      { k: '每层秒伤 / 上限', v: `${r.burnDamagePerSecond}/s · ${r.burnMaxStacks} 层` },
      { k: '持续 / 内置 CD', v: `${r.burnDuration}s / ${r.burnInternalCooldown}s` },
      { k: '余烬', v: `${r.emberDuration}s · ${r.emberMaxStacks} 层` },
      { k: '易伤上限（单/总）', v: `+${Math.round(r.burnVulnerabilityCap * 100)}% / +${Math.round(r.totalVulnerabilityCap * 100)}%` },
    ]
  }
  if (c.coreType === 'Poison') {
    return [
      { k: '元素附加', v: `${Math.round(r.poisonConvertRatio * 100)}%` },
      { k: '中毒触发', v: `${Math.round(r.basePoisonChance * 100)}%` },
      { k: '每层秒伤 / 上限', v: `${r.poisonDamagePerSecond}/s · ${r.poisonMaxStacks} 层` },
      { k: '持续时间', v: `${r.poisonDuration}s` },
      { k: '内置触发 CD', v: `${r.poisonInternalCooldown}s` },
      { k: '死亡传播半径', v: `${r.poisonDeathSpreadRadius}m（传一半层数）` },
    ]
  }
  return [
    { k: '元素附加', v: `${Math.round(r.electricConvertRatio * 100)}%` },
    { k: '感电触发 / 上限', v: `${Math.round(r.baseShockChance * 100)}% · ${r.shockMaxStacks} 层 (${r.shockDuration}s)` },
    { k: '连锁倍率 / 半径', v: `${Math.round(r.shockChainRatio * 100)}% / ${r.shockChainRadius}m` },
    { k: '连锁衰减 / CD', v: `−${Math.round(r.shockChainFalloff * 100)}%/跳 · ${r.shockChainCooldown}s` },
    { k: '电球充能 / 倍率', v: `${r.orbChargeMax} 点 → ${Math.round(r.orbBaseDamageRatio * 100)}% (${r.orbBounces}跳)` },
    { k: '电球打断 / CD', v: `${r.orbInterrupt}s / ${r.orbInterruptCooldown}s` },
  ]
})

function extraLine(node: { effect: string; extraValues?: number[] }): string {
  if (!node.extraValues || !node.extraValues.length) return ''
  if (node.effect === 'SlowAura') return `作用半径：${node.extraValues.map((v) => `${v}m`).join(' / ')}`
  if (node.effect === 'FreezeExplosion') return `附加比例（Lv.2/3）：${node.extraValues.slice(1).map((v) => `${Math.round(v * 100)}%`).join(' / ')}`
  return ''
}
</script>

<template>
  <div>
    <div class="cs-toolbar" style="justify-content: flex-start">
      <button
        v-for="(c, idx) in gameData.cores"
        :key="c.coreType"
        class="cs-chip"
        :class="{ active: activeIdx === idx }"
        @click="activeIdx = idx"
      >
        <component :is="coreIcons[c.coreType]" :size="14" :class="`cs-elem-${c.coreType}`" />
        {{ c.faculty }} · {{ c.coreName }}
      </button>
    </div>

    <div class="cs-stat-strip" style="grid-template-columns: repeat(auto-fit, minmax(165px, 1fr))">
      <div v-for="m in rootMetrics" :key="m.k" class="cs-stat-box">
        <div class="label">{{ m.k }}</div>
        <div class="value" style="font-size: 16px">{{ m.v }}</div>
      </div>
    </div>

    <!-- 动态行数 Subgrid（1 行分支标题 + 每条分支全部 Tier 节点横向对齐）-->
    <div class="core-branch-grid" :style="{ '--branch-rows': branchRowSpan }">
      <div v-for="br in branches" :key="br.index" class="cs-card core-branch-card">
        <div style="display: flex; align-items: center; gap: 6px">
          <component :is="coreIcons[activeCore.coreType]" :size="15" :class="`cs-elem-${activeCore.coreType}`" />
          <strong :class="`cs-elem-${activeCore.coreType}`" style="font-size: 15px">{{ br.name }}</strong>
        </div>

        <div
          v-for="node in br.nodes"
          :key="node.id"
          style="padding-top: 10px; border-top: 1px solid var(--cs-border); display: flex; flex-direction: column; gap: 6px"
        >
          <strong style="font-size: 14px">{{ node.name }}</strong>
          <div class="cs-note">{{ node.description }}</div>
          <div style="display: flex; gap: 6px; flex-wrap: wrap; margin-top: auto">
            <span v-for="(val, rIdx) in node.rankValues" :key="rIdx" class="cs-badge cs-tag-spec">
              Lv.{{ rIdx + 1 }} {{ formatTalentValue(node.effect, val) }}
            </span>
          </div>
          <div v-if="extraLine(node)" class="cs-muted" style="font-size: 12px">{{ extraLine(node) }}</div>
        </div>
      </div>
    </div>
  </div>
</template>

<style scoped>
.core-branch-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(260px, 1fr));
  gap: 14px;
  margin-top: 14px;
}

.core-branch-card {
  grid-row: span var(--branch-rows, 5);
  display: grid;
  grid-template-rows: subgrid;
  row-gap: 10px;
}
</style>
