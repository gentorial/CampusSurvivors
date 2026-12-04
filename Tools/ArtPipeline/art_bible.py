# -*- coding: utf-8 -*-
r"""
art_bible.py —— 美术圣经（所有提示词的风格部分都在这里）

【为什么集中在这个文件】
  风格一致性 = 少变量。139 条资产如果每条各自写风格词，
  出来必然是 139 个画风。这里改一处，全部资产跟着变。

【模型选型（重要）】
  Animagine XL 4.0：CreativeML Open RAIL++-M 许可，允许商用 ——
  游戏素材要发布/售卖的话这一点是硬门槛。
  对比：NoobAI-XL 画得更好，但 fair-ai-public-license 禁止商用，别用。
  Illustrious 系生态最大（LoRA 多），但许可要看具体文件。

【二次元模型的两个坑，踩过才知道】
  1. 这类是 booru-tag 模型，**必须**带 masterpiece / best quality，
     不带它就直接给你训练集里最烂的那 50%。
  2. 画物品必须加 `no humans`，否则模型会拼命给你塞个人进去。
"""

# ── 模型 ──────────────────────────────────────────────────────
CHECKPOINT = "animagine-xl-4.0.safetensors"

# 采样模式："auto" = 让 checkpoint 自己声明（推荐）
# 换 v-pred 模型时才需要显式设 "v_prediction"
SAMPLING = "auto"

# ── 采样参数（Animagine 官方推荐：Euler a / 28 步 / CFG 5） ──
STEPS = 28
CFG = 5.0
SAMPLER = "euler_ancestral"
SCHEDULER = "normal"

# ── 质量标签（booru 模型的生命线，别删） ──────────────────────
QUALITY = "masterpiece, best quality"

# ── 负面词（Animagine 官方负面 + 游戏素材额外要求）──────────
NEGATIVE_BASE = (
    "lowres, bad anatomy, bad hands, text, error, missing finger, extra digits, "
    "fewer digits, cropped, worst quality, low quality, low score, bad score, "
    "average score, signature, watermark, username, blurry, "
    "photorealistic, 3d render, multiple objects, busy background, "
    "frame, border, ui, collage, grid, gradient background"
)

# ── 按类别的风格模板 ──────────────────────────────────────────
# Danbooru 标准 tag 列表：no humans / solo / simple background / white background
# 这几个是模型真的认识的词，比写 "isolated on pure white background" 有效得多。
STYLE_BY_CATEGORY = {
    "weapon_icon": (
        "no humans, solo, simple background, white background, single object, "
        "flat color, thick outline, centered, no frame, no card"
    ),
    "enemy": (
        "chibi, solo, simple background, white background, full body, "
        "front view, cute but menacing, flat color, thick outline, centered"
    ),
    "talent_core": (
        "no humans, solo, simple background, white background, game skill emblem, "
        "symmetrical, glowing center, flat color, thick outline, centered"
    ),
    "talent_node": (
        "no humans, solo, simple background, white background, simple symbol, "
        "single motif, minimal detail, flat color, thick outline, centered"
    ),
    "part": (
        "no humans, solo, simple background, white background, equipment item, "
        "flat color, thick outline, centered, object focus"
    ),
    "skill_icon": (
        "no humans, solo, simple background, white background, skill effect, "
        "single motif, flat color, thick outline, centered"
    ),
    "shop": (
        "no humans, solo, simple background, white background, shop item, "
        "flat color, thick outline, centered, object focus"
    ),
}

# 类别 -> 目标尺寸（正方形）
# Animagine 是 1024 原生。图标 768 够用且快；敌人立绘用 1024。
SIZE_BY_CATEGORY = {
    "weapon_icon": 768,
    "enemy": 1024,
    "talent_core": 768,
    "talent_node": 512,
    "part": 512,
    "skill_icon": 512,
    "shop": 512,
}


# 物品类：只取 subject 的第一个逗号段（booru 模型对长句不友好）
SIMPLE_ITEM_SUBJECT = True

ITEM_CATEGORIES = {
    "weapon_icon", "part", "shop", "talent_node", "talent_core", "skill_icon",
}


def build_prompt(category, subject, extra_style="", extra_negative=""):
    """拼出 (positive, negative)"""
    # 物品类只取核心描述（第一个逗号之前）。
    # 实测：booru 模型对长句子会混乱，越短越准。
    # 例："a heavy student school backpack, thick straps" -> "a heavy student school backpack"
    if SIMPLE_ITEM_SUBJECT and category in ITEM_CATEGORIES and "," in subject:
        subject = subject.split(",", 1)[0].strip()

    style = STYLE_BY_CATEGORY.get(category, STYLE_BY_CATEGORY["shop"])

    if extra_style:
        style = f"{style}, {extra_style}"

    positive = f"{QUALITY}, {subject}, {style}"

    negative = NEGATIVE_BASE
    if extra_negative:
        negative = f"{negative}, {extra_negative}"

    return positive, negative


def build_filename(category, asset_id):
    """输出文件名 = 类别前缀 + id，Unity 绑定脚本按这个前缀认类型"""
    prefix = {
        "weapon_icon": "weapon",
        "enemy": "enemy",
        "talent_core": "core",
        "talent_node": "talent",
        "part": "part",
        "skill_icon": "skill",
        "shop": "shop",
    }.get(category, "misc")

    return f"{prefix}_{asset_id}"
