<script setup lang="ts">
import { computed, ref } from 'vue'
import gameData from '../../data/game-data.json'
import { artUrl, calcWeaponRawDps, TIER_LABEL, WEAPON_TYPE_LABEL } from '../utils'

const typeFilter = ref('ALL')
const tierFilter = ref('ALL')
const keyword = ref('')
const sortKey = ref<'default' | 'dps' | 'mult' | 'cd' | 'range'>('default')
const expandedId = ref<string | null>(null)

const typeOptions = ['ALL', 'Melee', 'Barrage', 'Pierce', 'Ground', 'Orbit', 'C4', 'Boomerang']
const tierOptions = ['ALL', 'Core', 'Rare', 'Epic', 'Legendary']

const weapons = computed(() => {
  const q = keyword.value.trim().toLowerCase()
  const list = gameData.weapons
    .map((w) => ({
      ...w,
      dpsRatio: calcWeaponRawDps(w),
    }))
    .filter((w) => {
      if (typeFilter.value !== 'ALL' && w.type !== typeFilter.value) return false
      if (tierFilter.value !== 'ALL' && w.tier !== tierFilter.value) return false
      if (q && !`${w.id} ${w.name} ${w.cardHint} ${w.specialNote}`.toLowerCase().includes(q)) return false
      return true
    })

  if (sortKey.value === 'dps') list.sort((a, b) => b.dpsRatio - a.dpsRatio)
  else if (sortKey.value === 'mult') list.sort((a, b) => (b.avgMultiplier ?? b.damageMultiplier) - (a.avgMultiplier ?? a.damageMultiplier))
  else if (sortKey.value === 'cd') list.sort((a, b) => (a.cooldown || 99) - (b.cooldown || 99))
  else if (sortKey.value === 'range') list.sort((a, b) => b.range - a.range)

  return list
})

function toggleExpand(id: string) {
  expandedId.value = expandedId.value === id ? null : id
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
          {{ t === 'ALL' ? '全部类型' : WEAPON_TYPE_LABEL[t] || t }}
        </button>
      </div>
      <div class="cs-chip-group">
        <button
          v-for="r in tierOptions"
          :key="r"
          class="cs-chip"
          :class="{ active: tierFilter === r }"
          @click="tierFilter = r"
        >
          {{ r === 'ALL' ? '全稀有度' : TIER_LABEL[r] || r }}
        </button>
      </div>
      <select v-model="sortKey" class="cs-select">
        <option value="default">默认排序</option>
        <option value="dps">按理论 DPS 倍率降序</option>
        <option value="mult">按单发倍率降序</option>
        <option value="cd">按冷却时间升序</option>
        <option value="range">按射程/半径降序</option>
      </select>
      <input v-model="keyword" class="cs-input" placeholder="搜索武器名 / ID..." />
    </div>

    <div class="cs-muted" style="margin-bottom: 8px">
      共显示 <b>{{ weapons.length }}</b> / {{ gameData.weapons.length }} 把武器。点击卡片底部可展开完整隐藏参数（张角、弹速、击退力度、环绕半径/转速等）。
    </div>

    <div class="cs-grid-cards">
      <div
        v-for="w in weapons"
        :key="w.id"
        class="cs-card"
        :style="{ borderTop: `2px solid var(--cs-tier-${w.tier.toLowerCase()})` }"
      >
        <div class="cs-card-head">
          <div class="cs-icon-box">
            <img v-if="w.icon" :src="artUrl(w.icon)" :alt="w.name" class="cs-pixel" />
          </div>
          <div style="flex: 1; min-width: 0">
            <div style="display: flex; align-items: center; gap: 8px; flex-wrap: wrap">
              <strong style="font-size: 16px">{{ w.name }}</strong>
              <span class="cs-badge" :class="`cs-tier-${w.tier}`">{{ TIER_LABEL[w.tier] }}</span>
            </div>
            <div class="cs-muted" style="margin-top: 2px">
              <span class="cs-mono">{{ w.id }}</span> · {{ WEAPON_TYPE_LABEL[w.type] }} · 理论秒伤 <b class="cs-mono">{{ w.dpsRatio }}×ATK/s</b>
            </div>
          </div>
        </div>

        <div class="cs-kv-grid">
          <div class="cs-kv">
            <span class="k">单发倍率</span>
            <span class="v">{{ w.id === 'B_04' ? `0.25~6.0× (均${w.avgMultiplier})` : `${w.damageMultiplier}×` }}</span>
          </div>
          <div class="cs-kv">
            <span class="k">冷却</span>
            <span class="v">{{ w.type === 'Orbit' ? `环绕 (${w.damageInterval}s/跳)` : `${w.cooldown}s` }}</span>
          </div>
          <div class="cs-kv">
            <span class="k">射程/半径</span>
            <span class="v">{{ w.range }}m</span>
          </div>
          <div class="cs-kv">
            <span class="k">数量 / 穿透</span>
            <span class="v">{{ w.count }} 发 / {{ w.pierce < 0 ? '无限' : w.pierce }}</span>
          </div>
          <div class="cs-kv">
            <span class="k">触发系数</span>
            <span class="v">{{ w.triggerFactor }}×</span>
          </div>
          <div class="cs-kv">
            <span class="k">弹道速度</span>
            <span class="v">{{ w.projectileSpeed > 0 ? `${w.projectileSpeed} m/s` : '瞬发/贴身' }}</span>
          </div>
        </div>

        <div class="cs-note">
          {{ w.specialNote || w.cardHint }}
        </div>

        <div v-if="expandedId === w.id" class="cs-panel" style="margin: 0; padding: 10px; font-size: 12px">
          <div class="cs-kv-grid" style="border: 0; padding: 0">
            <div class="cs-kv"><span class="k">扇形/散射角</span><span class="v">{{ w.angle }}°</span></div>
            <div class="cs-kv"><span class="k">击退概率/力度</span><span class="v">{{ Math.round(w.knockbackChance * 100) }}% / {{ w.knockbackForce }}m</span></div>
            <div class="cs-kv"><span class="k">破甲概率/降防</span><span class="v">{{ Math.round(w.armorBreakChance * 100) }}% / −{{ w.armorBreakValue }}</span></div>
            <div v-if="w.duration > 0" class="cs-kv"><span class="k">持续/间隔</span><span class="v">{{ w.duration }}s / {{ w.damageInterval }}s</span></div>
            <div v-if="w.orbitRadius" class="cs-kv"><span class="k">实际公转半径</span><span class="v">{{ w.orbitRadius }}m</span></div>
            <div v-if="w.orbitSpinSpeed" class="cs-kv"><span class="k">公转角速度</span><span class="v">{{ w.orbitSpinSpeed }}°/s</span></div>
            <div v-if="w.orbitHitRadius" class="cs-kv"><span class="k">接触判定半径</span><span class="v">{{ w.orbitHitRadius }}m</span></div>
            <div v-if="w.orbitBlocksBullets" class="cs-kv"><span class="k">格挡敌方子弹</span><span class="v">是</span></div>
          </div>

          <div v-if="w.altSymbols && w.altSymbols.length" style="margin-top: 10px">
            <div style="font-weight: 600; margin-bottom: 6px">25 种符号弹固定倍率明细</div>
            <div style="display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 4px">
              <div
                v-for="sym in w.altSymbols"
                :key="sym.key"
                style="border: 1px solid var(--cs-border); padding: 4px; text-align: center; background: var(--cs-bg-inner)"
              >
                <div style="display: flex; align-items: center; justify-content: center; gap: 4px">
                  <img v-if="sym.icon" :src="artUrl(sym.icon)" :alt="sym.glyph" class="cs-pixel" style="width: 16px; height: 16px" />
                  <span class="cs-mono" style="font-weight: 700">{{ sym.glyph }}</span>
                </div>
                <div class="cs-mono" :style="{ color: sym.multiplier >= 4 ? 'var(--cs-tier-legendary)' : sym.multiplier < 1 ? 'var(--vp-c-text-2)' : 'var(--vp-c-text-1)' }">
                  {{ sym.multiplier }}×
                </div>
              </div>
            </div>
          </div>
        </div>

        <button class="cs-chip" style="align-self: flex-start" @click="toggleExpand(w.id)">
          {{ expandedId === w.id ? '收起完整参数' : '展开全部隐藏参数' }}
        </button>
      </div>
    </div>
  </div>
</template>
