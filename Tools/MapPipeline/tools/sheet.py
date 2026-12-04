"""效果图合成：四图总览 + 对齐校验图（网格 / 碰撞 / 传送门）。"""
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont

W = r"C:\Users\congy\Documents\deepseek-harness\default-workspace\ustc_maps"
FONT = r"C:\Windows\Fonts\msyh.ttc"

MAPS = [
    ("sakura_avenue", "樱花大道"),
    ("sports_field", "操场"),
    ("guo_moruo_plaza", "郭沫若广场"),
    ("canteen", "食堂"),
]

TILE = 32  # 像素 / 米
SIZE = 1024


def font(sz):
    return ImageFont.truetype(FONT, sz)


def load_art(key):
    p = os.path.join(W, "maps", "art", key + ".png")
    if not os.path.exists(p):
        p = os.path.join(W, "..", "..", ".eduwork", "generated", "images", key + ".png")
    return Image.open(p).convert("RGB")


def overview():
    pad, label_h = 0, 96
    cell = SIZE
    canvas = Image.new("RGB", (cell * 2, cell * 2), (16, 14, 22))
    d = ImageDraw.Draw(canvas)
    f = font(44)
    for i, (key, name) in enumerate(MAPS):
        img = load_art(key)
        x, y = (i % 2) * cell, (i // 2) * cell
        canvas.paste(img, (x, y))
        # 底部标签条
        d.rectangle([x, y + cell - label_h, x + cell, y + cell], fill=(14, 12, 20))
        d.rectangle([x, y + cell - label_h, x + cell, y + cell - label_h + 2],
                    fill=(232, 176, 196))
        d.text((x + 28, y + cell - label_h + 22), name, font=f, fill=(244, 238, 240))
        d.text((x + cell - 210, y + cell - label_h + 30), "32×32m", font=font(30),
               fill=(150, 140, 160))
    out = os.path.join(W, "out", "overview_4maps.png")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    canvas.save(out)
    print(out)


def align():
    key = "sakura_avenue"
    img = load_art(key).resize((SIZE * 2, SIZE * 2), Image.NEAREST)
    with open(os.path.join(W, "maps", "json", key + ".json"), encoding="utf-8") as f:
        data = json.load(f)

    canvas = Image.new("RGB", (SIZE * 2, SIZE * 2 + 150), (16, 14, 22))
    canvas.paste(img, (0, 0))
    d = ImageDraw.Draw(canvas)

    def w2px(x, y):
        return ((x + 16) * TILE * 2, (16 - y) * TILE * 2)

    # 1 米网格
    for i in range(0, 33):
        p = i * TILE * 2
        col = (255, 255, 255, 70) if i % 4 else (255, 255, 255, 120)
        d.line([(p, 0), (p, SIZE * 2)], fill=col, width=1)
        d.line([(0, p), (SIZE * 2, p)], fill=col, width=1)

    # 碰撞矩形
    for r in data["colliders"]:
        x0, y0 = w2px(r["x"], r["y"] + r["h"])
        x1, y1 = w2px(r["x"] + r["w"], r["y"])
        d.rectangle([x0, y0, x1, y1], outline=(64, 220, 240), width=3)

    # 传送门
    for p in data["portals"]:
        r = p["rect"]
        x0, y0 = w2px(r["x"], r["y"] + r["h"])
        x1, y1 = w2px(r["x"] + r["w"], r["y"])
        d.rectangle([x0, y0, x1, y1], outline=(255, 90, 200), width=3)

    # 出生点
    sx, sy = w2px(data["spawn"]["x"], data["spawn"]["y"])
    d.ellipse([sx - 8, sy - 8, sx + 8, sy + 8], fill=(255, 226, 90))

    # 图例
    band = Image.new("RGB", (SIZE * 2, 150), (16, 14, 22))
    canvas.paste(band, (0, SIZE * 2))
    d = ImageDraw.Draw(canvas)
    f = font(34)
    y = SIZE * 2 + 28
    d.rectangle([40, y, 90, y + 26], outline=(64, 220, 240), width=3)
    d.text((104, y - 6), "碰撞矩形（建筑 / 水面 / 绿篱 / 树）", font=f, fill=(220, 236, 240))
    d.rectangle([760, y, 810, y + 26], outline=(255, 90, 200), width=3)
    d.text((824, y - 6), "传送门", font=f, fill=(250, 220, 240))
    d.ellipse([1220, y + 2, 1240, y + 22], fill=(255, 226, 90))
    d.text((1254, y - 6), "出生点", font=f, fill=(250, 240, 210))
    d.text((1560, y - 6), "白线 = 1 米格（32px）", font=f, fill=(200, 200, 210))

    out = os.path.join(W, "out", "align_sakura.png")
    canvas.save(out)
    print(out, len(data["colliders"]), "colliders")


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "align":
        align()
    else:
        overview()
