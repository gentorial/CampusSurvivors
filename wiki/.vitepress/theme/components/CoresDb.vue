<script setup lang="ts">
import { computed, ref } from 'vue'
import gameData from '../../data/game-data.json'
import { CORE_LABEL, formatTalentValue } from '../utils'

const activeIdx = ref(0)
const activeCore = computed(() => gameData.cores[activeIdx.value])

const branches = computed(() => {
  const groups: Record<number, typeof activeCore.value.nodes> = { 0: [], 1: [], 2: [], 3: [] }
  for (const n of activeCore.value.nodes) {
    if (!groups[n.branchIndex]) groups[n.branchIndex] = []
    groups[n.branchIndex].push(n)
  }
  return [0, 1, 2, 3].map((i) => ({
    index: i,
    name: groups[i]?.[0]?.branchName || `分支 ${i + 1}`,
    nodes: (groups[i] || []).slice().sort((a, b) => a.tier - b.tier),
  }))
})

const rootMetrics = computed(() => {
  const c = activeCore.value
  const r: Record<string, any> = c.rootStats
  if (c.coreType === 'Frost') {
    return [
      { k: '冰元素附加比例', v: `${Math.round(r.frostConvertRatio * 100)}%` },
      { k: '寒冷基础触发率', v: `${Math.round(r.baseColdChance * 100)}%` },
      { k: '寒冷基础减速', v: `${Math.round(r.coldSlow * 100)}%` },
      { k: '寒冷持续时间', v: `${r.coldDuration}s` },
      { k: '叠满触发冻结', v: `${r.coldMaxStacks} 层 → 冻结 ${r.freezeDuration}s` },
      { k: '寒冷内置 CD', v: `${r.coldInternalCooldown}s` },
      { k: '冻结时长硬上限', v: `${r.freezeDurationCap}s` },
      { k: '沉默硬上限 / BOSS 折算', v: `${r.silenceDurationCap}s / ×${r.bossSilenceScale}` },
    ]
  }
  if (c.coreType === 'Fire') {
    return [
      { k: '火元素附加比例', v: `${Math.round(r.fireConvertRatio * 100)}%` },
      { k: '燃烧基础触发率', v: `${Math.round(r.baseBurnChance * 100)}%` },
      { k: '燃烧每层秒伤', v: `${r.burnDamagePerSecond}/s（上限 ${r.burnMaxStacks} 层）` },
      { k: '燃烧持续 / 内置 CD', v: `${r.burnDuration}s / ${r.burnInternalCooldown}s` },
      { k: '燃烧基础易伤', v: `+${Math.round(r.baseBurnVulnerability * 100)}%` },
      { k: '余烬持续 / 上限', v: `${r.emberDuration}s / ${r.emberMaxStacks} 层` },
      { k: '爆燃阈值 / 冷却', v: `${r.explosionStackThreshold} 层 / ${r.explosionCooldown}s` },
      { k: '燃烧易伤上限 / 总易伤上限', v: `+${Math.round(r.burnVulnerabilityCap * 100)}% / +${Math.round(r.totalVulnerabilityCap * 100)}%` },
    ]
  }
  if (c.coreType === 'Poison') {
    return [
      { k: '毒元素附加比例', v: `${Math.round(r.poisonConvertRatio * 100)}%` },
      { k: '中毒基础触发率', v: `${Math.round(r.basePoisonChance * 100)}%` },
      { k: '中毒每层秒伤', v: `${r.poisonDamagePerSecond}/s（上限 ${r.poisonMaxStacks} 层）` },
      { k: '中毒持续时间', v: `${r.poisonDuration}s` },
      { k: '中毒内置 CD', v: `${r.poisonInternalCooldown}s` },
      { k: '死亡传播基础半径', v: `${r.poisonDeathSpreadRadius}m（传播剩余层数一半）` },
    ]
  }
  return [
    { k: '雷元素附加比例', v: `${Math.round(r.electricConvertRatio * 100)}%` },
    { k: '感电触发率 / 持续', v: `${Math.round(r.baseShockChance * 100)}% / ${r.shockDuration}s（${r.shockMaxStacks} 层）` },
    { k: '感电内置 CD', v: `${r.shockInternalCooldown}s` },
    { k: '连锁基础半径 / CD', v: `${r.shockChainRadius}m / ${r.shockChainCooldown}s` },
    { k: '连锁初始倍率 / 每跳衰减', v: `${Math.round(r.shockChainRatio * 100)}% / −${Math.round(r.shockChainFalloff * 100)}%` },
    { k: '电球满充能点数', v: `${r.orbChargeMax} 点（释放 CD ${r.orbReleaseCooldown}s）` },
    { k: '电球基础倍率 / 弹射', v: `${Math.round(r.orbBaseDamageRatio * 100)}% / ${r.orbBounces} 跳（每跳 −${Math.round(r.orbBounceFalloff * 100)}%）` },
    { k: '电球打断 / 内置 CD', v: `${r.orbInterrupt}s / ${r.orbInterruptCooldown}s` },
  ]
})

function formatExtraNote(node: { effect: string; extraValues?: number[] }): string {
  if (!node.extraValues || !node.extraValues.length) return ''
  if (node.effect === 'SlowAura') {
    return `作用半径：${node.extraValues.map((v) => `${v}m`).join(' / ')}`
  }
  if (node.effect === 'FreezeExplosion') {
    return `附加百分比（2/3级）：${node.extraValues.map((v) => `${Math.round(v * 100)}%`).join(' / ')}`
  }
  return `附加参数：${node.extraValues.join(' / ')}`
}
</script>

<template>
  <div>
    <div class="cs-toolbar">
      <button
        v-for="(c, idx) in gameData.cores"
        :key="c.coreType"
        class="cs-chip"
        :class="{ active: activeIdx === idx }"
        :style="activeIdx === idx ? { borderColor: `var(--cs-elem-${c.coreType.toLowerCase()})` } : undefined"
        @click="activeIdx = idx"
      >
        <span :class="`cs-elem-${c.coreType}`" style="font-weight: 700">●</span>
        {{ c.faculty }} · {{ c.coreName }}（{{ CORE_LABEL[c.coreType] }}）
      </button>
    </div>

    <div
      class="cs-panel"
      :style="{ borderLeft: `3px solid var(--cs-elem-${activeCore.coreType.toLowerCase()})` }"
    >
      <div style="display: flex; align-items: baseline; gap: 10px; flex-wrap: wrap; margin-bottom: 10px">
        <strong style="font-size: 18px">{{ activeCore.faculty }} · {{ activeCore.coreName }}</strong>
        <span class="cs-badge" :class="`cs-elem-${activeCore.coreType}`">
          {{ CORE_LABEL[activeCore.coreType] }}核心 · 根节点自动生效
        </span>
      </div>
      <div class="cs-kv-grid" style="grid-template-columns: repeat(auto-fit, minmax(230px, 1fr)); border-bottom: 0; padding-bottom: 0">
        <div v-for="m in rootMetrics" :key="m.k" class="cs-kv">
          <span class="k">{{ m.k }}</span>
          <span class="v">{{ m.v }}</span>
        </div>
      </div>
    </div>

    <div class="cs-grid-cards" style="grid-template-columns: repeat(auto-fit, minmax(280px, 1fr))">
      <div v-for="br in branches" :key="br.index" class="cs-card">
        <div style="display: flex; justify-content: space-between; align-items: center; border-bottom: 1px solid var(--cs-border); padding-bottom: 8px">
          <strong :class="`cs-elem-${activeCore.coreType}`" style="font-size: 16px">
            分支 {{ br.index + 1 }} · {{ br.name }}
          </strong>
          <span class="cs-muted">{{ br.nodes.length }} 节点</span>
        </div>

        <div
          v-for="node in br.nodes"
          :key="node.id"
          style="border: 1px solid var(--cs-border); padding: 10px; background: var(--cs-bg-inner)"
        >
          <div style="display: flex; justify-content: space-between; gap: 8px; align-items: center">
            <strong>{{ node.name }}</strong>
            <span class="cs-mono cs-muted">{{ node.id }} · Tier {{ node.tier }}</span>
          </div>
          <div class="cs-note" style="margin: 6px 0">{{ node.description }}</div>
          <div style="display: flex; gap: 6px; flex-wrap: wrap; margin-top: 6px">
            <span
              v-for="(val, rIdx) in node.rankValues"
              :key="rIdx"
              class="cs-badge"
              style="color: var(--cs-tier-legendary); border-color: var(--cs-border-strong)"
            >
              Lv.{{ rIdx + 1 }}: {{ formatTalentValue(node.effect, val) }}
            </span>
          </div>
          <div v-if="node.extraValues && node.extraValues.length" class="cs-muted" style="margin-top: 6px; font-size: 12px">
            {{ formatExtraNote(node) }}
          </div>
        </div>
      </div>
    </div>
  </div>
</template>
