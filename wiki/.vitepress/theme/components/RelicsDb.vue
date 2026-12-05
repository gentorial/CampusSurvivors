<script setup lang="ts">
import gameData from '../../data/game-data.json'
import { artUrl } from '../utils'

const extraNotes: Record<string, string> = {
  r01: '立即连续授予 5 次升级三选一机会，适合前期快速成型核心或补齐武器槽。',
  r02: '防御 +30 走 d/(d+100) 减伤曲线（0 防起步时等价约 23.1% 承伤减免），元素增伤独立叠加。',
  r03: '冷却倍率乘算 ×0.60（即 −40% 冷却），移速 +25% 显著提升走位与操场校园跑效率。',
  r04: '同时拉高元素附加比例（+40%）与元素增伤（+25%），四核心流派泛用神装。',
  r05: '近战挥砍与穿透攻击均额外打 1 段（实际输出接近翻倍），且环绕武器伤害 +75%。',
  r06: '高风险高收益：刷怪间隔 ×0.75（刷怪提速 33%）带来更多经验，配合击杀回 1 血与 +80% 攻击。',
  r07: '动态条件判定：最大生命 +50 并回满；当当前血量 > 50% 最大生命时实时生效冷却 ×0.70（−30%）与武器伤害 +20%。',
  r08: '纯元素核爆输出向，+50% 元素增伤与 +30% 元素附加。',
  r09: '暴击率直接 +40%（含基础 5% 达 45%），暴伤 +30%（基础 150% → 180%），期望物理/直伤大涨。',
}
</script>

<template>
  <div class="cs-grid-cards">
    <div
      v-for="r in gameData.relics"
      :key="r.id"
      class="cs-card"
      style="border-top: 2px solid var(--cs-tier-legendary)"
    >
      <div class="cs-card-head">
        <div class="cs-icon-box" style="border-color: rgba(245, 185, 66, 0.45)">
          <img v-if="r.icon" :src="artUrl(r.icon)" :alt="r.name" class="cs-pixel" />
        </div>
        <div>
          <div style="display: flex; align-items: center; gap: 8px">
            <strong style="font-size: 16px">{{ r.name }}</strong>
            <span class="cs-badge cs-tier-Legendary">传说圣遗物</span>
          </div>
          <div class="cs-mono cs-muted" style="margin-top: 2px">{{ r.id }}</div>
        </div>
      </div>

      <div style="font-weight: 600; color: var(--cs-tier-legendary); font-size: 14px">{{ r.desc }}</div>
      <div class="cs-note">{{ extraNotes[r.id] || '' }}</div>
    </div>
  </div>
</template>
