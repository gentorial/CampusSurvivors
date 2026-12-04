# -*- coding: utf-8 -*-
r"""
make_tiles.py —— 程序化生成 3/4 俯视像素风校园 tile

【为什么不用 AI 生成 tile】
  生成模型画同一棵树两次不一样、tile 边缘对不上、想改颜色要整张重跑。
  这里全部用代码画：色板固定、尺寸固定、可无限制重生成、改一个数就全变。

【输出】
  Assets/Resources/Tiles/*.png
  （放 Resources 下，Unity 运行时才能 Resources.Load）

【风格】
  3/4 俯视：地面纯俯视，高物体带一点正面立面和底边阴影。
  色板取自东区实景：暖绿草地、粉樱花、红砖、青灰石板、深青水。

【用法】
  <ComfyUI python> make_tiles.py
"""

import os
import math
import random

from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = r"D:\unity\CampusSurvivors\Assets\Resources\Tiles"

TILE = 32          # 地面格 32×32
SEED = 20260407    # 固定种子：每次生成完全一样，方便 diff

# ── 色板 ──────────────────────────────────────────────
GRASS_D = (78, 140, 74, 255)
GRASS_M = (104, 170, 92, 255)
GRASS_L = (132, 196, 108, 255)
GRASS_Y = (168, 208, 118, 255)   # 枯黄草尖

PATH_D = (128, 124, 116, 255)
PATH_M = (158, 154, 144, 255)
PATH_L = (188, 184, 172, 255)

WATER_D = (38, 92, 122, 255)
WATER_M = (56, 128, 158, 255)
WATER_L = (96, 172, 196, 255)
WATER_H = (176, 222, 236, 255)

BRICK_D = (118, 58, 44, 255)
BRICK_M = (156, 82, 62, 255)
BRICK_L = (188, 112, 86, 255)
MORTAR = (206, 188, 168, 255)

WOOD_D = (96, 64, 44, 255)
WOOD_M = (134, 94, 64, 255)
WOOD_L = (170, 126, 88, 255)

SAKURA_D = (206, 118, 150, 255)
SAKURA_M = (236, 160, 186, 255)
SAKURA_L = (252, 200, 216, 255)
SAKURA_W = (255, 236, 242, 255)

PINE_D = (34, 78, 58, 255)
PINE_M = (52, 110, 78, 255)
PINE_L = (84, 148, 104, 255)

ROOF_D = (36, 84, 72, 255)
ROOF_M = (56, 118, 100, 255)
ROOF_L = (86, 152, 130, 255)

STONE_D = (110, 112, 118, 255)
STONE_M = (146, 148, 154, 255)
STONE_L = (186, 188, 192, 255)

INK = (28, 30, 38, 255)          # 统一描边色
SHADOW = (20, 30, 24, 90)        # 半透明阴影


def new_img(w, h):
    return Image.new("RGBA", (w, h), (0, 0, 0, 0))


def dither_rect(d, box, colors, rng):
    """在矩形里随机点几种颜色，做草地/泥土的杂色"""
    x0, y0, x1, y1 = box
    for y in range(y0, y1):
        for x in range(x0, x1):
            d.point((x, y), fill=rng.choice(colors))


# ── 地面 tile ──────────────────────────────────────────

def tile_grass(variant):
    rng = random.Random(SEED + variant)
    img = new_img(TILE, TILE)
    d = ImageDraw.Draw(img)

    d.rectangle([0, 0, TILE - 1, TILE - 1], fill=GRASS_M)
    dither_rect(d, (0, 0, TILE, TILE), [GRASS_M, GRASS_M, GRASS_D, GRASS_L], rng)

    # 少量草叶（短线），边缘不画，保证可平铺
    for _ in range(10):
        x = rng.randint(3, TILE - 4)
        y = rng.randint(3, TILE - 4)
        d.line([(x, y), (x, y - rng.randint(2, 4))], fill=GRASS_L)
        d.point((x, y - rng.randint(2, 4) - 1), fill=GRASS_Y)

    return img


def tile_path(variant):
    rng = random.Random(SEED + 100 + variant)
    img = new_img(TILE, TILE)
    d = ImageDraw.Draw(img)

    d.rectangle([0, 0, TILE - 1, TILE - 1], fill=PATH_M)
    dither_rect(d, (0, 0, TILE, TILE), [PATH_M, PATH_M, PATH_D, PATH_L], rng)

    # 石板缝：2×2 分块，缝隙用深色
    for gx in (0, TILE // 2):
        d.line([(gx, 0), (gx, TILE - 1)], fill=PATH_D)
        d.line([(0, gx), (TILE - 1, gx)], fill=PATH_D)

    # 高光边，让石板有点厚度
    for gx in (0, TILE // 2):
        d.line([(gx + 1, 1), (gx + 1, TILE - 2)], fill=PATH_L)

    return img


def tile_water(variant):
    rng = random.Random(SEED + 200 + variant)
    img = new_img(TILE, TILE)
    d = ImageDraw.Draw(img)

    d.rectangle([0, 0, TILE - 1, TILE - 1], fill=WATER_M)
    dither_rect(d, (0, 0, TILE, TILE), [WATER_M, WATER_M, WATER_D], rng)

    # 波纹：短横线，错开分布
    for _ in range(5):
        x = rng.randint(2, TILE - 8)
        y = rng.randint(3, TILE - 3)
        d.line([(x, y), (x + rng.randint(3, 6), y)], fill=WATER_L)
        if rng.random() < 0.4:
            d.point((x + 1, y - 1), fill=WATER_H)

    return img


def tile_brick(variant):
    rng = random.Random(SEED + 300 + variant)
    img = new_img(TILE, TILE)
    d = ImageDraw.Draw(img)

    d.rectangle([0, 0, TILE - 1, TILE - 1], fill=MORTAR)

    bw, bh = 10, 6
    for row, y in enumerate(range(0, TILE, bh)):
        offset = -bw // 2 if row % 2 else 0
        for x in range(offset, TILE, bw):
            shade = rng.choice([BRICK_M, BRICK_M, BRICK_D, BRICK_L])
            d.rectangle([x + 1, y + 1, x + bw - 2, y + bh - 2], fill=shade)

    return img


# ── 高物体（锚点在底部中心）───────────────────────────

def add_ground_shadow(img, cx, cy, rx, ry, alpha=70):
    """底部椭圆阴影，让物体「站」在地上"""
    shade = new_img(img.width, img.height)
    sd = ImageDraw.Draw(shade)
    sd.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=(20, 30, 24, alpha))
    shade = shade.filter(ImageFilter.GaussianBlur(2))
    img.alpha_composite(shade)


def prop_sakura(variant):
    """樱花树：64×88，树干底部中心 = (32, 87)"""
    rng = random.Random(SEED + 400 + variant)
    W, H = 64, 88
    img = new_img(W, H)
    d = ImageDraw.Draw(img)

    add_ground_shadow(img, 32, 82, 22, 7)

    # 树干（略弯）
    trunk = WOOD_M
    d.rectangle([29, 46, 34, 84], fill=trunk)
    d.rectangle([29, 46, 30, 84], fill=WOOD_L)
    d.rectangle([33, 46, 34, 84], fill=WOOD_D)
    # 分叉
    d.line([(32, 54), (24, 40)], fill=trunk, width=3)
    d.line([(32, 58), (41, 44)], fill=trunk, width=3)

    # 树冠：几团重叠圆
    blobs = [
        (32, 26, 20), (20, 32, 14), (45, 31, 14),
        (27, 16, 13), (39, 17, 12), (32, 40, 15),
    ]
    for cx, cy, r in blobs:
        d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=SAKURA_M)

    # 亮面（左上）与暗面（右下）
    for cx, cy, r in blobs[:3]:
        d.ellipse([cx - r + 3, cy - r + 2, cx + r - 6, cy + r - 6], fill=SAKURA_L)
    for cx, cy, r in blobs[3:]:
        d.ellipse([cx - r + 5, cy - r + 6, cx + r - 3, cy + r - 2], fill=SAKURA_D)

    # 花瓣高光点
    for _ in range(16):
        x = rng.randint(12, 52)
        y = rng.randint(6, 44)
        d.point((x, y), fill=SAKURA_W)

    # 描边：把不透明区域的边缘压深一档
    edge = img.filter(ImageFilter.FIND_EDGES)
    px = img.load()
    ep = edge.load()
    for y in range(H):
        for x in range(W):
            if px[x, y][3] > 0 and ep[x, y][3] > 40:
                px[x, y] = INK

    return img


def prop_pine(variant):
    """松树（梧桐亦可）：64×96"""
    rng = random.Random(SEED + 500 + variant)
    W, H = 64, 96
    img = new_img(W, H)
    d = ImageDraw.Draw(img)

    add_ground_shadow(img, 32, 90, 18, 6)

    d.rectangle([29, 62, 34, 92], fill=WOOD_M)
    d.rectangle([29, 62, 30, 92], fill=WOOD_L)

    # 三层锥形
    for i, (cy, half, h) in enumerate([(58, 22, 26), (40, 18, 24), (24, 13, 22)]):
        d.polygon(
            [(32 - half, cy), (32 + half, cy), (32, cy - h)],
            fill=PINE_M,
        )
        d.polygon(
            [(32 - half, cy), (32 - half + 6, cy), (32, cy - h)],
            fill=PINE_L,
        )
        d.polygon(
            [(32 + half - 6, cy), (32 + half, cy), (32, cy - h)],
            fill=PINE_D,
        )

    return img


def prop_pavilion(variant):
    """亭子：72×80，绿瓦顶 + 柱子"""
    W, H = 72, 80
    img = new_img(W, H)
    d = ImageDraw.Draw(img)

    add_ground_shadow(img, 36, 74, 26, 7)

    # 台基
    d.rectangle([10, 62, 62, 74], fill=STONE_M)
    d.rectangle([10, 62, 62, 65], fill=STONE_L)
    d.rectangle([10, 71, 62, 74], fill=STONE_D)

    # 柱子
    for x in (16, 32, 48):
        d.rectangle([x, 40, x + 4, 62], fill=WOOD_M)
        d.rectangle([x, 40, x + 1, 62], fill=WOOD_L)

    # 屋顶：两层翘角
    d.polygon([(4, 42), (68, 42), (58, 30), (14, 30)], fill=ROOF_M)
    d.polygon([(14, 30), (58, 30), (48, 18), (24, 18)], fill=ROOF_L)
    d.polygon([(4, 42), (68, 42), (68, 46), (4, 46)], fill=ROOF_D)
    # 翘角
    d.point((2, 41), fill=ROOF_D)
    d.point((69, 41), fill=ROOF_D)

    # 屋脊
    d.rectangle([34, 12, 38, 18], fill=ROOF_D)

    return img


def prop_building(variant, w=112, h=136):
    """教学楼：红砖 + 窗 + 坡屋顶"""
    rng = random.Random(SEED + 600 + variant)
    img = new_img(w, h)
    d = ImageDraw.Draw(img)

    add_ground_shadow(img, w // 2, h - 8, w // 3, 8)

    body_top = 46
    d.rectangle([8, body_top, w - 8, h - 12], fill=BRICK_M)

    # 砖纹
    for y in range(body_top + 2, h - 12, 5):
        d.line([(9, y), (w - 9, y)], fill=BRICK_D)

    # 屋顶（梯形 + 檐口）
    d.polygon(
        [(2, body_top + 4), (w - 2, body_top + 4), (w - 16, 14), (16, 14)],
        fill=ROOF_M,
    )
    d.polygon(
        [(16, 14), (w - 16, 14), (w - 22, 8), (22, 8)],
        fill=ROOF_L,
    )
    d.rectangle([2, body_top + 2, w - 2, body_top + 6], fill=ROOF_D)

    # 窗：两排
    for row_y in (body_top + 12, body_top + 34):
        for x in range(18, w - 22, 20):
            d.rectangle([x, row_y, x + 12, row_y + 14], fill=(58, 76, 96, 255))
            d.rectangle([x, row_y, x + 12, row_y + 2], fill=(130, 158, 180, 255))
            d.rectangle([x + 5, row_y, x + 7, row_y + 14], fill=BRICK_D)

    # 门
    d.rectangle([w // 2 - 9, h - 26, w // 2 + 9, h - 12], fill=WOOD_D)
    d.rectangle([w // 2 - 9, h - 26, w // 2 + 9, h - 24], fill=WOOD_L)

    return img


def prop_fence():
    """矮围栏：32×40"""
    W, H = 32, 40
    img = new_img(W, H)
    d = ImageDraw.Draw(img)

    for x in (4, 14, 24):
        d.rectangle([x, 10, x + 3, 38], fill=WOOD_M)
        d.rectangle([x, 10, x + 1, 38], fill=WOOD_L)

    d.rectangle([0, 16, W - 1, 19], fill=WOOD_M)
    d.rectangle([0, 27, W - 1, 30], fill=WOOD_M)

    return img


def prop_bridge():
    """石桥：96×56"""
    W, H = 96, 56
    img = new_img(W, H)
    d = ImageDraw.Draw(img)

    d.ellipse([4, 20, W - 4, 60], fill=STONE_M)
    d.ellipse([10, 26, W - 10, 54], fill=(0, 0, 0, 0))
    d.rectangle([4, 24, W - 4, 34], fill=STONE_M)
    d.rectangle([4, 24, W - 4, 27], fill=STONE_L)
    d.rectangle([4, 31, W - 4, 34], fill=STONE_D)

    # 栏杆
    for x in range(10, W - 10, 18):
        d.rectangle([x, 14, x + 3, 24], fill=STONE_L)

    return img


# ── 输出 ──────────────────────────────────────────────

def main():
    os.makedirs(OUT, exist_ok=True)

    out = {}
    for i in range(4):
        out[f"grass_{i}"] = tile_grass(i)
    for i in range(2):
        out[f"path_{i}"] = tile_path(i)
        out[f"water_{i}"] = tile_water(i)
    for i in range(2):
        out[f"brick_{i}"] = tile_brick(i)

    out["sakura_0"] = prop_sakura(0).resize((48, 68), Image.NEAREST)
    out["sakura_1"] = prop_sakura(1).resize((48, 68), Image.NEAREST)
    out["pine_0"] = prop_pine(0).resize((48, 72), Image.NEAREST)
    out["pine_1"] = prop_pine(1).resize((48, 72), Image.NEAREST)
    out["pavilion"] = prop_pavilion(0).resize((56, 64), Image.NEAREST)
    out["building_teach"] = prop_building(0).resize((96, 96), Image.NEAREST)
    out["fence"] = prop_fence().resize((32, 32), Image.NEAREST)
    out["bridge"] = prop_bridge().resize((64, 40), Image.NEAREST)

    for name, img in out.items():
        img.save(os.path.join(OUT, name + ".png"))
        print(f"[ok] {name}  {img.width}x{img.height}")


if __name__ == "__main__":
    main()
