<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import {
  ArrowDown,
  ArrowUp,
  ArrowUpDown,
  Bomb,
  CircleDot,
  CircleHelp,
  Crosshair,
  Gauge,
  Layers,
  LayoutGrid,
  MoveUpRight,
  Orbit,
  RefreshCw,
  Search,
  Sparkles,
  Sword,
  Swords,
  Table2,
  Timer,
  X,
} from 'lucide-vue-next'
import gameData from '../../data/game-data.json'
import { artUrl, calcWeaponRawDps, TIER_LABEL, WEAPON_TYPE_LABEL } from '../utils'

const typeFilter = ref('ALL')
const viewMode = ref<'cards' | 'table'>('cards')
const tableSortKey = ref<'tier' | 'mult' | 'cd' | 'dps' | 'range' | 'speed' | 'trigger'>('tier')
const tableSortDir = ref<'desc' | 'asc'>('desc')
const keyword = ref('')
const showB04Modal = ref(false)

const tierRank: Record<string, number> = { Legendary: 4, Epic: 3, Rare: 2, Core: 1, Common: 1 }

function toggleTableSort(key: typeof tableSortKey.value) {
  if (tableSortKey.value === key) {
    tableSortDir.value = tableSortDir.value === 'desc' ? 'asc' : 'desc'
  } else {
    tableSortKey.value = key
    tableSortDir.value = key === 'cd' ? 'asc' : 'desc'
  }
}

function sortIcon(key: typeof tableSortKey.value) {
  if (tableSortKey.value !== key) return ArrowUpDown
  return tableSortDir.value === 'asc' ? ArrowUp : ArrowDown
}

const typeOptions = ['ALL', 'Melee', 'Barrage', 'Pierce', 'Ground', 'Orbit', 'C4', 'Boomerang']

const typeIcons: Record<string, any> = {
  Melee: Sword,
  Barrage: Sparkles,
  Pierce: MoveUpRight,
  Ground: CircleDot,
  Orbit,
  C4: Bomb,
  Boomerang: RefreshCw,
}

const b04Weapon = computed(() => gameData.weapons.find((w) => w.id === 'B_04'))

const weapons = computed(() => {
  const q = keyword.value.trim().toLowerCase()
  const list = gameData.weapons
    .map((w) => ({ ...w, dpsRatio: calcWeaponRawDps(w) }))
    .filter((w) => {
      if (typeFilter.value !== 'ALL' && w.type !== typeFilter.value) return false
      if (q && !`${w.name} ${w.cardHint} ${w.specialNote}`.toLowerCase().includes(q)) return false
      return true
    })

  // 卡片模式固定按品质降序
  if (viewMode.value === 'cards') {
    list.sort((a, b) => (tierRank[b.tier] ?? 0) - (tierRank[a.tier] ?? 0))
    return list
  }

  // 表格模式按表头所选字段排序
  const dir = tableSortDir.value === 'asc' ? 1 : -1
  const numVal = (w: (typeof list)[number], key: typeof tableSortKey.value): number => {
    switch (key) {
      case 'tier': return tierRank[w.tier] ?? 0
      case 'mult': return w.avgMultiplier ?? w.damageMultiplier
      case 'cd': return w.type === 'Orbit' ? (w.damageInterval || 0.5) : w.cooldown
      case 'dps': return w.dpsRatio
      case 'range': return w.range
      case 'speed': return w.projectileSpeed
      case 'trigger': return w.triggerFactor
    }
  }
  list.sort((a, b) => (numVal(a, tableSortKey.value) - numVal(b, tableSortKey.value)) * dir)
  return list
})

function extraTags(w: (typeof gameData.weapons)[number]): string[] {
  const tags: string[] = []
  if (w.angle > 0 && w.angle < 360) tags.push(`张角 ${w.angle}°`)
  if (w.knockbackChance > 0) tags.push(`击退 ${Math.round(w.knockbackChance * 100)}% (${w.knockbackForce}m)`)
  if (w.armorBreakChance > 0) tags.push(`破甲 ${Math.round(w.armorBreakChance * 100)}% (−${w.armorBreakValue}防)`)
  if (w.duration > 0) tags.push(`持续 ${w.duration}s / ${w.damageInterval}s 跳`)
  if (w.orbitRadius) tags.push(`公转 ${w.orbitRadius}m · ${Math.abs(w.orbitSpinSpeed)}°/s`)
  if (w.orbitBlocksBullets) tags.push('挡敌方子弹')
  return tags
}

function onKeydown(e: KeyboardEvent) {
  if (e.key === 'Escape' && showB04Modal.value) showB04Modal.value = false
}

onMounted(() => window.addEventListener('keydown', onKeydown))
onBeforeUnmount(() => window.removeEventListener('keydown', onKeydown))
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
          <component :is="typeIcons[t]" v-if="typeIcons[t]" :size="13" :stroke-width="2" />
          {{ t === 'ALL' ? '全部' : WEAPON_TYPE_LABEL[t] || t }}
        </button>
      </div>

      <div style="display: flex; flex-wrap: wrap; gap: 8px; align-items: center">
        <div class="cs-search-box">
          <Search :size="14" class="cs-search-ico" />
          <input v-model="keyword" class="cs-input" placeholder="搜索武器..." style="width: 155px" />
        </div>
        <div class="cs-segment" role="group" aria-label="切换视图">
          <button :class="{ active: viewMode === 'cards' }" title="卡片视图" @click="viewMode = 'cards'">
            <LayoutGrid :size="14" /> 卡片
          </button>
          <button :class="{ active: viewMode === 'table' }" title="表格视图" @click="viewMode = 'table'">
            <Table2 :size="14" /> 表格
          </button>
        </div>
      </div>
    </div>

    <!-- 卡片视图（4 行 CSS Subgrid 严格对齐）-->
    <div v-if="viewMode === 'cards'" class="cs-subgrid-4">
      <div v-for="w in weapons" :key="w.id" class="cs-card">
        <!-- Row 1: 标题区 -->
        <div class="cs-card-head">
          <div class="cs-icon-box">
            <img v-if="w.icon" :src="artUrl(w.icon)" :alt="w.name" class="cs-pixel" />
          </div>
          <div style="flex: 1; min-width: 0">
            <div style="display: flex; align-items: center; justify-content: space-between; gap: 6px">
              <strong style="font-size: 16px">{{ w.name }}</strong>
              <span class="cs-badge" :class="`cs-tier-${w.tier}`">{{ TIER_LABEL[w.tier] }}</span>
            </div>
            <div class="cs-muted" style="display: flex; align-items: center; gap: 5px; margin-top: 3px">
              <component :is="typeIcons[w.type]" v-if="typeIcons[w.type]" :size="12" />
              <span>{{ WEAPON_TYPE_LABEL[w.type] }}</span>
              <span>·</span>
              <span>秒伤 <b class="cs-mono">{{ w.dpsRatio }}×</b></span>
            </div>
          </div>
        </div>

        <!-- Row 2: 数值 3×2 -->
        <div class="cs-stats-row">
          <div class="cs-stat-cell">
            <span class="k"><Swords :size="11" /> 倍率</span>
            <span class="v">{{ w.id === 'B_04' ? `均 ${w.avgMultiplier}×` : `${w.damageMultiplier}×` }}</span>
          </div>
          <div class="cs-stat-cell">
            <span class="k"><Timer :size="11" /> {{ w.type === 'Orbit' ? '间隔' : '冷却' }}</span>
            <span class="v">{{ w.type === 'Orbit' ? `${w.damageInterval}s` : `${w.cooldown}s` }}</span>
          </div>
          <div class="cs-stat-cell">
            <span class="k"><Crosshair :size="11" /> 范围</span>
            <span class="v">{{ w.range }}m</span>
          </div>
          <div class="cs-stat-cell">
            <span class="k"><Layers :size="11" /> 数量/穿透</span>
            <span class="v">{{ w.count }} / {{ w.pierce < 0 ? '∞' : w.pierce }}</span>
          </div>
          <div class="cs-stat-cell">
            <span class="k"><Gauge :size="11" /> 弹速</span>
            <span class="v">{{ w.projectileSpeed > 0 ? `${w.projectileSpeed} m/s` : '瞬发' }}</span>
          </div>
          <div class="cs-stat-cell">
            <span class="k"><Sparkles :size="11" /> 触发</span>
            <span class="v">{{ w.triggerFactor }}×</span>
          </div>
        </div>

        <!-- Row 3: 特性标签行（Subgrid 占位对齐）-->
        <div style="display: flex; flex-wrap: wrap; gap: 5px; align-content: flex-start">
          <span v-for="t in extraTags(w)" :key="t" class="cs-badge cs-tag-plain">{{ t }}</span>
        </div>

        <!-- Row 4: 说明文案（B_04 内联小问号）-->
        <div class="cs-note">
          <template v-if="w.id === 'B_04'">
            随机发射数字/编程符号弹<button
              class="cs-inline-help"
              title="查看各符号倍率"
              aria-label="查看各符号倍率"
              @click="showB04Modal = true"
            ><CircleHelp :size="15" /></button>，倍率 0.25× ~ 6.0×。
          </template>
          <template v-else>
            {{ w.specialNote || w.cardHint }}
          </template>
        </div>
      </div>
    </div>

    <!-- 表格视图 -->
    <div v-else class="cs-table-wrap">
      <table class="cs-table">
        <thead>
          <tr>
            <th>武器</th>
            <th>类型</th>
            <th>
              <button class="cs-th-sort" :class="{ active: tableSortKey === 'tier' }" @click="toggleTableSort('tier')">
                品质 <component :is="sortIcon('tier')" :size="12" />
              </button>
            </th>
            <th>
              <button class="cs-th-sort" :class="{ active: tableSortKey === 'mult' }" @click="toggleTableSort('mult')">
                倍率 <component :is="sortIcon('mult')" :size="12" />
              </button>
            </th>
            <th>
              <button class="cs-th-sort" :class="{ active: tableSortKey === 'cd' }" @click="toggleTableSort('cd')">
                冷却 <component :is="sortIcon('cd')" :size="12" />
              </button>
            </th>
            <th>
              <button class="cs-th-sort" :class="{ active: tableSortKey === 'dps' }" @click="toggleTableSort('dps')">
                秒伤倍率 <component :is="sortIcon('dps')" :size="12" />
              </button>
            </th>
            <th>
              <button class="cs-th-sort" :class="{ active: tableSortKey === 'range' }" @click="toggleTableSort('range')">
                范围 <component :is="sortIcon('range')" :size="12" />
              </button>
            </th>
            <th>数量/穿透</th>
            <th>
              <button class="cs-th-sort" :class="{ active: tableSortKey === 'speed' }" @click="toggleTableSort('speed')">
                弹速 <component :is="sortIcon('speed')" :size="12" />
              </button>
            </th>
            <th>
              <button class="cs-th-sort" :class="{ active: tableSortKey === 'trigger' }" @click="toggleTableSort('trigger')">
                触发 <component :is="sortIcon('trigger')" :size="12" />
              </button>
            </th>
            <th>击退 / 破甲</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="w in weapons" :key="w.id">
            <td>
              <div style="display: flex; align-items: center; gap: 8px">
                <img v-if="w.icon" :src="artUrl(w.icon)" :alt="w.name" class="cs-pixel" style="width: 24px; height: 24px; object-fit: contain" />
                <strong>{{ w.name }}</strong>
              </div>
            </td>
            <td>{{ WEAPON_TYPE_LABEL[w.type] }}</td>
            <td><span class="cs-badge" :class="`cs-tier-${w.tier}`">{{ TIER_LABEL[w.tier] }}</span></td>
            <td class="cs-mono">
              <template v-if="w.id === 'B_04'">
                均 {{ w.avgMultiplier }}×
                <button class="cs-inline-help" title="查看 25 种符号倍率明细" @click="showB04Modal = true">
                  <CircleHelp :size="14" />
                </button>
              </template>
              <template v-else>{{ w.damageMultiplier }}×</template>
            </td>
            <td class="cs-mono">{{ w.type === 'Orbit' ? `环绕 ${w.damageInterval}s` : `${w.cooldown}s` }}</td>
            <td class="cs-mono"><b>{{ w.dpsRatio }}×</b></td>
            <td class="cs-mono">{{ w.range }}m</td>
            <td class="cs-mono">{{ w.count }} / {{ w.pierce < 0 ? '∞' : w.pierce }}</td>
            <td class="cs-mono">{{ w.projectileSpeed > 0 ? `${w.projectileSpeed} m/s` : '瞬发' }}</td>
            <td class="cs-mono">{{ w.triggerFactor }}×</td>
            <td class="cs-mono">
              {{ w.knockbackChance > 0 ? `${Math.round(w.knockbackChance * 100)}%(${w.knockbackForce}m)` : '—' }}
              /
              {{ w.armorBreakChance > 0 ? `${Math.round(w.armorBreakChance * 100)}%(−${w.armorBreakValue})` : '—' }}
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <!-- B_04 符号倍率居中弹窗（无边框关闭按钮）-->
    <Teleport to="body">
      <div v-if="showB04Modal && b04Weapon?.altSymbols" class="cs-modal-backdrop" @click.self="showB04Modal = false">
        <div class="cs-modal" role="dialog" aria-modal="true" aria-label="25 种符号弹固定倍率">
          <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 14px">
            <strong style="font-size: 16px">数字 / 编程符号弹倍率</strong>
            <button class="cs-icon-btn" title="关闭" aria-label="关闭" @click="showB04Modal = false">
              <X :size="18" />
            </button>
          </div>
          <div style="display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 8px">
            <div
              v-for="sym in b04Weapon.altSymbols"
              :key="sym.key"
              style="border: 1px solid var(--cs-border); border-radius: 8px; padding: 8px 4px; text-align: center"
            >
              <div style="display: flex; align-items: center; justify-content: center; gap: 5px">
                <img v-if="sym.icon" :src="artUrl(sym.icon)" :alt="sym.glyph" class="cs-pixel" style="width: 18px; height: 18px" />
                <span class="cs-mono" style="font-weight: 700; font-size: 14px">{{ sym.glyph }}</span>
              </div>
              <div
                class="cs-mono"
                style="margin-top: 3px; font-weight: 600; font-size: 13px"
                :style="{ color: sym.multiplier >= 4 ? 'var(--cs-tier-legendary)' : sym.multiplier < 1 ? 'var(--cs-text-label)' : 'var(--vp-c-text-1)' }"
              >
                {{ sym.multiplier }}×
              </div>
            </div>
          </div>
        </div>
      </div>
    </Teleport>
  </div>
</template>
