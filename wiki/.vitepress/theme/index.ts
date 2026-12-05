import DefaultTheme from 'vitepress/theme'
import type { Theme } from 'vitepress'
import './custom.css'

import WeaponsDb from './components/WeaponsDb.vue'
import PartsDb from './components/PartsDb.vue'
import CoresDb from './components/CoresDb.vue'
import RelicsDb from './components/RelicsDb.vue'
import EnemiesDb from './components/EnemiesDb.vue'
import MapAtlas from './components/MapAtlas.vue'
import DamageCalculator from './components/DamageCalculator.vue'
import BuildSimulator from './components/BuildSimulator.vue'
import ProgressionCharts from './components/ProgressionCharts.vue'

export default {
  extends: DefaultTheme,
  enhanceApp({ app }) {
    app.component('WeaponsDb', WeaponsDb)
    app.component('PartsDb', PartsDb)
    app.component('CoresDb', CoresDb)
    app.component('RelicsDb', RelicsDb)
    app.component('EnemiesDb', EnemiesDb)
    app.component('MapAtlas', MapAtlas)
    app.component('DamageCalculator', DamageCalculator)
    app.component('BuildSimulator', BuildSimulator)
    app.component('ProgressionCharts', ProgressionCharts)
  },
} satisfies Theme
