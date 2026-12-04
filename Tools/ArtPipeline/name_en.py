# -*- coding: utf-8 -*-
"""
name_en.py —— 中文资产名 -> 英文画面描述

【为什么单独放一个文件】
  这份词典是整个管线里你最可能反复改的东西（改说法、改细节、换风格）。
  放在单独文件里，`build_manifest.py --force` 重跑时不会把它覆盖掉。

【怎么写】
  左边是 .asset 里的 displayName（必须完全一致，包括标点），
  右边是一句英文画面描述，不要写风格词（风格由 art_bible 统一管），
  不要写 "masterpiece, best quality" 这类废话，只要"画什么"。

  查不到的条目会退回默认模板，并在 CSV 里标成中文——补进来即可。
"""

NAME_EN = {
    # ── 武器 ──────────────────────────────────────────────
    "超重书包": "a heavy student school backpack",
    "粉笔弹幕": "colorful crayons",
    "点名粉笔头": "a piece of crayon",
    "钢笔直刺": "a fountain pen with a sharp nib",
    "也西湖墨渍": "an ink splash",

    # ── 敌人 ──────────────────────────────────────────────
    "迟到同学": "a panicked student running late, messy hair, clutching textbooks, sweat drops",
    "扔粉笔的": "a grinning student throwing a chalk stick, arm raised, chalk dust",
    "抄作业的": "a sneaky student hunched over a notebook copying homework, shifty eyes",
    "小抄分身": "a tiny paper cheat-sheet creature with little legs, duplicated copies",
    "护崽家长": "an overprotective angry parent with arms spread wide, blocking",
    "幽灵学长": "a translucent floating ghost senior student, pale blue glow",
    "查课老师": "a stern teacher with clipboard and whistle, sharp glare",
    "拖堂讲师": "a lecturer wrapped in clock hands and chalk, stretching time",
    "教务主任": "an intimidating academic dean in a suit, glasses, holding documents",
    "期末考卷": "a giant living exam paper monster with ink tentacles and a red stamp eye",

    # ── 天赋核心 ──────────────────────────────────────────
    "零信任核心": "a frost-blue zero-trust shield emblem, ice crystals around network nodes",
    "放热反应核心": "a glowing exothermic reaction flask emblem, fire and bubbles",
    "病理扩散核心": "a toxic green pathogen spread emblem, cells and spores",
    "电离链式核心": "an electric chain-ionization emblem, lightning arcs around atoms",

    # ── 天赋节点 · 冰（网安）──────────────────────────────
    "探测校准": "a scanning radar reticle with frost",
    "迟滞延长": "an hourglass wrapped in frost",
    "标记增殖": "spreading frost markers multiplying",
    "冻结广播": "a broadcast signal wave freezing outward",
    "冻结静默": "a frozen padlock with a silenced icon",
    "静默分析": "a magnifying glass over a silent rune",
    "链路注入": "injecting a glowing node into a chain of links",
    "全网脉冲": "a full-network pulse ring with nodes",
    "限速增强": "a speed-limit sign encased in ice",
    "蜜罐部署": "a honeypot trap pot with a glowing lid",
    "周期扫描": "a periodic scan sweep arc",
    "蜜罐标记": "a tagged honeypot with a marker flag",
    "深度分析": "a deep analysis lens over data",
    "迟滞注入": "injecting delay threads into a freeze",
    "沙箱反制": "a sandbox barrier countering back",
    "主动回注": "an active feedback loop arrow",

    # ── 天赋节点 · 火（化材）──────────────────────────────
    "活化调节": "an activation energy dial with flame",
    "反应釜保温": "an insulated reaction flask keeping warm",
    "位点增殖": "multiplying glowing reaction sites",
    "链式传热": "a chain heat-transfer wave",
    "余热利用": "reusing residual heat from embers",
    "催化敏化": "a catalyst crystal sensitizing",
    "中间体再引发": "an intermediate molecule reigniting",
    "亲和注入": "an affinity injection flame",
    "自动引爆": "an auto-detonation trigger switch",
    "爆热增益": "an explosion heat boost burst",
    "火星回填": "sparks backfilling into a flame",
    "余热清算": "residual heat being gathered",
    "反应热增效": "a reaction heat amplifier gauge",
    "燃烧亲和": "a burning affinity glyph",
    "热敏标记": "a heat-sensitive mark glowing",
    "正反馈": "a positive feedback spiral loop",

    # ── 天赋节点 · 毒（生命）──────────────────────────────
    "感染校准": "an infection calibration reticle",
    "病程延长": "an extended disease timeline",
    "负荷累积": "an accumulating burden stack",
    "病灶扩散": "a spreading lesion with tendrils",
    "死亡扩散": "death spores spreading from a husk",
    "半径扩容": "an expanding radius ring",
    "免疫抑制": "a suppressed immune shield",
    "易感标记": "a vulnerability marker tag",
    "细胞壁弱化": "a cracking weakening cell wall",
    "耐药削弱": "resistance armor cracking",
    "病理增幅": "a pathology amplifier flask",
    "多组学标记": "multiple omics marker dots",
    "应激传播": "stress propagation wave",
    "级联扩散": "a cascade spread chain",
    "感染抑制": "infection suppression seal",
    "病理遗传": "pathology inheritance helix",

    # ── 天赋节点 · 电（物理）──────────────────────────────
    "截面校准": "a cross-section calibration reticle",
    "寿命延长": "a longer lifespan field ring",
    "电荷堆积": "accumulated charge orbs",
    "电荷转移": "charge transfer between two orbs",
    "初级增益": "a basic gain amplifier",
    "级联倍增": "a cascade multiplier chain",
    "场扩容": "an expanded electric field",
    "共振增益": "a resonance gain tuning fork",
    "感应充能": "inductive charging coil",
    "余能回收": "energy recovery loop",
    "链式感应": "chain induction links",
    "阈值降低": "a lowered threshold gate",
    "能量增益": "an energy boost battery",
    "多束发射": "multiple lightning beams",
    "冲击中断": "an interrupt shock starburst",
    "靶向激发": "targeted excitation crosshair",

    # ── 部件 ──────────────────────────────────────────────
    "穿甲笔尖": "an armor-piercing pen nib",
    "报销单": "a reimbursement receipt form",
    "兼职账本": "a part-time job ledger book",
    "大物砝码": "a brass physics lab weight",
    "轻量化外壳": "a lightweight weapon casing shell",
    "双持钢笔": "two fountain pens side by side",
    "加长粉笔盒": "an elongated chalk box",
    "黑板擦喷口": "a blackboard eraser with a nozzle",
    "散弹改装": "a shotgun spread conversion kit",
    "瓶起子": "a bottle opener",
    "速干配方": "a quick-dry ink formula bottle",
    "松动的螺丝": "a loose screw",
    "削笔刀": "a pencil sharpener",
    "生锈的弹簧": "a rusty coiled spring",
    "跳线帽": "a jumper cap",
    "加长笔杆": "a lengthened pen barrel",
    "加重笔帽": "a weighted pen cap",
    "后坐力弹簧": "a recoil spring",
    "光学瞄准镜": "an optical scope",
    "截短笔杆": "a shortened pen barrel",
    "双头墨水瓶": "a double-headed ink bottle",
    "慢干墨水": "a slow-dry ink bottle",
    "手抖机芯": "a shaky clockwork mechanism",

    # ── 敌人技能 ──────────────────────────────────────────
    "Enemy_skill_1": "a glowing enemy projectile orb skill",
    "Enemy_skill_1_boss": "a large boss projectile orb skill",
    "Enemy_skill_2": "a summoning circle skill",
    "Enemy_skill_3": "a dash charge skill",
    "Enemy_skill_4": "a poison pool skill",
    "Enemy_skill_5": "a summon minion skill",
    "Enemy_skill_6": "a ground spike skill",
    "Enemy_skill_7": "a cone slash skill",

    # ── 商店道具 ──────────────────────────────────────────
    "竞赛辅导书": "a competition tutoring textbook",
    "偏科的学霸": "a lopsided honor student badge",
    "命题押题卷": "a predicted exam paper sheet",
    "校医院体检单": "a campus clinic checkup form",
    "防撞护具": "protective pads and a helmet",
    "勤工俭学证": "a work-study certificate card",
    "电动车钥匙": "an electric scooter key",
    "全科补习卡": "a tutoring membership card",
    "熬夜速成法": "an all-night cramming guide book",
    "未命名道具": "a mystery item with a question mark",
    "补习班传单": "a tutoring class flyer",
    "保温杯": "a thermos flask",
    "错题本": "a mistakes notebook",
    "厚校服": "a thick school uniform jacket",
    "跑鞋": "a pair of running shoes",
    "粉笔灰": "a puff of chalk dust",
    "幸运笔": "a lucky pen with sparkles",
    "元素挂饰": "an elemental charm pendant",
    "抄作业的小抄": "a crumpled cheat sheet",
    "四叶草": "a four-leaf clover",
    "暗号橡皮": "an eraser with secret code marks",
    "厚重的书包": "a heavy bulky student backpack",
    "重粉笔": "a heavy thick chalk stick",
    "钢笔穿刺": "a piercing fountain pen",
    "墨水泼地": "ink splashing onto the ground",
}
