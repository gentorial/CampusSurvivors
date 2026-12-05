// CampusSurvivors UI 原型数据（全部提取自 Assets/Scripts/Data/DefaultContent.cs、RelicPanel.cs 与 Maps/*.json）
// 路径相对于 Docs/Design/ui_prototype.html -> ../../Assets/Resources/...

window.CAMPUS_DATA = {
  artRoot: "../../Assets/Resources/",

  // ── 稀有度配色（严格对齐 Assets/Scripts/UI/UICardStyle.cs）──
  tiers: {
    Normal: {
      label: "普通",
      edge: "#8c94a8",
      bg: "#1f2430",
      text: "#edf5ff",
      face: "Art/UI/Cards/face_normal.png"
    },
    Rare: {
      label: "稀有",
      edge: "#73f299",
      bg: "#183825",
      text: "#ccffdb",
      face: "Art/UI/Cards/face_rare.png"
    },
    Epic: {
      label: "史诗",
      edge: "#bd85ff",
      bg: "#311c4a",
      text: "#e8dbff",
      face: "Art/UI/Cards/face_epic.png"
    },
    Legendary: {
      label: "传说",
      edge: "#ffcc59",
      bg: "#47300e",
      text: "#ffedb8",
      face: "Art/UI/Cards/face_legendary.png"
    },
    Core: {
      label: "核心",
      edge: "#b3dbff",
      bg: "#182233",
      text: "#e0f2ff",
      face: "Art/UI/Cards/face_frost.png"
    }
  },

  weaponTypeLabels: {
    Melee: "挥砍",
    Barrage: "弹幕",
    Pierce: "穿刺",
    Ground: "地面",
    C4: "爆破",
    Boomerang: "回旋",
    Orbit: "环绕"
  },

  // ── 14 把武器（DefaultContent.CreateWeapons）──
  weapons: [
    {
      id: "A_01", name: "超重书包", type: "Melee", tier: "Normal",
      dmg: 1.2, cd: 1.0, range: "2.5m · 120°", count: 1, pierce: "无限",
      kb: "30% (1.5m)", armorBreak: "20% (-2防)", trigger: "1.0x",
      hint: "近战扇形攻击，可击退",
      detail: "开局默认主武器。大扇角瞬发横扫，自带可观击退与破甲，配合近战配件可大幅扩张挥砍覆盖面。",
      icon: "Art/Weapons/A_01.png"
    },
    {
      id: "A_02", name: "新华词典", type: "Melee", tier: "Rare",
      dmg: 2.5, cd: 1.2, range: "2.5m · 120°", count: 1, pierce: "无限",
      kb: "35% (1.5m)", armorBreak: "20% (-3防)", trigger: "1.0x",
      hint: "近战攻击，穿透多个目标",
      detail: "沉重一击的重型挥砍，2.5 倍高额倍率配合高破甲与击退，清理厚血前排非常扎实。",
      icon: "Art/Weapons/A_02.png"
    },
    {
      id: "A_03", name: "物理学圣剑", type: "Melee", tier: "Rare",
      dmg: 1.0, cd: 0.5, range: "1.0m · 120°", count: 1, pierce: "无限",
      kb: "30% (0.75m)", armorBreak: "35% (-1防)", trigger: "1.0x",
      hint: "高频快速小挥砍",
      detail: "基础冷却仅 0.5 秒的高频近战撬棍，极易快速叠满冰/火/毒/电元素状态层数。",
      icon: "Art/Weapons/A_03.png"
    },
    {
      id: "B_01", name: "粉笔弹幕", type: "Barrage", tier: "Normal",
      dmg: 0.4, cd: 1.2, range: "10m · 60°", count: 5, pierce: "0",
      kb: "20% (0.4m)", armorBreak: "10% (-1防)", trigger: "0.6x",
      hint: "扇形发射多颗子弹",
      detail: "一次发射 5 枚扇形粉笔弹。搭配「加长粉笔盒（穿透+2）」或「黑板擦喷口（子弹+3）」可质变为清屏弹幕。",
      icon: "Art/Weapons/B_01.png"
    },
    {
      id: "B_03", name: "点名粉笔头", type: "Barrage", tier: "Epic",
      dmg: 2.5, cd: 1.5, range: "30m · 单发", count: 1, pierce: "1",
      kb: "60% (0.5m)", armorBreak: "50% (-3防)", trigger: "1.0x",
      hint: "超远高速重型单发",
      detail: "30 米超远射程、25 m/s 高速狙击粉笔头，附带 60% 击退与 50% 强力破甲，精准点杀精英与 BOSS。",
      icon: "Art/Weapons/B_03.png"
    },
    {
      id: "B_04", name: "某科学的超计算机", type: "Barrage", tier: "Legendary",
      dmg: 1.0, cd: 0.2, range: "15m · 60°", count: 1, pierce: "0",
      kb: "0%", armorBreak: "0%", trigger: "1.0x",
      hint: "随机符号子弹，伤害不同",
      detail: "0.2 秒极速连发数字与编程符号弹！每种符号有固定伤害倍率：数字 0~9 依次 0.6×~2.8×，符号最低 / (0.25×)，最高 @ (5.5×) 与 ! (6.0×)。",
      icon: "Art/Weapons/B_04.png"
    },
    {
      id: "C_01", name: "钢笔直刺", type: "Pierce", tier: "Rare",
      dmg: 1.7, cd: 1.2, range: "4.0m · 直线", count: 1, pierce: "无限",
      kb: "40% (1.5m)", armorBreak: "20% (-2防)", trigger: "1.0x",
      hint: "直线穿刺，无限穿透",
      detail: "高速直线穿透整排怪群，完美契合穿透系专属配件「穿甲笔尖」与传说配件「欧米伽（0.15s 乱射）」。",
      icon: "Art/Weapons/C_01.png"
    },
    {
      id: "C_02", name: "激光翻页笔", type: "Pierce", tier: "Rare",
      dmg: 2.7, cd: 1.2, range: "5.0m · 直线", count: 1, pierce: "无限",
      kb: "40% (1.5m)", armorBreak: "20% (-2防)", trigger: "1.0x",
      hint: "直线激光，高倍率穿透",
      detail: "射程更长、倍率高达 2.7× 的激光穿透光束，穿怪效率极高，与穿透配件和「哈基米」多段加成配合凶猛。",
      icon: "Art/Weapons/C_02.png"
    },
    {
      id: "D_01", name: "也西湖墨渍", type: "Ground", tier: "Rare",
      dmg: 0.7, cd: 2.0, range: "1.25m · 3块", count: 3, pierce: "无限",
      kb: "0%", armorBreak: "10% (-1防)", trigger: "0.4x",
      hint: "地面留下持续伤害区域",
      detail: "生成 3 片持续 2 秒的墨渍区域，每 0.5 秒造成一次范围伤害。可配「慢干墨水」「速干配方」「报销单」走阵地流。",
      icon: "Art/Weapons/D_01.png"
    },
    {
      id: "C4_01", name: "民用C4", type: "C4", tier: "Rare",
      dmg: 2.6, cd: 5.0, range: "4.5m 爆炸", count: 1, pierce: "范围",
      kb: "60% (2.5m)", armorBreak: "20% (-2防)", trigger: "1.0x",
      hint: "投掷后延迟爆炸",
      detail: "向敌人脚下投掷充电宝炸弹，倒计时 3 秒后大范围爆破，附带 2.5 米强力击飞与高额倍率伤害。",
      icon: "Art/Weapons/C4_01.png"
    },
    {
      id: "F_01", name: "绿色圆圈", type: "Boomerang", tier: "Epic",
      dmg: 1.6, cd: 2.6, range: "6.5m 折返", count: 1, pierce: "无限",
      kb: "25% (1.2m)", armorBreak: "10% (-1防)", trigger: "1.0x",
      hint: "飞出折返，往返双段穿透",
      detail: "沿路径飞出 6.5 米后自动回旋折返，往返两段均可命中路径上全部敌人，兼具拉扯与清群能力。",
      icon: "Art/Weapons/F_01.png"
    },
    {
      id: "G_01", name: "院士发射器", type: "Barrage", tier: "Legendary",
      dmg: 5.25, cd: 3.0, range: "12.5m 爆裂", count: 1, pierce: "0",
      kb: "60% (2.4m)", armorBreak: "50% (-4防)", trigger: "1.0x",
      hint: "高倍率重型爆炸伤害",
      detail: "传说级重炮！单发 5.25× 毁灭倍率并引发范围爆破，50% 触发 -4 破甲与 2.4m 击退，对 BOSS 杀伤极强。",
      icon: "Art/Weapons/G_01.png"
    },
    {
      id: "E_01", name: "旋转无人机", type: "Orbit", tier: "Normal",
      dmg: 0.5, cd: 0, range: "3.0m 公转", count: 1, pierce: "无限",
      kb: "40% (0.5m)", armorBreak: "20% (-1防)", trigger: "0.4x",
      hint: "环绕伤害，持续护身",
      detail: "以 300°/s 绕玩家高速公转，每 0.5 秒接触伤害一次，贴脸防身与补元素层数非常省心。",
      icon: "Art/Weapons/E_01.png"
    },
    {
      id: "E_02", name: "旋转蜗壳", type: "Orbit", tier: "Rare",
      dmg: 1.6, cd: 0, range: "2.4m 公转", count: 1, pierce: "无限",
      kb: "0%", armorBreak: "20% (-3防)", trigger: "0.4x",
      hint: "环绕伤害并格挡敌人子弹",
      detail: "校徽化作环绕护盾，逆时针公转造成 1.6× 接触伤害并直接摧毁触碰到的敌方弹幕！面对弹幕 BOSS 极有奇效。",
      icon: "Art/Weapons/ustc_logo.png"
    }
  ],

  // ── 23 个武器配件（DefaultContent.CreateWeaponParts）──
  parts: [
    { id: "parts_C_0_001", name: "松动的螺丝", rarity: "Normal", fit: "通用", fitKey: "Any", desc: "冷却 −10%", icon: "Art/Parts/parts_C_0_001.png" },
    { id: "parts_C_0_002", name: "削笔刀", rarity: "Normal", fit: "通用", fitKey: "Any", desc: "伤害倍率 +10%", icon: "Art/Parts/parts_C_0_002.png" },
    { id: "parts_C_0_006", name: "生锈的弹簧", rarity: "Normal", fit: "通用", fitKey: "Any", desc: "冷却 +10%，伤害倍率 +20%", icon: "Art/Parts/parts_C_0_006.png" },
    { id: "parts_C_0_022", name: "跳线帽", rarity: "Normal", fit: "通用", fitKey: "Any", desc: "武器核心触发率 +5%", icon: "Art/Parts/parts_C_0_022.png" },
    { id: "parts_B_0_013", name: "兼职账本", rarity: "Rare", fit: "通用", fitKey: "Any", desc: "击杀敌人额外获得 +20% 经验，伤害倍率 −15%", icon: "Art/Parts/parts_B_0_013.png" },
    { id: "parts_B_0_020", name: "大物砝码", rarity: "Rare", fit: "通用", fitKey: "Any", desc: "伤害倍率 +30%", icon: "Art/Parts/parts_B_0_020.png" },
    { id: "parts_B_0_021", name: "轻量化外壳", rarity: "Rare", fit: "通用", fitKey: "Any", desc: "冷却 −25%", icon: "Art/Parts/parts_B_0_021.png" },
    { id: "parts_B_C_023", name: "瓶起子", rarity: "Rare", fit: "通用", fitKey: "Any", desc: "破甲概率 +15%", icon: "Art/Parts/parts_B_C_023.png" },

    { id: "parts_C_A_010", name: "加长笔杆", rarity: "Normal", fit: "挥砍专属", fitKey: "Melee", desc: "冷却 +20%，范围 +30%", icon: "Art/Parts/parts_C_A_010.png" },
    { id: "parts_C_A_011", name: "加重笔帽", rarity: "Normal", fit: "挥砍专属", fitKey: "Melee", desc: "击退概率 +20%", icon: "Art/Parts/parts_C_A_011.png" },
    { id: "parts_B_A_012", name: "双持钢笔", rarity: "Rare", fit: "挥砍专属", fitKey: "Melee", desc: "一次挥砍攻击两次（间隔 0.12s）", icon: "Art/Parts/parts_B_A_012.png" },

    { id: "parts_C_B_004", name: "后坐力弹簧", rarity: "Normal", fit: "弹幕专属", fitKey: "Barrage", desc: "攻击时额外向反方向发射一颗子弹", icon: "Art/Parts/parts_C_B_004.png" },
    { id: "parts_B_B_003", name: "加长粉笔盒", rarity: "Rare", fit: "弹幕专属", fitKey: "Barrage", desc: "穿透 +2", icon: "Art/Parts/parts_B_B_003.png" },
    { id: "parts_B_B_005", name: "黑板擦喷口", rarity: "Rare", fit: "弹幕专属", fitKey: "Barrage", desc: "伤害倍率 −15%，散射 +20°，子弹数 +3", icon: "Art/Parts/parts_B_B_005.png" },

    { id: "parts_C_C_015", name: "光学瞄准镜", rarity: "Normal", fit: "穿刺专属", fitKey: "Pierce", desc: "攻击距离 +25%，冷却 +10%", icon: "Art/Parts/parts_C_C_015.png" },
    { id: "parts_C_C_019", name: "截短笔杆", rarity: "Normal", fit: "穿刺专属", fitKey: "Pierce", desc: "伤害倍率 +25%，攻击距离 −20%", icon: "Art/Parts/parts_C_C_019.png" },
    { id: "parts_B_C_017", name: "散弹改装", rarity: "Rare", fit: "穿刺专属", fitKey: "Pierce", desc: "伤害倍率 −50%，散射 +40°，数量 +2", icon: "Art/Parts/parts_B_C_017.png" },
    { id: "parts_A_C_016", name: "穿甲笔尖", rarity: "Epic", fit: "穿刺专属", fitKey: "Pierce", desc: "攻击距离 +20%；单次命中 ≥3 个敌人时，2 秒内伤害倍率 +70%", icon: "Art/Parts/parts_A_C_016.png" },
    { id: "parts_S_C_018", name: "欧米伽", rarity: "Legendary", fit: "穿刺专属", fitKey: "Pierce", desc: "攻击方向变为随机，冷却固定变为 0.15s", icon: "Art/Parts/parts_S_C_018.png" },

    { id: "parts_C_D_007", name: "双头墨水瓶", rarity: "Normal", fit: "地面专属", fitKey: "Ground", desc: "地面区域数量 +1", icon: "Art/Parts/parts_C_D_007.png" },
    { id: "parts_C_D_008", name: "慢干墨水", rarity: "Normal", fit: "地面专属", fitKey: "Ground", desc: "持续时间 +50%", icon: "Art/Parts/parts_C_D_008.png" },
    { id: "parts_B_D_009", name: "速干配方", rarity: "Rare", fit: "地面专属", fitKey: "Ground", desc: "伤害间隔 −20%，持续时间 +20%", icon: "Art/Parts/parts_B_D_009.png" },
    { id: "parts_A_D_014", name: "报销单", rarity: "Epic", fit: "地面专属", fitKey: "Ground", desc: "敌人每次受到该武器物理伤害获得 1 经验，持续 +20%，范围 +10%", icon: "Art/Parts/parts_A_D_014.png" }
  ],

  // ── 4 大元素核心（DefaultContent 天赋树，每节点经 CollapseRanksToTwo 压为 2 档）──
  cores: [
    {
      id: "frost",
      faculty: "网安",
      name: "零信任核心",
      short: "冰",
      color: "#8fd0ff",
      bg: "#10283d",
      face: "Art/UI/Cards/face_frost.png",
      icon: "Art/Cores/core_info.png",
      role: "控制隔离 · 冻结沉默 · 碎冰反制",
      rootStats: "冰附加 25% · 20% 触发寒冷（减速 20%，持续 3s，上限 4 层）· 叠满冻结 1.2s · 内置 CD 0.3s",
      branches: [
        {
          name: "协议铺设", tag: "基础施加 · 叠层加速",
          nodes: [
            { id: "frost_1_1", name: "探测校准", tier: "Ⅰ", desc: "武器命中时附加寒冷的概率提升", ranks: ["1级 +5%", "满级 +15%"] },
            { id: "frost_1_3", name: "标记增殖", tier: "Ⅱ", desc: "施加寒冷时有概率额外叠一层", ranks: ["1级 +10%", "满级 +30%"] }
          ]
        },
        {
          name: "静默封锁", tag: "沉默控制 · 冰伤加成",
          nodes: [
            { id: "frost_2_1", name: "冻结静默", tier: "Ⅰ", desc: "冻结时附加沉默，敌人无法使用技能", ranks: ["1级 0.5s", "满级 1.5s"] },
            { id: "frost_2_3", name: "链路注入", tier: "Ⅱ", desc: "对沉默目标的冰元素附加比例提升", ranks: ["1级 +8%", "满级 +24%"] }
          ]
        },
        {
          name: "蜜罐减速", tag: "强力缓速 · 周期光环",
          nodes: [
            { id: "frost_3_1", name: "限速增强", tier: "Ⅰ", desc: "寒冷减速效果提升", ranks: ["1级 +5%", "满级 +15%"] },
            { id: "frost_3_3", name: "周期扫描", tier: "Ⅱ", desc: "周期性对周围敌人施加减速脉冲", ranks: ["1级 8s / 3.0m", "满级 5s / 4.0m"] }
          ]
        },
        {
          name: "破冰反制", tag: "冻结增伤 · 百分比冰爆",
          nodes: [
            { id: "frost_4_1", name: "深度分析", tier: "Ⅰ", desc: "对冻结目标造成额外伤害", ranks: ["1级 +10%", "满级 +30%"] },
            { id: "frost_4_3", name: "沙箱反制", tier: "Ⅱ", desc: "冻结结束时，按目标最大生命造成冰伤爆裂", ranks: ["1级 30%生命", "满级 35%+20%"] }
          ]
        }
      ]
    },
    {
      id: "fire",
      faculty: "化材",
      name: "放热反应核心",
      short: "火",
      color: "#ff9457",
      bg: "#3b1c10",
      face: "Art/UI/Cards/face_fire.png",
      icon: "Art/Cores/core_chem.png",
      role: "爆发引爆 · 余烬闭环 · 热敏易伤",
      rootStats: "火附加 30% · 20% 触发燃烧（每层 2/s，3s，上限 3 层，易伤 +5%）· 熄灭转余烬（每层 1/s）",
      branches: [
        {
          name: "持续放热", tag: "高频点燃 · 叠层加速",
          nodes: [
            { id: "fire_1_1", name: "活化调节", tier: "Ⅰ", desc: "武器命中时点燃的概率提升", ranks: ["1级 +5%", "满级 +15%"] },
            { id: "fire_1_3", name: "位点增殖", tier: "Ⅱ", desc: "点燃时有概率额外叠一层", ranks: ["1级 +10%", "满级 +30%"] }
          ]
        },
        {
          name: "余烬催化", tag: "余烬增伤 · 消耗重燃",
          nodes: [
            { id: "fire_2_1", name: "余热利用", tier: "Ⅰ", desc: "每层余烬的每秒伤害提升", ranks: ["1级 +0.5/s", "满级 +1.5/s"] },
            { id: "fire_2_3", name: "中间体再引发", tier: "Ⅱ", desc: "火伤命中带余烬目标时概率消耗余烬重新点燃", ranks: ["1级 30%", "满级 50%"] }
          ]
        },
        {
          name: "链式爆燃", tag: "叠满引爆 · 火星回填",
          nodes: [
            { id: "fire_3_1", name: "自动引爆", tier: "Ⅰ", desc: "燃烧叠满时自动引爆并消耗全部层数", ranks: ["1级 50%倍率", "满级 100%倍率"] },
            { id: "fire_3_3", name: "火星回填", tier: "Ⅱ", desc: "爆炸时对周围敌人施加燃烧层数", ranks: ["1级 1 层", "满级 3 层"] }
          ]
        },
        {
          name: "热敏增伤", tag: "灼烧提伤 · 易伤叠加",
          nodes: [
            { id: "fire_4_1", name: "反应热增效", tier: "Ⅰ", desc: "燃烧与余烬持续伤害提升", ranks: ["1级 +10%", "满级 +30%"] },
            { id: "fire_4_3", name: "热敏标记", tier: "Ⅱ", desc: "燃烧附带的易伤比例进一步提升", ranks: ["1级 +3%", "满级 +9%"] }
          ]
        }
      ]
    },
    {
      id: "poison",
      faculty: "生命",
      name: "病理扩散核心",
      short: "毒",
      color: "#8ce868",
      bg: "#163318",
      face: "Art/UI/Cards/face_poison.png",
      icon: "Art/Cores/core_life.png",
      role: "瘟疫蔓延 · 破防削弱 · 级联传染",
      rootStats: "毒附加 25% · 15% 触发中毒（每层 1.5/s，4s，上限 5 层）· 中毒死亡把剩余层数一半传播至 1.5m",
      branches: [
        {
          name: "病程累积", tag: "感染施加 · 叠层加速",
          nodes: [
            { id: "poison_1_1", name: "感染校准", tier: "Ⅰ", desc: "武器命中时施加中毒的概率提升", ranks: ["1级 +5%", "满级 +15%"] },
            { id: "poison_1_3", name: "负荷累积", tier: "Ⅱ", desc: "施加中毒时有概率额外叠一层", ranks: ["1级 +10%", "满级 +30%"] }
          ]
        },
        {
          name: "凋亡扩散", tag: "死亡传染 · 降低抗性",
          nodes: [
            { id: "poison_2_1", name: "死亡扩散", tier: "Ⅰ", desc: "中毒敌人死亡时向周围传播剩余层数半径扩大", ranks: ["1级 2.0m", "满级 3.0m"] },
            { id: "poison_2_3", name: "免疫抑制", tier: "Ⅱ", desc: "传播中毒时降低目标的元素抗性", ranks: ["1级 −5%", "满级 −15%"] }
          ]
        },
        {
          name: "抑制破防", tag: "削弱防御 · 状态增伤",
          nodes: [
            { id: "poison_3_1", name: "细胞壁弱化", tier: "Ⅰ", desc: "中毒目标的防御力降低", ranks: ["1级 −1 防", "满级 −3 防"] },
            { id: "poison_3_3", name: "病理增幅", tier: "Ⅱ", desc: "中毒目标受到的所有状态伤害提升", ranks: ["1级 +3%", "满级 +9%"] }
          ]
        },
        {
          name: "级联传染", tag: "受跳再传 · 减益遗留",
          nodes: [
            { id: "poison_4_1", name: "应激传播", tier: "Ⅰ", desc: "中毒目标受到状态伤害时概率再次向外传播", ranks: ["1级 30%", "满级 50%"] },
            { id: "poison_4_3", name: "感染抑制", tier: "Ⅱ", desc: "被传播中毒的敌人获得额外减益强度", ranks: ["1级 1 层", "满级 3 层"] }
          ]
        }
      ]
    },
    {
      id: "electric",
      faculty: "物理",
      name: "电离链式核心",
      short: "雷",
      color: "#ffe866",
      bg: "#362e0e",
      face: "Art/UI/Cards/face_electric.png",
      icon: "Art/Cores/core_physics.png",
      role: "无DOT标记 · 链式电离 · 充能电球",
      rootStats: "雷附加 28% · 20% 触发感电（无持续伤害，3s 上限 4 层）· 雷伤命中感电触发连锁跳电 · 满 7 充能发射 3 跳弹射电球",
      branches: [
        {
          name: "电荷积累", tag: "铺设标记 · 叠层加速",
          nodes: [
            { id: "electric_1_1", name: "截面校准", tier: "Ⅰ", desc: "武器命中时施加感电的概率提升", ranks: ["1级 +5%", "满级 +15%"] },
            { id: "electric_1_3", name: "电荷堆积", tier: "Ⅱ", desc: "施加感电时有概率额外叠一层", ranks: ["1级 +10%", "满级 +30%"] }
          ]
        },
        {
          name: "链式电离", tag: "电弧伤害 · 跳跃半径",
          nodes: [
            { id: "electric_2_1", name: "初级增益", tier: "Ⅰ", desc: "链式电离的初始伤害比例提升", ranks: ["1级 +10%", "满级 +30%"] },
            { id: "electric_2_3", name: "场扩容", tier: "Ⅱ", desc: "连锁电弧的跳跃搜索半径增大", ranks: ["1级 2.0m", "满级 3.0m"] }
          ]
        },
        {
          name: "充能回收", tag: "击杀充能 · 连锁充能",
          nodes: [
            { id: "electric_3_1", name: "感应充能", tier: "Ⅰ", desc: "击杀感电敌人时概率额外获得 1 点电球充能", ranks: ["1级 20%", "满级 40%"] },
            { id: "electric_3_3", name: "链式感应", tier: "Ⅱ", desc: "连锁命中感电目标时概率获得 1 点充能", ranks: ["1级 10%", "满级 30%"] }
          ]
        },
        {
          name: "弹射压制", tag: "电球增伤 · 延长打断",
          nodes: [
            { id: "electric_4_1", name: "能量增益", tier: "Ⅰ", desc: "弹射电球的初始伤害比例提升", ranks: ["1级 +15%", "满级 +35%"] },
            { id: "electric_4_3", name: "冲击中断", tier: "Ⅱ", desc: "电球对普通与精英敌人的打断时间延长", ranks: ["1级 +0.10s", "满级 +0.20s"] }
          ]
        }
      ]
    }
  ],

  // ── 9 件圣遗物（RelicPanel.cs RelicState.All）──
  relics: [
    { id: "r01", name: "导师推荐信", desc: "立即获得 5 次升级奖励机会", tag: "成长爆发", icon: "Art/Relics/relic_01.png" },
    { id: "r02", name: "实验白大褂", desc: "防御力 +30，元素增伤 +25%", tag: "攻防一体", icon: "Art/Relics/relic_02.png" },
    { id: "r03", name: "早八闹钟", desc: "所有武器冷却 −40%，移动速度 +25%", tag: "极速运转", icon: "Art/Relics/relic_03.png" },
    { id: "r04", name: "蜗壳校园卡", desc: "元素附加率 +40%，元素增伤 +25%", tag: "元素专精", icon: "Art/Relics/relic_04.png" },
    { id: "r05", name: "哈基米", desc: "近战/贯穿攻击段数 +1，环绕伤害 +75%", tag: "多段连击", icon: "Art/Relics/relic_05.png" },
    { id: "r06", name: "学长的焚决", desc: "刷怪间隔 ×0.75，每击杀回 1 血，攻击力 +80%", tag: "以战养战", icon: "Art/Relics/relic_06.png" },
    { id: "r07", name: "肥宅快乐水", desc: "最大生命 +50 并回满；血量 >50% 时冷却 −30%、武器伤害 +20%", tag: "高血强攻", icon: "Art/Relics/relic_07.png" },
    { id: "r08", name: "实验安全手册", desc: "元素增伤 +50%，元素附加 +30%", tag: "元素峰值", icon: "Art/Relics/relic_08.png" },
    { id: "r09", name: "AI 助手", desc: "暴击率 +40%，暴击伤害 +30%", tag: "暴击核心", icon: "Art/Relics/relic_09.png" }
  ],

  // ── 5 张地图与 30 种敌人/BOSS（DefaultContent + MapMechanics + 各 BossAttachment）──
  maps: [
    {
      id: "sakura_avenue",
      name: "樱花大道",
      tier: "难度 Ⅰ · 入门",
      bg: "Art/Maps/sakura_avenue.png",
      portals: "通往：水上报告厅 / 郭沫若广场",
      mechanic: "电瓶车沿大道上下穿行（撞飞敌我）；从樱花树下经过会掉落回血 5% 的花瓣。",
      bossTrigger: "提前召 BOSS：穿过全部 8 棵樱花树 → 「岁月如流，转眼到了期中」",
      enemies: [
        { id: "Enemy_A_A_001", name: "数学分析", rank: "Normal", hp: 132, def: 9, spd: "2.3m/s", res: "物抗 20% · 抗击退 30%", skill: "纯近战追击，扎实的前排肉盾。", icon: "Art/Enemies/Enemy_A_A_001.png" },
        { id: "Enemy_A_A_002", name: "线性代数", rank: "Normal", hp: 96, def: 5, spd: "3.0m/s", res: "物抗 10%", skill: "三连散射弹幕（60° 扇形），注意走位躲避。", icon: "Art/Enemies/Enemy_A_A_002.png" },
        { id: "Enemy_A_A_003", name: "大学物理", rank: "Normal", hp: 54, def: 0, spd: "3.3m/s", res: "无抗性", skill: "远程发射高伤重型慢弹（射程 8m）。", icon: "Art/Enemies/Enemy_A_A_003.png" },
        { id: "Enemy_A_A_004", name: "习概", rank: "Normal", hp: 33, def: 0, spd: "5.5m/s", res: "元抗 −20%（怕元素）", skill: "高速贴脸追击，血脆但移速很快。", icon: "Art/Enemies/Enemy_A_A_004.png" },
        { id: "Enemy_A_B_001", name: "普通化学原理", rank: "Elite", hp: 312, def: 7, spd: "2.3m/s", res: "物/元/状态抗 10%", skill: "宽扇形 140° 重型近战挥击，小心贴脸爆发。", icon: "Art/Enemies/Enemy_A_B_001.png" },
        { id: "Enemy_A_BOSS_001", name: "期中考试", rank: "Boss", hp: 2160, def: 11, spd: "站桩", res: "本体无敌 · 击杀小怪扣血", skill: "在场期间刷怪加速（×0.75）；每击杀 1 只小怪 BOSS 掉 1% 血！释放 16 发包围弹幕环，并强化周围小怪移速 +50%、攻频 +25%。", icon: "Art/Enemies/Enemy_A_BOSS_001.png" }
      ]
    },
    {
      id: "water_hall",
      name: "水上报告厅",
      tier: "难度 Ⅱ · 水域",
      bg: "Art/Maps/water_hall.png",
      portals: "通往：樱花大道 / 郭沫若广场 / 食堂",
      mechanic: "大片水域地形（水禽只游水路，飞鸟无视地形）；两座喷泉每 8 秒喷发，清除范围内敌弹并将敌人震浮空 2 秒。",
      bossTrigger: "常规波次推进或水域守卫清理后迎战「鸽王」",
      enemies: [
        { id: "Enemy_B_A_001", name: "白鹭", rank: "Normal", hp: 163, def: 5, spd: "3.0m/s", res: "仅限水域", skill: "在水面巡航并发射重型慢弹。", icon: "Art/Enemies/Enemy_B_A_001.png" },
        { id: "Enemy_B_A_002", name: "湖鸥", rank: "Normal", hp: 188, def: 6, spd: "3.8m/s", res: "飞行单位", skill: "围绕玩家盘旋，间歇发射三连散射。", icon: "Art/Enemies/Enemy_B_A_002.png" },
        { id: "Enemy_B_A_003", name: "麻雀", rank: "Normal", hp: 138, def: 3, spd: "4.8m/s", res: "飞行单位", skill: "高速飞行并点射快速单发子弹。", icon: "Art/Enemies/Enemy_B_A_003.png" },
        { id: "Enemy_B_A_004", name: "黑天鹅", rank: "Normal", hp: 325, def: 6, spd: "3.8m/s", res: "仅限水域", skill: "贴近岸边发动短距离高速冲撞。", icon: "Art/Enemies/Enemy_B_A_004.png" },
        { id: "Enemy_B_B_001", name: "大白鹅", rank: "Elite", hp: 425, def: 14, spd: "2.5m/s", res: "仅限水域 · 物抗 15%", skill: "在玩家脚下释放快速预警地刺。", icon: "Art/Enemies/Enemy_B_B_001.png" },
        { id: "Enemy_B_BOSS_001", name: "鸽王", rank: "Boss", hp: 5040, def: 20, spd: "3.0m/s", res: "抗控 50% · 抗击退 70%", skill: "① 从左右边缘齐射 3 排横穿全屏水弹（可被近战或喷泉清除）；② 三连扩散环形声波；③ 定期召唤麻雀助阵。", icon: "Art/Enemies/Enemy_B_BOSS_001.png" }
      ]
    },
    {
      id: "guo_moruo_plaza",
      name: "郭沫若广场",
      tier: "难度 Ⅱ · 阵地",
      bg: "Art/Maps/guo_moruo_plaza.png",
      portals: "通往：樱花大道 / 水上报告厅 / 操场",
      mechanic: "广场敌群以群体回血、加速、加攻光环见长，拖延越久越难缠，需优先集火辅助单位。",
      bossTrigger: "提前召 BOSS：撞击中央郭沫若雕像 3 次（每次 10s 冷却），雕像本体苏醒参战！",
      enemies: [
        { id: "Enemy_C_A_001", name: "早八广播", rank: "Normal", hp: 351, def: 12, spd: "1.3m/s", res: "物抗 10% · 抗击退 30%", skill: "每 5 秒为周围 4.5m 内友军恢复 8% 生命。", icon: "Art/Enemies/Enemy_C_A_001.png" },
        { id: "Enemy_C_A_002", name: "应援花坛", rank: "Normal", hp: 486, def: 20, spd: "1.1m/s", res: "物抗 25% · 抗击退 55%", skill: "极肉的重装路障，负责帮后排广播吸收火力。", icon: "Art/Enemies/Enemy_C_A_002.png" },
        { id: "Enemy_C_A_003", name: "补光灯柱", rank: "Normal", hp: 284, def: 10, spd: "1.5m/s", res: "物抗 10%", skill: "每 7 秒给 5.5m 友军施加 4 秒群体加速。", icon: "Art/Enemies/Enemy_C_A_003.png" },
        { id: "Enemy_C_A_004", name: "守门石狮", rank: "Normal", hp: 540, def: 22, spd: "1.7m/s", res: "物抗 20% · 抗击退 45%", skill: "高防高碰撞伤害的石狮，避免被其合围。", icon: "Art/Enemies/Enemy_C_A_004.png" },
        { id: "Enemy_C_B_001", name: "校庆铜像", rank: "Elite", hp: 1890, def: 28, spd: "1.1m/s", res: "物抗 20% · 抗击退 60%", skill: "群体激励光环：同时回复周围友军 10% 生命并提升 30% 攻击。", icon: "Art/Enemies/Enemy_C_B_001.png" },
        { id: "Enemy_C_BOSS_001", name: "郭沫若雕像", rank: "Boss", hp: 6240, def: 26, spd: "1.5m/s", res: "免击退 100% · 抗控 90%", skill: "① 120° 支援弹幕（打玩家减速 20%，打友军回血 50%+提速加伤）；② 每掉 25% 血召唤护盾地砖（2/4/6 块），地砖在场时 BOSS 无敌，需亲自踩碎解除！", icon: "Art/Props/statue_guo.png" }
      ]
    },
    {
      id: "canteen",
      name: "食堂",
      tier: "难度 Ⅲ · 室内高压",
      bg: "Art/Maps/canteen.png",
      portals: "通往：水上报告厅 / 操场",
      mechanic: "紧凑的室内食堂战场，摆有 8 张可站立的餐桌区，近战爆发怪密度高，讲究卡桌绕柱与控场。",
      bossTrigger: "提前召 BOSS：踩遍全部 8 张餐桌 → 「BOSS 已被激怒，提前刷出！」",
      enemies: [
        { id: "Enemy_D_A_001", name: "饺子", rank: "Normal", hp: 150, def: 6, spd: "3.0m/s", res: "无特殊抗性", skill: "短距离突然冲撞突进。", icon: "Art/Enemies/Enemy_D_A_001.png" },
        { id: "Enemy_D_A_002", name: "烧卖", rank: "Normal", hp: 90, def: 4, spd: "3.8m/s", res: "身形小巧", skill: "快速贴近发动 140° 宽扇形挥击。", icon: "Art/Enemies/Enemy_D_A_002.png" },
        { id: "Enemy_D_A_003", name: "淮南牛肉汤", rank: "Normal", hp: 170, def: 8, spd: "2.5m/s", res: "抗击退 10%", skill: "近身大角度泼洒斩击，也是阿姨召唤的常客。", icon: "Art/Enemies/Enemy_D_A_003.png" },
        { id: "Enemy_D_A_004", name: "瓦香鸡米饭", rank: "Normal", hp: 240, def: 10, spd: "2.3m/s", res: "高血近战", skill: "厚实的近战重装菜品，扇形重击伤害不俗。", icon: "Art/Enemies/Enemy_D_A_004.png" },
        { id: "Enemy_D_B_001", name: "泔水桶", rank: "Elite", hp: 700, def: 18, spd: "2.0m/s", res: "物抗 20% · 抗击退 40%", skill: "7 米长距离重装冲锋与宽扇形横扫交替释放。", icon: "Art/Enemies/Enemy_D_B_001.png" },
        { id: "Enemy_D_BOSS_001", name: "食堂阿姨", rank: "Boss", hp: 4200, def: 22, spd: "1.6m/s", res: "物抗 20% · 抗击退 70%", skill: "① 三座金色汤勺法阵召唤牛肉汤小怪；② 抛出热汤弹爆炸并留下持续 5 秒的半径 2m 灼热油渍；③ 前方 120° 巨型汤勺斩击。", icon: "Art/Enemies/Enemy_D_BOSS_001.png" }
      ]
    },
    {
      id: "sports_field",
      name: "操场",
      tier: "难度 Ⅲ · 极速竞技",
      bg: "Art/Maps/sports_field.png",
      portals: "通往：郭沫若广场 / 食堂",
      mechanic: "① 持续移动每秒 +5% 独立移速（上限 +50%，停下清零）；② 每 10s 随机体测 15s（1000米加速 / 仰卧起坐Q弹 / 立定跳远瞬移）；③ 左右球门可引诱 BOSS 进球！",
      bossTrigger: "提前召 BOSS：沿跑道环带跑满 3 圈校园跑 → 「完成 3 圈校园跑，检测来袭！」",
      enemies: [
        { id: "Enemy_E_A_001", name: "篮球少年", rank: "Normal", hp: 325, def: 4, spd: "3.9m/s", res: "远程投射", skill: "向玩家精准投掷篮球弹幕（射程 10m）。", icon: "Art/Enemies/Enemy_E_A_001_0.png" },
        { id: "Enemy_E_A_002", name: "帅气大叔", rank: "Normal", hp: 650, def: 20, spd: "2.3m/s", res: "物抗 10% · 抗击退 20%", skill: "超高血防的硬派健身猛男，碰撞伤害极高。", icon: "Art/Enemies/Enemy_E_A_002_0.png" },
        { id: "Enemy_E_A_003", name: "奶龙", rank: "Normal", hp: 425, def: 10, spd: "2.1m/s", res: "抗击退 20%", skill: "发出半径 2.1m 的黄色笑声环形冲击波。", icon: "Art/Enemies/Enemy_E_A_003_0.png" },
        { id: "Enemy_E_A_004", name: "凑企鹅", rank: "Normal", hp: 375, def: 8, spd: "2.6m/s", res: "突进爆发", skill: "极短前摇（0.18s）发动 9 m/s 飞踢突进！", icon: "Art/Enemies/Enemy_E_A_004_0.png" },
        { id: "Enemy_E_B_001", name: "体测裁判", rank: "Elite", hp: 1063, def: 20, spd: "2.4m/s", res: "元/状态/控抗 20% · 抗击退 60%", skill: "高韧性高速突击裁判，防控制能力极强。", icon: "Art/Enemies/Enemy_E_B_001_0.png" },
        { id: "Enemy_E_BOSS_001", name: "狂野足球", rank: "Boss", hp: 5200, def: 24, spd: "5.0m/s", res: "常态减伤 70% · 眩晕易伤 150%", skill: "瞄准预警后 26 m/s 火焰冲撞！撞墙眩晕 3s，引诱冲进球门触发 7 秒超长眩晕（此时输出翻倍！）醒来接 5s 免疫子弹的青蓝旋风。", icon: "Art/Enemies/Enemy_E_BOSS_001.png" }
      ]
    }
  ],

  // ── 背包 3 套测试预设（开局 / 中期 / 毕业满配）──
  backpackPresets: {
    empty: {
      label: "开局空装",
      level: 1,
      mapName: "樱花大道",
      hp: 100, maxHp: 100,
      stats: [
        { label: "攻击力", value: "10", bonus: false },
        { label: "护甲", value: "0", bonus: false },
        { label: "移动速度", value: "5.0 m/s", bonus: false },
        { label: "暴击率", value: "5%", bonus: false },
        { label: "暴击伤害", value: "150%", bonus: false },
        { label: "冷却缩减", value: "0%", bonus: false },
        { label: "元素增伤", value: "+0%", bonus: false },
        { label: "元素附加", value: "+0%", bonus: false }
      ],
      weapons: [
        { id: "A_01", level: 1, parts: [] }
      ],
      cores: [],
      relics: []
    },
    mid: {
      label: "中期构筑",
      level: 11,
      mapName: "郭沫若广场",
      hp: 132, maxHp: 150,
      stats: [
        { label: "攻击力", value: "31", bonus: true },
        { label: "护甲", value: "30", bonus: true },
        { label: "移动速度", value: "6.3 m/s", bonus: true },
        { label: "暴击率", value: "5%", bonus: false },
        { label: "暴击伤害", value: "150%", bonus: false },
        { label: "冷却缩减", value: "−40%", bonus: true },
        { label: "元素增伤", value: "+25%", bonus: true },
        { label: "元素附加", value: "+0%", bonus: false }
      ],
      weapons: [
        { id: "A_01", level: 3, parts: ["parts_B_A_012", "parts_C_A_010", "parts_B_0_020"] },
        { id: "B_01", level: 2, parts: ["parts_B_B_003", "parts_B_B_005"] },
        { id: "E_02", level: 2, parts: ["parts_C_0_002"] }
      ],
      cores: [
        {
          id: "frost",
          nodes: [
            { id: "frost_1_1", rank: 2, max: 2 },
            { id: "frost_2_1", rank: 1, max: 2 },
            { id: "frost_4_1", rank: 2, max: 2 },
            { id: "frost_4_3", rank: 1, max: 2 }
          ]
        },
        {
          id: "fire",
          nodes: [
            { id: "fire_1_1", rank: 1, max: 2 },
            { id: "fire_3_1", rank: 2, max: 2 }
          ]
        }
      ],
      relics: ["r02", "r03"]
    },
    full: {
      label: "毕业满配",
      level: 26,
      mapName: "操场",
      hp: 195, maxHp: 210,
      stats: [
        { label: "攻击力", value: "148", bonus: true },
        { label: "护甲", value: "30", bonus: true },
        { label: "移动速度", value: "6.3 m/s", bonus: true },
        { label: "暴击率", value: "45%", bonus: true },
        { label: "暴击伤害", value: "180%", bonus: true },
        { label: "冷却缩减", value: "−58%", bonus: true },
        { label: "元素增伤", value: "+100%", bonus: true },
        { label: "元素附加", value: "+70%", bonus: true }
      ],
      weapons: [
        { id: "B_04", level: 5, parts: ["parts_B_B_003", "parts_B_B_005", "parts_C_B_004", "parts_B_0_020", "parts_B_0_021"] },
        { id: "C_02", level: 5, parts: ["parts_S_C_018", "parts_A_C_016", "parts_B_C_017", "parts_C_C_015", "parts_B_C_023"] },
        { id: "G_01", level: 4, parts: ["parts_B_0_020", "parts_B_0_021", "parts_C_0_001", "parts_C_0_022", "parts_B_0_013"] },
        { id: "E_02", level: 5, parts: ["parts_B_0_020", "parts_C_0_002", "parts_C_0_006", "parts_C_0_022", "parts_B_C_023"] }
      ],
      cores: [
        {
          id: "frost",
          nodes: [
            { id: "frost_1_1", rank: 2, max: 2 },
            { id: "frost_1_3", rank: 2, max: 2 },
            { id: "frost_2_1", rank: 2, max: 2 },
            { id: "frost_2_3", rank: 2, max: 2 },
            { id: "frost_3_1", rank: 1, max: 2 },
            { id: "frost_4_1", rank: 2, max: 2 },
            { id: "frost_4_3", rank: 2, max: 2 }
          ]
        },
        {
          id: "electric",
          nodes: [
            { id: "electric_1_1", rank: 2, max: 2 },
            { id: "electric_1_3", rank: 2, max: 2 },
            { id: "electric_2_1", rank: 2, max: 2 },
            { id: "electric_2_3", rank: 2, max: 2 },
            { id: "electric_3_1", rank: 2, max: 2 },
            { id: "electric_4_1", rank: 2, max: 2 }
          ]
        },
        {
          id: "fire",
          nodes: [
            { id: "fire_1_1", rank: 2, max: 2 },
            { id: "fire_2_3", rank: 2, max: 2 },
            { id: "fire_3_1", rank: 2, max: 2 },
            { id: "fire_3_3", rank: 2, max: 2 }
          ]
        }
      ],
      relics: ["r01", "r02", "r03", "r04", "r05", "r06", "r07", "r08", "r09"]
    }
  }
};

