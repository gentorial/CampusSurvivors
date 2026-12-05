<script setup lang="ts">
import { computed, ref } from 'vue'
import gameData from '../../data/game-data.json'
import { artUrl, MOVE_MODE_LABEL, SKILL_SHAPE_LABEL, TIER_LABEL } from '../utils'

const props = defineProps<{
  mapFilterFixed?: string
}>()

const mapFilter = ref(props.mapFilterFixed || 'ALL')
const rankFilter = ref('ALL')
const keyword = ref('')
const showSkillsTable = ref(false)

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
      if (q && !`${e.id} ${e.name} ${e.mapName} ${e.skills.join(' ')}`.toLowerCase().includes(q)) return false
      return true
    })
    .slice()
    .sort((a, b) => {
      if (a.mapOrder !== b.mapOrder) return a.mapOrder - b.mapOrder
      const rankOrd: Record<string, number> = { Normal: 0, Elite: 1, Boss: 2 }
      return (rankOrd[a.rank] ?? 0) - (rankOrd[b.rank] ?? 0)
    })
})

function fmtRes(v: number): string {
  if (!v) return '0%'
  return v > 0 ? `+${v}%` : `${v}%`
}

function skillDamagePreview(attackPower: number, skillId: string): string {
  const s = skillMap.value[skillId]
  if (!s) return skillId
  const dmg = s.damagePercent > 0 ? Number(((attackPower * s.damagePercent) / 100).toFixed(1)) : 0
  const parts: string[] = [SKILL_SHAPE_LABEL[s.shape] || s.shape]
  if (s.cooldown > 0) parts.push(`CD ${s.cooldown}s`)
  if (s.damagePercent > 0) parts.push(`${s.damagePercent}%（约${dmg}伤）`)
  if (s.range > 0) parts.push(`距${s.range}m`)
  if (s.radius > 0) parts.push(`半径${s.radius}m`)
  if (s.speed > 0) parts.push(`速${s.speed}m/s`)
  if (s.windup > 0) parts.push(`前摇${s.windup}s`)
  return `${s.note || s.id}（${parts.join(' · ')}）`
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
      <div class="cs-chip-group">
        <button
          v-for="r in ['ALL', 'Normal', 'Elite', 'Boss']"
          :key="r"
          class="cs-chip"
          :class="{ active: rankFilter === r }"
          @click="rankFilter = r"
        >
          {{ r === 'ALL' ? '全部档位' : TIER_LABEL[r] }}
        </button>
      </div>
      <input v-model="keyword" class="cs-input" placeholder="搜索敌人名 / ID / 技能..." />
    </div>

    <div class="cs-muted" style="margin-bottom: 8px">
      共显示 <b>{{ enemies.length }}</b> 种敌人。数值已自动套用各区域难度倍率（樱花大道 ×0.60、水上报告厅 ×1.25/×1.20、郭沫若广场 ×1.35/×1.30、操场 ×1.25）。
    </div>

    <div class="cs-table-wrap">
      <table class="cs-table">
        <thead>
          <tr>
            <th>敌人</th>
            <th>档位 / 地图</th>
            <th>实际生命</th>
            <th>防御</th>
            <th>攻击力</th>
            <th>碰撞伤 / 间隔</th>
            <th>移速 / 体积</th>
            <th>物抗 / 元抗 / 状抗 / 击退 / 控抗</th>
            <th>索敌 / 射程</th>
            <th>经验 (+额外)</th>
            <th>权重</th>
            <th>挂载技能（含实算参数）</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="e in enemies" :key="e.id">
            <td>
              <div style="display: flex; align-items: center; gap: 8px">
                <div class="cs-icon-box" style="width: 34px; height: 34px; padding: 2px">
                  <img v-if="e.icon" :src="artUrl(e.icon)" :alt="e.name" class="cs-pixel" />
                </div>
                <div>
                  <strong>{{ e.name }}</strong>
                  <div class="cs-mono cs-muted" style="font-size: 11px">
                    {{ e.id }}
                    <span v-if="e.flying"> · 飞行</span>
                    <span v-if="e.waterOnly"> · 仅水域</span>
                    <span v-if="e.moveMode !== 'Chase'"> · {{ MOVE_MODE_LABEL[e.moveMode] }}</span>
                  </div>
                </div>
              </div>
            </td>
            <td>
              <span class="cs-badge" :class="`cs-tier-${e.rank}`">{{ TIER_LABEL[e.rank] }}</span>
              <div class="cs-muted" style="font-size: 12px; margin-top: 2px">{{ e.mapName }}</div>
            </td>
            <td class="cs-mono">
              <b>{{ e.maxHealth }}</b>
              <div v-if="e.maxHealth !== e.rawHp" class="cs-muted" style="font-size: 11px">原表 {{ e.rawHp }}</div>
            </td>
            <td class="cs-mono">{{ e.defense }}</td>
            <td class="cs-mono">{{ e.attackPower }}</td>
            <td class="cs-mono">{{ e.contactDamage }} / {{ e.contactInterval }}s</td>
            <td class="cs-mono">{{ e.moveSpeed }}m/s<br /><span class="cs-muted">{{ e.sizeMeters }}m</span></td>
            <td class="cs-mono" style="font-size: 12px">
              物{{ fmtRes(e.physicalResist) }} · 元{{ fmtRes(e.elementResist) }} · 状{{ fmtRes(e.statusResist) }}<br />
              退{{ fmtRes(e.knockbackResistance) }} · 控{{ fmtRes(e.controlResist) }}
            </td>
            <td class="cs-mono">{{ e.aggroRange }}m / {{ e.attackRange }}m</td>
            <td class="cs-mono">{{ e.xpReward }} (+{{ e.bonusXp }})</td>
            <td class="cs-mono">{{ e.spawnWeight }}</td>
            <td style="white-space: normal; min-width: 260px; font-size: 12px; line-height: 1.5">
              <div v-if="!e.skills.length" class="cs-muted">纯碰撞近战</div>
              <div v-for="(sid, sIdx) in e.skills" :key="sid">
                • {{ skillDamagePreview(e.attackPower, sid) }}
                <span v-if="e.skills.length > 1" class="cs-muted">[权重 {{ e.skillWeights[sIdx] ?? 1 }}]</span>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <div v-if="!props.mapFilterFixed" style="margin-top: 18px">
      <button class="cs-chip" :class="{ active: showSkillsTable }" @click="showSkillsTable = !showSkillsTable">
        {{ showSkillsTable ? '收起 25 个敌人技能原始参数总表' : '展开 25 个敌人技能原始参数总表' }}
      </button>

      <div v-if="showSkillsTable" class="cs-table-wrap" style="margin-top: 10px">
        <table class="cs-table">
          <thead>
            <tr>
              <th>技能 ID</th>
              <th>形态 / 触发</th>
              <th>冷却</th>
              <th>伤害倍率</th>
              <th>射程 / 半径 / 张角</th>
              <th>速度 / 数量</th>
              <th>前摇 / 后摇 / 持续</th>
              <th>说明</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="s in gameData.skills" :key="s.id">
              <td class="cs-mono"><b>{{ s.id }}</b></td>
              <td>{{ SKILL_SHAPE_LABEL[s.shape] || s.shape }} · {{ s.trigger === 'OnDeath' ? '死亡触发' : '射程内' }}</td>
              <td class="cs-mono">{{ s.cooldown }}s</td>
              <td class="cs-mono">{{ s.damagePercent }}%</td>
              <td class="cs-mono">{{ s.range }}m / {{ s.radius }}m / {{ s.angle }}°</td>
              <td class="cs-mono">{{ s.speed }}m/s × {{ s.count }}</td>
              <td class="cs-mono">{{ s.windup }}s / {{ s.recovery }}s / {{ s.duration }}s</td>
              <td style="white-space: normal; min-width: 200px">{{ s.note }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
  </div>
</template>
