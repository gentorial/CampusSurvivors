<script setup lang="ts">
import { Sparkles } from 'lucide-vue-next'
import gameData from '../../data/game-data.json'
import { artUrl } from '../utils'
</script>

<template>
  <div class="cs-subgrid-2 cols-3">
    <div v-for="r in gameData.relics" :key="r.id" class="cs-card">
      <div class="cs-card-head">
        <div class="cs-icon-box">
          <img v-if="r.icon" :src="artUrl(r.icon)" :alt="r.name" class="cs-pixel" />
        </div>
        <div style="flex: 1; min-width: 0">
          <div style="display: flex; align-items: center; justify-content: space-between; gap: 6px">
            <strong style="font-size: 16px">{{ r.name }}</strong>
            <span class="cs-badge cs-tier-Legendary" style="gap: 3px">
              <Sparkles :size="11" /> 圣遗物
            </span>
          </div>
        </div>
      </div>

      <div style="font-size: 14px; line-height: 1.6; color: var(--vp-c-text-1)">{{ r.desc }}</div>
    </div>
  </div>
</template>
