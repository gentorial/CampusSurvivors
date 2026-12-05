import { defineConfig } from 'vitepress'

const base = process.env.VITEPRESS_BASE || '/CampusSurvivors/wiki/'
const playUrl = process.env.CAMPUS_PLAY_URL || 'https://gentorial.github.io/CampusSurvivors/'
const repoUrl = 'https://github.com/gentorial/CampusSurvivors'

export default defineConfig({
  lang: 'zh-CN',
  title: '妮可幸存者 Wiki',
  description: '妮可幸存者（CampusSurvivors）全量数值百科、伤害机制公式、交互地图与构筑模拟器',
  base,
  cleanUrls: false,
  lastUpdated: false,
  appearance: 'dark',
  head: [
    ['meta', { name: 'theme-color', content: '#0b1020' }],
  ],
  markdown: {
    math: true,
  },
  themeConfig: {
    siteTitle: '妮可幸存者 Wiki',
    nav: [
      { text: '首页', link: '/' },
      {
        text: '机制公式',
        items: [
          { text: '伤害与减伤管线', link: '/mechanics/damage' },
          { text: '四大元素与平衡边界', link: '/mechanics/elements' },
          { text: '成长曲线与刷怪节奏', link: '/mechanics/progression' },
        ],
      },
      {
        text: '全量图鉴',
        items: [
          { text: '武器库', link: '/database/weapons' },
          { text: '配件库', link: '/database/parts' },
          { text: '元素核心', link: '/database/cores' },
          { text: '圣遗物', link: '/database/relics' },
          { text: '敌人与技能', link: '/database/enemies' },
        ],
      },
      {
        text: '地图与 BOSS',
        items: [
          { text: '世界地图与传送网', link: '/maps/' },
          { text: '樱花大道 · 期中考试', link: '/maps/sakura-avenue' },
          { text: '水上报告厅 · 鸽王', link: '/maps/water-hall' },
          { text: '郭沫若广场 · 郭沫若雕像', link: '/maps/guo-moruo-plaza' },
          { text: '食堂 · 食堂阿姨', link: '/maps/canteen' },
          { text: '操场 · 狂野足球', link: '/maps/sports-field' },
          { text: 'KTX 实验大厅 · 科大一环', link: '/maps/ktx-lab' },
        ],
      },
      { text: '计算器', link: '/tools/calculator' },
      { text: '在线游玩', link: playUrl, target: '_self' },
    ],
    sidebar: {
      '/mechanics/': [
        {
          text: '核心机制与底层公式',
          items: [
            { text: '伤害结算与减伤管线', link: '/mechanics/damage' },
            { text: '四大元素与隐藏上限', link: '/mechanics/elements' },
            { text: '升级曲线与波次刷怪', link: '/mechanics/progression' },
          ],
        },
        {
          text: '相关工具',
          items: [
            { text: '伤害与构筑计算器', link: '/tools/calculator' },
          ],
        },
      ],
      '/database/': [
        {
          text: '全量数值数据库',
          items: [
            { text: '武器库', link: '/database/weapons' },
            { text: '武器配件库', link: '/database/parts' },
            { text: '元素核心与天赋树', link: '/database/cores' },
            { text: '传说圣遗物', link: '/database/relics' },
            { text: '敌人与技能全表', link: '/database/enemies' },
          ],
        },
      ],
      '/maps/': [
        {
          text: '校园地图与 BOSS 专题',
          items: [
            { text: '世界地图与传送网', link: '/maps/' },
            { text: 'Ⅰ 樱花大道（期中考试）', link: '/maps/sakura-avenue' },
            { text: 'Ⅱ 水上报告厅（鸽王）', link: '/maps/water-hall' },
            { text: 'Ⅱ 郭沫若广场（郭沫若雕像）', link: '/maps/guo-moruo-plaza' },
            { text: 'Ⅲ 食堂（食堂阿姨）', link: '/maps/canteen' },
            { text: 'Ⅲ 操场（狂野足球）', link: '/maps/sports-field' },
            { text: 'Ⅳ KTX 实验大厅（科大一环）', link: '/maps/ktx-lab' },
          ],
        },
      ],
      '/tools/': [
        {
          text: '实用小工具',
          items: [
            { text: '伤害与构筑计算器', link: '/tools/calculator' },
          ],
        },
        {
          text: '参考公式',
          items: [
            { text: '伤害结算与减伤管线', link: '/mechanics/damage' },
            { text: '武器库', link: '/database/weapons' },
          ],
        },
      ],
    },
    search: {
      provider: 'local',
      options: {
        translations: {
          button: {
            buttonText: '搜索数值 / 武器 / 敌人 / 地图',
            buttonAriaLabel: '搜索百科',
          },
          modal: {
            noResultsText: '没有找到匹配条目',
            resetButtonTitle: '清空查询',
            footer: {
              selectText: '选择',
              navigateText: '切换',
              closeText: '关闭',
            },
          },
        },
      },
    },
    socialLinks: [
      { icon: 'github', link: repoUrl },
    ],
    outline: {
      level: [2, 3],
      label: '本页目录',
    },
    docFooter: {
      prev: '上一页',
      next: '下一页',
    },
    footer: {
      copyright: '妮可幸存者 · CampusSurvivors',
    },
  },
})
