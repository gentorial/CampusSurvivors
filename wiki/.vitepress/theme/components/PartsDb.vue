<script setup lang="ts">
import { computed, ref } from 'vue'
import gameData from '../../data/game-data.json'
import { artUrl, formatPartMod, TIER_LABEL, WEAPON_TYPE_LABEL } from '../utils'

const typeFilter = ref('ALL')
const rarityFilter = ref('ALL')
const keyword = ref('')

const typeOptions = ['ALL', 'Any', 'Melee', 'Barrage', 'Pierce', 'Ground']
const rarityOptions = ['ALL', 'Common', 'Rare', 'Epic', 'Legendary']

const parts = computed(() => {
  const q = keyword.value.trim().toLowerCase()
  return gameData.parts.filter((p) => {
    if (typeFilter.value !== 'ALL' && p.weaponType !== typeFilter.value) return false
    if (rarityFilter.value !== 'ALL' && p.rarity !== rarityFilter.value) return false
    if (q && !`${p.id} ${p.name} ${p.description}`.toLowerCase().includes(q)) return false
    return true
  })
})
</script>

<template>
  <div>
    <div class="cs-toolbar">
      <div class="cs-chip-group">
        <button
          v-for="t in typeOptions"
          :key="t"
          class="cs-chip"
          :class="{ active: typeFilter === t }"
          @click="typeFilter = t"
        >
          {{ t === 'ALL' ? '全部适用类型' : WEAPON_TYPE_LABEL[t] || t }}
        </button>
      </div>
      <div class="cs-chip-group">
        <button
          v-for="r in rarityOptions"
          :key="r"
          class="cs-chip"
          :class="{ active: rarityFilter === r }"
          @click="rarityFilter = r"
        >
          {{ r === 'ALL' ? '全稀有度' : TIER_LABEL[r] || r }}
        </button>
      </div>
      <input v-model="keyword" class="cs-input" placeholder="搜索配件名 / 效果..." />
    </div>

    <div class="cs-muted" style="margin-bottom: 8px">
      共显示 <b>{{ parts.length }}</b> / {{ gameData.parts.length }} 件配件。通用配件可装在任意武器，专属配件仅匹配对应大类。
    </div>

    <div class="cs-grid-cards">
      <div
        v-for="p in parts"
        :key="p.id"
        class="cs-card"
        :style="{ borderTop: `2px solid var(--cs-tier-${p.rarity.toLowerCase()})` }"
      >
        <div class="cs-card-head">
          <div class="cs-icon-box">
            <img v-if="p.icon" :src="artUrl(p.icon)" :alt="p.name" class="cs-pixel" />
          </div>
          <div style="flex: 1; min-width: 0">
            <div style="display: flex; align-items: center; gap: 8px; flex-wrap: wrap">
              <strong style="font-size: 16px">{{ p.name }}</strong>
              <span class="cs-badge" :class="`cs-tier-${p.rarity}`">{{ TIER_LABEL[p.rarity] }}</span>
            </div>
            <div class="cs-muted" style="margin-top: 2px">
              <span class="cs-mono">{{ p.id }}</span> · 适用：<b>{{ WEAPON_TYPE_LABEL[p.weaponType] }}</b>
            </div>
          </div>
        </div>

        <div class="cs-note" style="color: var(--vp-c-text-1)">{{ p.description }}</div>

        <div style="display: flex; flex-wrap: wrap; gap: 6px">
          <span
            v-for="(m, idx) in p.modifiers"
            :key="idx"
            class="cs-badge"
            style="color: #8cc4ff; border-color: rgba(140, 196, 255, 0.35); font-weight: 500"
          >
            {{ formatPartMod(m.stat, m.amount) }}
          </span>
          <span v-if="p.reverseShot" class="cs-badge" style="color: #f5b942">反向补弹 +1</span>
          <span v-if="p.extraStrike" class="cs-badge" style="color: #f5b942">挥砍段数 ×2</span>
          <span v-if="p.randomDirection" class="cs-badge" style="color: #f5b942">攻击方向随机</span>
          <span v-if="p.fixedCooldown > 0" class="cs-badge" style="color: #ff7744">冷却锁定 {{ p.fixedCooldown }}s</span>
          <span v-if="p.xpPerHit > 0" class="cs-badge" style="color: #58e07c">命中 +{{ p.xpPerHit }} 经验</span>
          <span v-if="p.xpOnKillPct > 0" class="cs-badge" style="color: #58e07c">击杀经验 +{{ Math.round(p.xpOnKillPct * 100) }}%</span>
          <span v-if="p.crowdThreshold > 0" class="cs-badge" style="color: #b77cff">
            命中≥{{ p.crowdThreshold }}体 → +{{ Math.round(p.crowdDamagePct * 100) }}% ({{ p.crowdDuration }}s)
          </span>
        </div>

        <div class="cs-muted" style="margin-top: auto; border-top: 1px solid var(--cs-border); padding-top: 6px">
          内部参考价：<span class="cs-mono">{{ p.basePrice }}</span>（稀有度系数 ×{{ p.rarityPriceFactor }}）
        </div>
      </div>
    </div>
  </div>
</template>
