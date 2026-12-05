<script setup lang="ts">
import { computed, ref } from 'vue'
import { ArrowDown, ArrowUp, ArrowUpDown, ChevronDown, ChevronUp, Feather, Search, Waves } from 'lucide-vue-next'
import gameData from '../../data/game-data.json'
import { artUrl, MOVE_MODE_LABEL, SKILL_SHAPE_LABEL, TIER_LABEL } from '../utils'

const props = defineProps<{
  mapFilterFixed?: string
}>()

const mapFilter = ref(props.mapFilterFixed || 'ALL')
const rankFilter = ref('ALL')
const keyword = ref('')
const showSkillsTable = ref(false)
const sortKey = ref<'default' | 'hp' | 'def' | 'atk' | 'speed' | 'xp'>('default')
const sortDir = ref<'desc' | 'asc'>('desc')

function toggleSort(key: Exclude<typeof sortKey.value, 'default'>) {
  if (sortKey.value === key) {
    if (sortDir.value === 'desc') sortDir.value = 'asc'
    else sortKey.value = 'default'
  } else {
    sortKey.value = key
    sortDir.value = 'desc'
  }
}

function sortIcon(key: Exclude<typeof sortKey.value, 'default'>) {
  if (sortKey.value !== key) return ArrowUpDown
  return sortDir.value === 'asc' ? ArrowUp : ArrowDown
}

const skillMap = computed(() => {
  const m: Record<string, (typeof gameData.skills)[number]> = {}
  for (const s of gameData.skills) m[s.id] = s
  return m
})

const mapOptions = [
  { id: 'ALL', name: '全部地图' },
  ...gameData.maps.map((m) => ({ id: m.id, name: m.name })),
]

const enemies = computed(() => {
  const q = keyword.value.trim().toLowerCase()
  return gameData.enemies
    .filter((e) => {
      const activeMap = props.mapFilterFixed || mapFilter.value
      if (activeMap !== 'ALL' && e.mapId !== activeMap) return false
      if (rankFilter.value !== 'ALL' && e.rank !== rankFilter.value) return false
      if (q && !`${e.name} ${e.mapName}`.toLowerCase().includes(q)) return false
      return true
    })
    .slice()
    .sort((a, b) => {
      if (sortKey.value !== 'default') {
        const dir = sortDir.value === 'asc' ? 1 : -1
        const getV = (x: typeof a) =>
          sortKey.value === 'hp' ? x.maxHealth
            : sortKey.value === 'def' ? x.defense
              : sortKey.value === 'atk' ? Math.max(x.attackPower, x.contactDamage)
                : sortKey.value === 'speed' ? x.moveSpeed
                  : x.xpReward + x.bonusXp
        return (getV(a) - getV(b)) * dir
      }
      const rankOrd: Record<string, number> = { Boss: 3, Elite: 2, Normal: 1 }
      const diff = (rankOrd[b.rank] ?? 0) - (rankOrd[a.rank] ?? 0)
      if (diff !== 0) return diff
      return a.mapOrder - b.mapOrder
    })
})

function resistTags(e: (typeof gameData.enemies)[number]): { text: string; kind: 'pos' | 'neg' | 'spec' }[] {
  const arr: { text: string; kind: 'pos' | 'neg' | 'spec' }[] = []
  if (e.physicalResist) arr.push({ text: `物抗 ${e.physicalResist > 0 ? '+' : ''}${e.physicalResist}%`, kind: e.physicalResist < 0 ? 'neg' : 'pos' })
  if (e.elementResist) arr.push({ text: `元抗 ${e.elementResist > 0 ? '+' : ''}${e.elementResist}%`, kind: e.elementResist < 0 ? 'neg' : 'pos' })
  if (e.statusResist) arr.push({ text: `状抗 +${e.statusResist}%`, kind: 'spec' })
  if (e.knockbackResistance) arr.push({ text: `抗退 ${e.knockbackResistance}%`, kind: 'spec' })
  if (e.controlResist) arr.push({ text: `抗控 ${e.controlResist}%`, kind: 'spec' })
  return arr
}

function skillBrief(attackPower: number, skillId: string): string {
  const s = skillMap.value[skillId]
  if (!s) return ''
  const dmg = s.damagePercent > 0 ? Number(((attackPower * s.damagePercent) / 100).toFixed(1)) : 0
  const meta: string[] = []
  if (s.cooldown > 0) meta.push(`CD ${s.cooldown}s`)
  if (s.damagePercent > 0) meta.push(`${s.damagePercent}%≈${dmg}伤`)
  if (s.range > 0) meta.push(`距${s.range}m`)
  if (s.radius > 0) meta.push(`半径${s.radius}m`)
  if (s.windup > 0) meta.push(`前摇${s.windup}s`)
  return `${s.note || SKILL_SHAPE_LABEL[s.shape]}${meta.length ? `（${meta.join(' · ')}）` : ''}`
}
</script>

<template>
  <div>
    <div v-if="!props.mapFilterFixed" class="cs-toolbar">
      <div class="cs-chip-group">
        <button
          v-for="m in mapOptions"
          :key="m.id"
          class="cs-chip"
          :class="{ active: mapFilter === m.id }"
          @click="mapFilter = m.id"
        >
          {{ m.name }}
        </button>
      </div>
      <div style="display: flex; flex-wrap: wrap; gap: 8px; align-items: center">
        <div class="cs-chip-group">
          <button
            v-for="r in ['ALL', 'Normal', 'Elite', 'Boss']"
            :key="r"
            class="cs-chip"
            :class="{ active: rankFilter === r }"
            @click="rankFilter = r"
          >
            {{ r === 'ALL' ? '全档位' : TIER_LABEL[r] }}
          </button>
        </div>
        <div class="cs-search-box">
          <Search :size="14" class="cs-search-ico" />
          <input v-model="keyword" class="cs-input" placeholder="搜索敌人..." style="width: 155px" />
        </div>
      </div>
    </div>

    <div class="cs-table-wrap">
      <table class="cs-table">
        <thead>
          <tr>
            <th>敌人</th>
            <th v-if="!props.mapFilterFixed">地图</th>
            <th><button class="cs-th-sort" :class="{ active: sortKey === 'hp' }" @click="toggleSort('hp')">生命 <component :is="sortIcon('hp')" :size="12" /></button></th>
            <th><button class="cs-th-sort" :class="{ active: sortKey === 'def' }" @click="toggleSort('def')">防御 <component :is="sortIcon('def')" :size="12" /></button></th>
            <th><button class="cs-th-sort" :class="{ active: sortKey === 'atk' }" @click="toggleSort('atk')">攻击 / 碰伤 <component :is="sortIcon('atk')" :size="12" /></button></th>
            <th><button class="cs-th-sort" :class="{ active: sortKey === 'speed' }" @click="toggleSort('speed')">移速 <component :is="sortIcon('speed')" :size="12" /></button></th>
            <th>抗性</th>
            <th><button class="cs-th-sort" :class="{ active: sortKey === 'xp' }" @click="toggleSort('xp')">经验 <component :is="sortIcon('xp')" :size="12" /></button></th>
            <th>技能</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="e in enemies" :key="e.id">
            <td>
              <div style="display: flex; align-items: center; gap: 10px">
                <div class="cs-icon-box" style="width: 36px; height: 36px; padding: 3px">
                  <img v-if="e.icon" :src="artUrl(e.icon)" :alt="e.name" class="cs-pixel" />
                </div>
                <div>
                  <div style="display: flex; align-items: center; gap: 6px">
                    <strong>{{ e.name }}</strong>
                    <span class="cs-badge" :class="`cs-tier-${e.rank}`">{{ TIER_LABEL[e.rank] }}</span>
                  </div>
                  <div v-if="e.flying || e.waterOnly || e.moveMode !== 'Chase'" class="cs-muted" style="display: flex; align-items: center; gap: 6px; font-size: 11px; margin-top: 2px">
                    <span v-if="e.flying" style="display: inline-flex; align-items: center; gap: 2px"><Feather :size="11" /> 飞行</span>
                    <span v-if="e.waterOnly" style="display: inline-flex; align-items: center; gap: 2px"><Waves :size="11" /> 仅水域</span>
                    <span v-if="e.moveMode !== 'Chase'">{{ MOVE_MODE_LABEL[e.moveMode] }}</span>
                  </div>
                </div>
              </div>
            </td>
            <td v-if="!props.mapFilterFixed">{{ e.mapName }}</td>
            <td class="cs-mono"><b>{{ e.maxHealth }}</b></td>
            <td class="cs-mono">{{ e.defense }}</td>
            <td class="cs-mono">{{ e.attackPower }} / {{ e.contactDamage }}</td>
            <td class="cs-mono">{{ e.moveSpeed }}m/s</td>
            <td style="white-space: normal; min-width: 140px">
              <span v-if="!resistTags(e).length" class="cs-muted">—</span>
              <div v-else style="display: flex; flex-wrap: wrap; gap: 4px">
                <span
                  v-for="(t, i) in resistTags(e)"
                  :key="i"
                  class="cs-badge"
                  :class="t.kind === 'neg' ? 'cs-tag-neg' : 'cs-tag-plain'"
                  style="font-size: 11px"
                >
                  {{ t.text }}
                </span>
              </div>
            </td>
            <td class="cs-mono">{{ e.xpReward }}+{{ e.bonusXp }}</td>
            <td style="white-space: normal; min-width: 240px; font-size: 12px; line-height: 1.5">
              <span v-if="!e.skills.length" class="cs-muted">纯碰撞近战</span>
              <div v-for="sid in e.skills" :key="sid">{{ skillBrief(e.attackPower, sid) }}</div>
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <div v-if="!props.mapFilterFixed" style="margin-top: 12px">
      <button class="cs-ghost-btn" @click="showSkillsTable = !showSkillsTable">
        <component :is="showSkillsTable ? ChevronUp : ChevronDown" :size="15" />
        {{ showSkillsTable ? '收起敌方技能参数表' : '敌方技能参数表' }}
      </button>

      <div v-if="showSkillsTable" class="cs-table-wrap" style="margin-top: 10px">
        <table class="cs-table">
          <thead>
            <tr>
              <th>形态</th>
              <th>触发</th>
              <th>冷却</th>
              <th>伤害倍率</th>
              <th>射程 / 半径 / 张角</th>
              <th>速度 × 数量</th>
              <th>前摇 / 持续</th>
              <th>效果说明</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="s in gameData.skills" :key="s.id">
              <td><strong>{{ SKILL_SHAPE_LABEL[s.shape] || s.shape }}</strong></td>
              <td>{{ s.trigger === 'OnDeath' ? '死亡时' : '射程内' }}</td>
              <td class="cs-mono">{{ s.cooldown }}s</td>
              <td class="cs-mono">{{ s.damagePercent }}%</td>
              <td class="cs-mono">{{ s.range }}m / {{ s.radius }}m / {{ s.angle }}°</td>
              <td class="cs-mono">{{ s.speed }}m/s × {{ s.count }}</td>
              <td class="cs-mono">{{ s.windup }}s / {{ s.duration }}s</td>
              <td style="white-space: normal; min-width: 200px">{{ s.note }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
  </div>
</template>
