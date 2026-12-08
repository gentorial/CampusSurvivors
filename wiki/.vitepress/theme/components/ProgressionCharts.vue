<script setup lang="ts">
import { computed } from 'vue'
import gameData from '../../data/game-data.json'

const p = gameData.globals.progression
const pl = gameData.globals.player

const xpScale = (p as any).levelXpScale ?? 1.25
const hpPerLv = (pl as any).maxHealthPerLevel ?? 2
const defPerLv = (pl as any).defensePerLevel ?? 1
const bigWaveLabel = (p as any).bigWaveCounts
  ? `${(p as any).bigWaveCounts.tier1}/${(p as any).bigWaveCounts.tier2}/${(p as any).bigWaveCounts.tier3Plus}只`
  : `${p.bigWaveCount}只`

// 升级曲线 (Lv 1..50，含 PlayerController.LevelXpScale)
const xpRows = computed(() => {
  const arr: { lv: number; need: number; total: number; atk: number; hp: number; def: number }[] = []
  let total = 0
  for (let lv = 1; lv <= 50; lv++) {
    const need = Math.max(1, p.baseXpToLevel * Math.pow(lv, p.xpExponent)) * xpScale
    const atk = pl.baseAttack * (1 + (lv - 1) * pl.attackPerLevel)
    const hp = pl.maxHealth + (lv - 1) * hpPerLv
    const def = pl.baseDefense + (lv - 1) * defPerLv
    arr.push({
      lv,
      need: Number(need.toFixed(1)),
      total: Number(total.toFixed(0)),
      atk: Number(atk.toFixed(1)),
      hp: Number(hp.toFixed(0)),
      def: Number(def.toFixed(0)),
    })
    total += need
  }
  return arr
})

const maxXpLabel = computed(() => Math.round(xpRows.value[xpRows.value.length - 1].need))

const xpPolyline = computed(() => {
  const maxNeed = xpRows.value[xpRows.value.length - 1].need
  return xpRows.value
    .map((r, i) => {
      const x = 44 + (i / 49) * 416
      const y = 150 - (r.need / maxNeed) * 126
      return `${i === 0 ? 'M' : 'L'}${x.toFixed(1)},${y.toFixed(1)}`
    })
    .join(' ')
})

// 刷怪节奏 (0..240s)
const spawnPoints = computed(() => {
  const arr: { sec: number; interval: number; maxAlive: number }[] = []
  for (let sec = 0; sec <= p.spawnRampSeconds; sec += 20) {
    const t = Math.min(1, sec / p.spawnRampSeconds)
    const interval = p.spawnStartInterval + (p.spawnMinInterval - p.spawnStartInterval) * t
    const maxAlive = Math.round(p.startMaxAlive + (p.finalMaxAlive - p.startMaxAlive) * t)
    arr.push({ sec, interval: Number(interval.toFixed(2)), maxAlive })
  }
  return arr
})

const alivePolyline = computed(() =>
  spawnPoints.value
    .map((pt, i) => {
      const x = 44 + (pt.sec / p.spawnRampSeconds) * 416
      const y = 150 - (pt.maxAlive / p.finalMaxAlive) * 126
      return `${i === 0 ? 'M' : 'L'}${x.toFixed(1)},${y.toFixed(1)}`
    })
    .join(' '),
)

const intervalPolyline = computed(() =>
  spawnPoints.value
    .map((pt, i) => {
      const x = 44 + (pt.sec / p.spawnRampSeconds) * 416
      const y = 150 - (pt.interval / p.spawnStartInterval) * 126
      return `${i === 0 ? 'M' : 'L'}${x.toFixed(1)},${y.toFixed(1)}`
    })
    .join(' '),
)

const milestones = [1, 5, 10, 15, 20, 30, 40, 50]
</script>

<template>
  <div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(320px, 1fr)); gap: 14px; margin: 14px 0">
    <div class="cs-panel" style="margin: 0">
      <strong style="font-size: 15px">升级所需经验曲线（Lv.1 → Lv.50）</strong>
      <div class="cs-muted" style="margin: 4px 0 8px">公式：{{ p.baseXpToLevel }} × level<sup>{{ p.xpExponent }}</sup> × {{ xpScale }}</div>
      <svg viewBox="0 0 480 175" style="width: 100%; border-radius: 8px; border: 1px solid var(--cs-border)">
        <line x1="44" y1="150" x2="460" y2="150" stroke="rgba(255,255,255,0.2)" />
        <line x1="44" y1="20" x2="44" y2="150" stroke="rgba(255,255,255,0.2)" />
        <text x="6" y="153" fill="var(--cs-text-sub)" font-size="10">0</text>
        <text x="6" y="28" fill="var(--cs-text-sub)" font-size="10">{{ maxXpLabel }}</text>
        <text x="44" y="167" fill="var(--cs-text-sub)" font-size="10">Lv.1</text>
        <text x="200" y="167" fill="var(--cs-text-sub)" font-size="10">Lv.20</text>
        <text x="430" y="167" fill="var(--cs-text-sub)" font-size="10">Lv.50</text>
        <path :d="xpPolyline" fill="none" stroke="#f5b942" stroke-width="2.2" />
      </svg>
    </div>

    <div class="cs-panel" style="margin: 0">
      <strong style="font-size: 15px">刷怪节奏爬坡（0s → {{ p.spawnRampSeconds }}s）</strong>
      <div class="cs-muted" style="margin: 4px 0 8px">
        <span style="color: #58e07c">■ 同屏上限 ({{ p.startMaxAlive }}→{{ p.finalMaxAlive }})</span> ·
        <span style="color: #5ea8ff">■ 刷怪间隔 ({{ p.spawnStartInterval }}s→{{ p.spawnMinInterval }}s)</span>
      </div>
      <svg viewBox="0 0 480 175" style="width: 100%; border-radius: 8px; border: 1px solid var(--cs-border)">
        <line x1="44" y1="150" x2="460" y2="150" stroke="rgba(255,255,255,0.2)" />
        <line x1="44" y1="20" x2="44" y2="150" stroke="rgba(255,255,255,0.2)" />
        <!-- 120s 大波次参考线 -->
        <line x1="252" y1="20" x2="252" y2="150" stroke="rgba(255,92,108,0.45)" stroke-dasharray="4 3" />
        <text x="255" y="32" fill="#ff5c6c" font-size="10">2:00 大波次({{ bigWaveLabel }})</text>
        <text x="44" y="167" fill="var(--cs-text-sub)" font-size="10">0:00</text>
        <text x="242" y="167" fill="var(--cs-text-sub)" font-size="10">2:00</text>
        <text x="424" y="167" fill="var(--cs-text-sub)" font-size="10">4:00 BOSS</text>
        <path :d="alivePolyline" fill="none" stroke="#58e07c" stroke-width="2.2" />
        <path :d="intervalPolyline" fill="none" stroke="#5ea8ff" stroke-width="2.2" />
      </svg>
    </div>
  </div>

  <div class="cs-table-wrap">
    <table class="cs-table">
      <thead>
        <tr>
          <th>里程碑等级</th>
          <th>升到下一级所需经验</th>
          <th>到达本级累计经验</th>
          <th>玩家基础攻击力</th>
          <th>基础生命 (+{{ hpPerLv }}/级)</th>
          <th>基础护甲 (+{{ defPerLv }}/级)</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="lv in milestones" :key="lv">
          <td class="cs-mono"><b>Lv.{{ lv }}</b></td>
          <td class="cs-mono">{{ xpRows[lv - 1].need }}</td>
          <td class="cs-mono">{{ xpRows[lv - 1].total }}</td>
          <td class="cs-mono">{{ xpRows[lv - 1].atk }}</td>
          <td class="cs-mono">{{ xpRows[lv - 1].hp }}</td>
          <td class="cs-mono">{{ xpRows[lv - 1].def }}</td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
