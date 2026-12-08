<script setup lang="ts">
import { computed, ref } from 'vue'
import { withBase } from 'vitepress'
import { ArrowRight, DoorOpen, MapPin, Waves, X } from 'lucide-vue-next'
import gameData from '../../data/game-data.json'
import { artUrl } from '../utils'

const props = defineProps<{
  mapId: string
}>()

const map = computed(() => gameData.maps.find((m) => m.id === props.mapId) || gameData.maps[0])

const showPortals = ref(true)
const showMechanics = ref(true)
const showWater = ref(true)
const selectedPoi = ref<{ title: string; coord: string; desc: string; href?: string } | null>(null)

const slugMap: Record<string, string> = Object.fromEntries(gameData.maps.map((m) => [m.id, m.slug]))

function toLeftPct(x: number): number {
  return ((x + map.value.widthMeters / 2) / map.value.widthMeters) * 100
}

function toTopPct(y: number): number {
  return ((map.value.heightMeters / 2 - y) / map.value.heightMeters) * 100
}

function rectStyle(r: { x: number; y: number; w: number; h: number }) {
  return {
    left: `${toLeftPct(r.x)}%`,
    top: `${toTopPct(r.y + r.h)}%`,
    width: `${(r.w / map.value.widthMeters) * 100}%`,
    height: `${(r.h / map.value.heightMeters) * 100}%`,
  }
}

// treeZones / tableZones 在 MapData.TableZone 中以 (x, y) 为中心点，而非左下角
function centerRectStyle(r: { x: number; y: number; w: number; h: number }) {
  return {
    left: `${toLeftPct(r.x - r.w / 2)}%`,
    top: `${toTopPct(r.y + r.h / 2)}%`,
    width: `${(r.w / map.value.widthMeters) * 100}%`,
    height: `${(r.h / map.value.heightMeters) * 100}%`,
  }
}

function circleStyle(cx: number, cy: number, radius: number) {
  return {
    left: `${toLeftPct(cx - radius)}%`,
    top: `${toTopPct(cy + radius)}%`,
    width: `${((radius * 2) / map.value.widthMeters) * 100}%`,
    height: `${((radius * 2) / map.value.heightMeters) * 100}%`,
  }
}

function ellipseStyle(cx: number, cy: number, rx: number, ry: number) {
  return {
    left: `${toLeftPct(cx - rx)}%`,
    top: `${toTopPct(cy + ry)}%`,
    width: `${((rx * 2) / map.value.widthMeters) * 100}%`,
    height: `${((ry * 2) / map.value.heightMeters) * 100}%`,
  }
}

function pickPoi(title: string, coord: string, desc: string, targetMapId?: string) {
  selectedPoi.value = {
    title,
    coord,
    desc,
    href: targetMapId && slugMap[targetMapId] ? withBase(`/maps/${slugMap[targetMapId]}`) : undefined,
  }
}
</script>

<template>
  <div class="cs-panel">
    <div style="display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 10px; margin-bottom: 12px">
      <div>
        <strong style="font-size: 16px">{{ map.name }}</strong>
        <span class="cs-muted cs-mono" style="margin-left: 8px">{{ map.widthMeters }}m × {{ map.heightMeters }}m</span>
      </div>
      <div class="cs-chip-group">
        <button class="cs-chip" :class="{ active: showPortals }" @click="showPortals = !showPortals">
          <DoorOpen :size="13" /> 传送门
        </button>
        <button class="cs-chip" :class="{ active: showMechanics }" @click="showMechanics = !showMechanics">
          <MapPin :size="13" /> 机关点位
        </button>
        <button v-if="map.water.length" class="cs-chip" :class="{ active: showWater }" @click="showWater = !showWater">
          <Waves :size="13" /> 水域
        </button>
      </div>
    </div>

    <div
      style="position: relative; width: 100%; border: 1px solid var(--cs-border-strong); overflow: hidden; background: #050811"
      :style="{ aspectRatio: `${map.widthMeters} / ${map.heightMeters}` }"
    >
      <img
        v-if="map.image"
        :src="artUrl(map.image)"
        :alt="map.name"
        style="width: 100%; height: 100%; display: block; object-fit: fill"
      />

      <!-- 水域 -->
      <template v-if="showWater">
        <div
          v-for="(w, i) in map.water"
          :key="'w' + i"
          :style="rectStyle(w)"
          class="atlas-zone atlas-water"
          title="水域区域（水禽专属活动区）"
          @click="pickPoi(`水域区域 #${i + 1}`, `(${w.x}, ${w.y}) ${w.w}m × ${w.h}m`, '白鹭、黑天鹅等水禽仅能在此水域内移动（大白鹅精英可自由上岸）；飞鸟可自由跨区。')"
        />
      </template>

      <!-- 操场跑道内外椭圆 -->
      <template v-if="showMechanics && map.track">
        <div
          :style="ellipseStyle(map.track.cx, map.track.cy, map.track.outerX, map.track.outerY)"
          class="atlas-ellipse atlas-track-outer"
          @click="pickPoi('校园跑道环带', `圆心 (${map.track.cx}, ${map.track.cy}) 外半轴 ${map.track.outerX}×${map.track.outerY}m`, `沿内外椭圆之间的跑道环带累计跑满 ${map.track.laps} 圈（顺逆皆可），即可提前召唤「狂野足球」。`)"
        />
        <div
          :style="ellipseStyle(map.track.cx, map.track.cy, map.track.innerX, map.track.innerY)"
          class="atlas-ellipse atlas-track-inner"
        />
      </template>

      <!-- 操场球门 -->
      <template v-if="showMechanics">
        <div
          v-for="(g, i) in map.goalZones"
          :key="'g' + i"
          :style="rectStyle(g)"
          class="atlas-zone atlas-goal"
          @click="pickPoi(`足球门 #${i + 1}`, `(${g.x}, ${g.y}) ${g.w}m × ${g.h}m`, '引诱狂野足球 BOSS 冲进此区域可触发「进球」，使其陷入 7 秒超长眩晕并承受 150% 易伤！')"
        >
          <span class="atlas-tag">球门</span>
        </div>
      </template>

      <!-- 樱花树 / 餐桌 -->
      <template v-if="showMechanics">
        <div
          v-for="(tz, i) in map.treeZones"
          :key="'t' + i"
          :style="centerRectStyle(tz)"
          class="atlas-zone atlas-tree"
          @click="pickPoi(`樱花树 #${i + 1}`, `(${tz.x}, ${tz.y}) ${tz.w}m × ${tz.h}m`, '经过树下会掉落回血 5% 的樱花瓣；全部 8 棵树都穿过一次将提前召唤「期中考试」BOSS。')"
        >
          <span class="atlas-tag">{{ i + 1 }}</span>
        </div>

        <div
          v-for="(tb, i) in map.tableZones"
          :key="'tb' + i"
          :style="centerRectStyle(tb)"
          class="atlas-zone atlas-table"
          :class="{ 'atlas-round': tb.round }"
          @click="pickPoi(`食堂餐桌 #${i + 1}${tb.round ? '（圆桌）' : '（长桌）'}`, `(${tb.x}, ${tb.y}) ${tb.w}m × ${tb.h}m`, '可绕桌卡位规避近战怪；踩遍全部 8 张餐桌会立刻激怒并提前刷出「食堂阿姨」BOSS。')"
        >
          <span class="atlas-tag">桌{{ i + 1 }}</span>
        </div>
      </template>

      <!-- 水上报告厅喷泉 -->
      <template v-if="showMechanics">
        <div
          v-for="(f, i) in map.fountains"
          :key="'f' + i"
          :style="circleStyle(f.x, f.y, f.radius)"
          class="atlas-circle atlas-fountain"
          @click="pickPoi(f.label, `(${f.x}, ${f.y}) 半径 ${f.radius}m`, '每 8 秒自动喷发一次：瞬间清除 3.4m 半径内全部敌方子弹，并将范围内敌人震浮空 2 秒。')"
        >
          <span class="atlas-tag">{{ f.label }}</span>
        </div>
      </template>

      <!-- 郭沫若雕像 -->
      <div
        v-if="showMechanics && map.statue"
        :style="circleStyle(map.statue.x, map.statue.y, Math.max(1.5, map.statue.radius))"
        class="atlas-circle atlas-statue"
        @click="pickPoi('郭沫若雕像', `(${map.statue.x}, ${map.statue.y}) 判定半径 ${map.statue.radius}m`, '撞击 3 次（每次触发后 10s 冷却）将唤醒雕像本体成为 BOSS「郭沫若雕像」。')"
      >
        <span class="atlas-tag">雕像</span>
      </div>

      <!-- KTX 实验大厅诊断校准台 -->
      <template v-if="showMechanics && map.diagnosticStations?.length">
        <div
          v-for="(ds, i) in map.diagnosticStations"
          :key="'ds' + i"
          :style="circleStyle(ds.x, ds.y, ds.r)"
          class="atlas-circle atlas-station"
          @click="pickPoi(`激光/微波诊断台 #${i + 1}`, `(${ds.x}, ${ds.y}) 半径 ${ds.r}m`, '站入圈内读条 2.0s 完成单站校准；4 座全部校准后触发「兆安培放电启动」，立即唤醒终极 BOSS「KTX · 科大一环」。')"
        >
          <span class="atlas-tag">诊断{{ i + 1 }}</span>
        </div>
      </template>

      <!-- 传送门 -->
      <template v-if="showPortals">
        <div
          v-for="(p, i) in map.portals"
          :key="'p' + i"
          :style="rectStyle(p.rect)"
          class="atlas-zone atlas-portal"
          @click="pickPoi(`传送门 → ${p.label}`, `入口 (${p.rect.x}, ${p.rect.y}) → 落点 (${p.spawnAt.x}, ${p.spawnAt.y})`, `踩入此区域传送至【${p.label}】（难度 ${p.tier}）。切图后本图计时与波次进度会被单独保存。`, p.target)"
        >
          <span class="atlas-tag">→ {{ p.label }}</span>
        </div>
      </template>

      <!-- 玩家出生点 -->
      <div
        class="atlas-spawn"
        :style="{ left: `${toLeftPct(map.spawn.x)}%`, top: `${toTopPct(map.spawn.y)}%` }"
        @click="pickPoi('默认出生点', `(${map.spawn.x}, ${map.spawn.y})`, '直接进入本图时玩家的初始坐标。通过传送门进入时则会落在对应传送门的 spawnAt 坐标。')"
      >
        ★
      </div>
    </div>

    <div
      style="margin-top: 10px; padding-top: 10px; border-top: 1px solid var(--cs-border); min-height: 44px; font-size: 13px"
    >
      <template v-if="selectedPoi">
        <div style="display: flex; justify-content: space-between; align-items: center; gap: 10px; flex-wrap: wrap">
          <div>
            <strong>{{ selectedPoi.title }}</strong>
            <span class="cs-mono cs-muted" style="margin-left: 8px">{{ selectedPoi.coord }}</span>
          </div>
          <div style="display: flex; align-items: center; gap: 4px">
            <a v-if="selectedPoi.href" :href="selectedPoi.href" class="cs-ghost-btn" style="text-decoration: none; color: var(--vp-c-brand-1)">
              前往目标地图 <ArrowRight :size="14" />
            </a>
            <button class="cs-icon-btn" title="清除选中" aria-label="清除选中" @click="selectedPoi = null">
              <X :size="15" />
            </button>
          </div>
        </div>
        <div class="cs-note" style="margin-top: 4px">{{ selectedPoi.desc }}</div>
      </template>
      <template v-else>
        <span class="cs-muted">点击地图上的标记查看位置与机制。</span>
      </template>
    </div>
  </div>
</template>

<style scoped>
.atlas-zone,
.atlas-circle,
.atlas-ellipse {
  position: absolute;
  box-sizing: border-box;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
}

.atlas-water {
  border: 1px dashed rgba(98, 212, 255, 0.75);
  background: rgba(98, 212, 255, 0.14);
}

.atlas-portal {
  border: 2px solid #5ea8ff;
  background: rgba(94, 168, 255, 0.28);
  z-index: 6;
}

.atlas-tree {
  border: 2px solid #ff9ec4;
  background: rgba(255, 158, 196, 0.25);
  z-index: 4;
}

.atlas-table {
  border: 2px solid #f5b942;
  background: rgba(245, 185, 66, 0.22);
  z-index: 4;
}

.atlas-round {
  border-radius: 50%;
}

.atlas-goal {
  border: 2px solid #ff5c6c;
  background: rgba(255, 92, 108, 0.28);
  z-index: 5;
}

.atlas-circle {
  border-radius: 50%;
  z-index: 5;
}

.atlas-fountain {
  border: 2px dashed #62d4ff;
  background: rgba(98, 212, 255, 0.22);
}

.atlas-statue {
  border: 2px solid #c285ff;
  background: rgba(194, 133, 255, 0.30);
}

.atlas-station {
  border: 2px solid #42e8ff;
  background: rgba(66, 232, 255, 0.24);
}

.atlas-ellipse {
  border-radius: 50%;
  pointer-events: none;
}

.atlas-track-outer {
  border: 2px dashed #58e07c;
  background: rgba(88, 224, 124, 0.08);
  pointer-events: auto;
  z-index: 2;
}

.atlas-track-inner {
  border: 2px dashed rgba(88, 224, 124, 0.75);
  background: rgba(10, 15, 28, 0.18);
  z-index: 3;
}

.atlas-spawn {
  position: absolute;
  transform: translate(-50%, -50%);
  width: 24px;
  height: 24px;
  border-radius: 50%;
  background: #58e07c;
  color: #05110a;
  font-weight: 900;
  font-size: 14px;
  display: flex;
  align-items: center;
  justify-content: center;
  cursor: pointer;
  z-index: 8;
  box-shadow: 0 0 0 2px #0a0f1c;
}

.atlas-tag {
  background: rgba(6, 10, 20, 0.82);
  color: #fff;
  font-size: 11px;
  line-height: 1.2;
  padding: 2px 5px;
  white-space: nowrap;
  border: 1px solid rgba(255, 255, 255, 0.25);
}
</style>
