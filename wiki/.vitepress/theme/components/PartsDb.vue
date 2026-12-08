<script setup lang="ts">
import { computed, ref } from 'vue'
import { CircleDot, Layers, MoveUpRight, Search, Sparkles, Sword } from 'lucide-vue-next'
import gameData from '../../data/game-data.json'
import { artUrl, formatPartMod, TIER_LABEL, WEAPON_TYPE_LABEL } from '../utils'

const typeFilter = ref('ALL')
const rarityFilter = ref('ALL')
const keyword = ref('')

const typeOptions = ['ALL', 'Any', 'Melee', 'Barrage', 'Pierce', 'Ground']
const rarityOptions = ['ALL', 'Common', 'Rare', 'Epic', 'Legendary']

const typeIcons: Record<string, any> = {
  Any: Layers,
  Melee: Sword,
  Barrage: Sparkles,
  Pierce: MoveUpRight,
  Ground: CircleDot,
}

const rarityRank: Record<string, number> = { Legendary: 4, Epic: 3, Rare: 2, Common: 1 }

const parts = computed(() => {
  const q = keyword.value.trim().toLowerCase()
  return gameData.parts
    .filter((p) => {
      if (typeFilter.value !== 'ALL' && p.weaponType !== typeFilter.value) return false
      if (rarityFilter.value !== 'ALL' && p.rarity !== rarityFilter.value) return false
      if (q && !`${p.name} ${p.description}`.toLowerCase().includes(q)) return false
      return true
    })
    .slice()
    .sort((a, b) => (rarityRank[b.rarity] ?? 0) - (rarityRank[a.rarity] ?? 0))
})

function isPositiveMod(stat: string, amount: number): boolean {
  if (stat === 'CooldownPct' || stat === 'DamageIntervalPct') return amount < 0
  return amount > 0
}

function buildTags(p: (typeof gameData.parts)[number]): { text: string; kind: 'pos' | 'neg' | 'spec' }[] {
  const tags: { text: string; kind: 'pos' | 'neg' | 'spec' }[] = []
  for (const m of p.modifiers) {
    tags.push({
      text: formatPartMod(m.stat, m.amount),
      kind: isPositiveMod(m.stat, m.amount) ? 'pos' : 'neg',
    })
  }
  if (p.reverseShot) tags.push({ text: '向反方向补发 1 颗子弹', kind: 'spec' })
  if (p.extraStrike) tags.push({ text: '每次挥砍攻击两次', kind: 'spec' })
  if (p.randomDirection) tags.push({ text: '攻击方向随机', kind: 'neg' })
  if (p.fixedCooldown > 0) tags.push({ text: `冷却锁定 ${p.fixedCooldown}s`, kind: 'spec' })
  if (p.xpPerHit > 0) tags.push({ text: `物理命中 +${p.xpPerHit} 经验`, kind: 'spec' })
  if (p.xpOnKillPct > 0) tags.push({ text: `击杀经验 +${Math.round(p.xpOnKillPct * 100)}%`, kind: 'spec' })
  if (p.crowdThreshold > 0) {
    tags.push({
      text: `单次命中 ≥${p.crowdThreshold} 敌：+${Math.round(p.crowdDamagePct * 100)}% 伤 (${p.crowdDuration}s)`,
      kind: 'spec',
    })
  }
  if (p.statusTargetDamagePct) {
    const pct = Number((Math.abs(p.statusTargetDamagePct) * 100).toFixed(1))
    tags.push({
      text: `对元素异常目标伤害 ${p.statusTargetDamagePct >= 0 ? '+' : '−'}${pct}%`,
      kind: p.statusTargetDamagePct >= 0 ? 'pos' : 'neg',
    })
  }
  if (p.cleanTargetDamagePct) {
    const pct = Number((Math.abs(p.cleanTargetDamagePct) * 100).toFixed(1))
    tags.push({
      text: `对无状态目标伤害 ${p.cleanTargetDamagePct >= 0 ? '+' : '−'}${pct}%`,
      kind: p.cleanTargetDamagePct >= 0 ? 'pos' : 'neg',
    })
  }
  if (p.damagePctPerPart || p.rangePctPerPart) {
    const partsText: string[] = []
    if (p.damagePctPerPart) partsText.push(`伤害 +${Number((p.damagePctPerPart * 100).toFixed(1))}%`)
    if (p.rangePctPerPart) partsText.push(`范围 +${Number((p.rangePctPerPart * 100).toFixed(1))}%`)
    tags.push({
      text: `每装 1 件配件（含自身）：${partsText.join('、')}`,
      kind: 'spec',
    })
  }
  if (p.hitStreakMaxStacks > 0) {
    const segs: string[] = []
    if (p.hitStreakDamagePct) segs.push(`伤害 +${Number((p.hitStreakDamagePct * 100).toFixed(1))}%`)
    if (p.hitStreakCooldownPct) {
      const cd = Number((p.hitStreakCooldownPct * 100).toFixed(1))
      segs.push(`冷却 ${cd >= 0 ? '+' : '−'}${Math.abs(cd)}%`)
    }
    tags.push({
      text: `命中叠缓存（上限 ${p.hitStreakMaxStacks} 层，${p.hitStreakDuration}s 清空）：每层 ${segs.join('、')}`,
      kind: 'spec',
    })
  }
  if (p.critChanceBonus) {
    const pct = Number((Math.abs(p.critChanceBonus) * 100).toFixed(1))
    tags.push({
      text: `暴击率 ${p.critChanceBonus >= 0 ? '+' : '−'}${pct}%`,
      kind: p.critChanceBonus >= 0 ? 'pos' : 'neg',
    })
  }
  if (p.executeThreshold > 0 && p.executeDamagePct) {
    tags.push({
      text: `对生命 ≤${Number((p.executeThreshold * 100).toFixed(1))}% 敌人伤害 +${Number((p.executeDamagePct * 100).toFixed(1))}%`,
      kind: 'spec',
    })
  }
  return tags
}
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
          <component :is="typeIcons[t]" v-if="typeIcons[t]" :size="13" />
          {{ t === 'ALL' ? '全部适用' : WEAPON_TYPE_LABEL[t] || t }}
        </button>
      </div>

      <div style="display: flex; flex-wrap: wrap; gap: 8px; align-items: center">
        <div class="cs-chip-group">
          <button
            v-for="r in rarityOptions"
            :key="r"
            class="cs-chip"
            :class="{ active: rarityFilter === r }"
            @click="rarityFilter = r"
          >
            {{ r === 'ALL' ? '全稀有度' : TIER_LABEL[r] }}
          </button>
        </div>
        <div class="cs-search-box">
          <Search :size="14" class="cs-search-ico" />
          <input v-model="keyword" class="cs-input" placeholder="搜索配件..." style="width: 155px" />
        </div>
      </div>
    </div>

    <!-- 2 行 Subgrid 严格对齐 -->
    <div class="cs-subgrid-2">
      <div v-for="p in parts" :key="p.id" class="cs-card">
        <div class="cs-card-head">
          <div class="cs-icon-box">
            <img v-if="p.icon" :src="artUrl(p.icon)" :alt="p.name" class="cs-pixel" />
          </div>
          <div style="flex: 1; min-width: 0">
            <div style="display: flex; align-items: center; justify-content: space-between; gap: 6px">
              <strong style="font-size: 15px">{{ p.name }}</strong>
              <span class="cs-badge" :class="`cs-tier-${p.rarity}`">{{ TIER_LABEL[p.rarity] }}</span>
            </div>
            <div class="cs-muted" style="display: flex; align-items: center; gap: 4px; margin-top: 3px">
              <component :is="typeIcons[p.weaponType]" v-if="typeIcons[p.weaponType]" :size="12" />
              <span>{{ WEAPON_TYPE_LABEL[p.weaponType] }}</span>
            </div>
          </div>
        </div>

        <div style="display: flex; flex-wrap: wrap; gap: 6px; align-content: flex-start">
          <span
            v-for="(tag, idx) in buildTags(p)"
            :key="idx"
            class="cs-badge"
            :class="`cs-tag-${tag.kind}`"
            style="white-space: normal; text-align: left"
          >
            {{ tag.text }}
          </span>
        </div>
      </div>
    </div>
  </div>
</template>
