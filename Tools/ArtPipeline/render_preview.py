# -*- coding: utf-8 -*-
r"""
render_preview.py —— 不开 Unity，直接在 Python 里把地图渲染成预览图

【为什么先渲染预览】
  你还没确认风格，就接 Unity 的话每改一次都要开编辑器、等编译、看场景。
  这里用和 Unity 完全一样的规则（地面平铺 + 高物体按 Y 排序 + 底部锚点）
  先出一张图，你点头了再接引擎。

【排序规则（和 Unity 侧 YSort 一致）】
  屏幕 y 越大（越靠南）→ 越后画 → 越靠前。
  所以玩家站在树的上方会被树挡住，站在下方会挡住树。

【用法】
  <ComfyUI python> render_preview.py
"""

import os
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import map_data  # noqa: E402

TILE = 32
TILE_DIR = r"D:\unity\CampusSurvivors\Assets\Resources\Tiles"
OUT_DIR = os.path.join(HERE, "out", "map")

# 樱花树在预览里加一棵，专门演示遮挡
DEMO_TREE = (21, 23)
PLAYER_POS = (16, 21)


def load_tiles():
    names = [
        "grass_0", "grass_1", "grass_2", "grass_3",
        "path_0", "path_1", "water_0", "water_1", "brick_0", "brick_1",
        "sakura_0", "sakura_1", "pine_0", "pine_1",
        "pavilion", "building_teach", "fence", "bridge",
    ]
    out = {}
    for n in names:
        p = os.path.join(TILE_DIR, n + ".png")
        if os.path.exists(p):
            out[n] = Image.open(p).convert("RGBA")
    return out


def hash2(x, y):
    return (x * 73856093 ^ y * 19349663) & 0xFFFF


def pick_ground(ch, x, y, tiles):
    h = hash2(x, y)
    if ch == "=":
        return tiles["path_" + str(h % 2)]
    if ch == "~":
        return tiles["water_" + str(h % 2)]
    if ch == "#":
        return tiles["brick_" + str(h % 2)]
    if ch == ":":
        return tiles["path_" + str(h % 2)]
    return tiles["grass_" + str(h % 4)]


PROP_TILE = {
    "T": ("sakura_0", "sakura_1"),
    "P": ("pine_0", "pine_1"),
    "B": ("building_teach",),
    "Z": ("pavilion",),
    "F": ("fence",),
    "S": ("bridge",),
    "R": ("pavilion",),   # 孺子牛先用亭子占位
}


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    tiles = load_tiles()

    g, p = map_data.build()
    W, H = map_data.W, map_data.H

    canvas = Image.new("RGBA", (W * TILE, H * TILE), (0, 0, 0, 0))

    # 1) 地面
    for y in range(H):
        for x in range(W):
            img = pick_ground(g[y][x], x, y, tiles)
            canvas.alpha_composite(img, (x * TILE, y * TILE))

    # 2) 收集高物体 + 玩家，按 y 排序
    drawables = []   # (y, x, kind, payload)

    for y in range(H):
        for x in range(W):
            ch = p[y][x]
            if ch == " ":
                continue
            cands = PROP_TILE.get(ch)
            if not cands:
                continue
            name = cands[hash2(x, y) % len(cands)]
            if name in tiles:
                drawables.append((y, x, "prop", tiles[name]))

    # 演示用：额外一棵树，站在玩家南侧，用来验证遮挡
    drawables.append((DEMO_TREE[1], DEMO_TREE[0], "prop", tiles["sakura_1"]))

    # 玩家占位：绿色小人
    player = make_player()
    drawables.append((PLAYER_POS[1], PLAYER_POS[0], "player", player))

    drawables.sort(key=lambda t: (t[0], t[1]))

    # 3) 绘制（底部锚点）
    for y, x, kind, img in drawables:
        px = x * TILE + TILE // 2 - img.width // 2
        py = y * TILE + TILE - img.height
        canvas.alpha_composite(img, (px, py))

    # 4) 缩小输出，带上像素感
    scale = 1
    prev = canvas.resize((canvas.width * scale, canvas.height * scale), Image.NEAREST)

    out = os.path.join(OUT_DIR, "preview.png")
    prev.save(out)
    print(f"[ok] {out}  {prev.width}x{prev.height}")


def make_player():
    """一个绿色小人占位：28×42，底部锚点"""
    W, H = 28, 42
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    from PIL import ImageDraw
    d = ImageDraw.Draw(img)

    # 影子
    d.ellipse([3, 36, 25, 42], fill=(20, 30, 24, 100))
    # 身体
    d.rectangle([7, 19, 21, 38], fill=(46, 160, 86, 255))
    d.rectangle([7, 19, 11, 38], fill=(70, 190, 106, 255))
    # 头
    d.ellipse([4, 2, 24, 22], fill=(246, 214, 180, 255))
    # 头发
    d.ellipse([4, 2, 24, 13], fill=(58, 44, 40, 255))
    # 眼睛
    d.rectangle([10, 12, 12, 15], fill=(40, 40, 48, 255))
    d.rectangle([16, 12, 18, 15], fill=(40, 40, 48, 255))

    return img


if __name__ == "__main__":
    main()
