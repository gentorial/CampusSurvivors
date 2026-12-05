---
layout: home

hero:
  name: 校园幸存者 Wiki
  text: 全量数值百科 & 地图攻略站
  tagline: 数值直接从游戏源码与地图配置自动提取，补齐游戏内图鉴未展示的隐藏参数、减伤公式、敌人技能与精确点位。
  actions:
    - theme: brand
      text: 浏览全量图鉴
      link: /database/weapons
    - theme: alt
      text: 探索 5 张交互地图
      link: /maps/
    - theme: alt
      text: 伤害与构筑计算器
      link: /tools/calculator
    - theme: alt
      text: 立即在线试玩 (WebGL)
      link: https://gentorial.github.io/CampusSurvivors/
      target: _self

features:
  - icon: ⚔️
    title: 14 把武器 · 23 件配件
    details: 包含扇形张角、弹道速度、击退力度、环绕公转半径/转速，以及「某科学的超计算机」全部 25 种符号弹固定倍率明细。
    link: /database/weapons
  - icon: ❄️
    title: 4 大元素核心 · 9 件圣遗物
    details: 网安(冰) / 化材(火) / 生命(毒) / 物理(雷) 完整根节点参数、内置 CD、平衡上限与 32 个节点全部等级数值。
    link: /database/cores
  - icon: 👾
    title: 30 种敌人 · 25 个技能全表
    details: 自动套用各图真实难度倍率，完整公开游戏内图鉴隐藏的攻击力、碰撞伤害、五维抗性、经验与技能前摇/冷却。
    link: /database/enemies
  - icon: 🗺️
    title: 5 张高清交互全景地图
    details: 基于世界坐标精确叠加出生点、传送门、水域、喷泉、8 棵樱花树、8 张餐桌、雕像、跑道与球门，并附 BOSS 阶段拆解。
    link: /maps/
  - icon: 📐
    title: 底层伤害公式与成长曲线
    details: 完整记录防御除法曲线 d/(d+100)、物理与元素分段结算、多元素超 100% 归一化、70% 冷却上限及刷怪节奏爬坡。
    link: /mechanics/damage
  - icon: 🧮
    title: 实时伤害 & 构筑模拟器
    details: 支持一键套用 30 种敌人面板测实际伤害，或自由组合武器、适配配件与圣遗物测算最终冷却与对单期望 DPS。
    link: /tools/calculator
---

<div class="cs-panel" style="max-width: 1152px; margin: 28px auto 0">
  <div style="display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 10px">
    <div>
      <strong>数据单一真相源保证</strong>
      <div class="cs-note" style="margin-top: 4px">
        本站全部数值由 <code>wiki/scripts/sync-data.mjs</code> 在构建时直接解析
        <code>DefaultContent.cs</code>、<code>GameConfig.cs</code>、<code>RelicPanel.cs</code>、<code>DamageCalculator.cs</code> 与 <code>Assets/Resources/Maps/*.json</code> 自动生成，与游戏当前版本保持严格同步。
      </div>
    </div>
    <a href="./mechanics/damage" class="cs-chip active" style="text-decoration: none">查看底层公式 →</a>
  </div>
</div>
