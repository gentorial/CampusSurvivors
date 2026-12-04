"""量化对齐：从美术图里量出主要物体真实占位，和布局 JSON 对比。

输出每个物体的「美术 bbox（世界米）」和「布局 bbox」，差多少一目了然。
"""
import json
import os

from PIL import Image

W = r"C:\Users\congy\Documents\deepseek-harness\default-workspace\ustc_maps"
KEY = "sakura_avenue"


def masks(im):
    px = im.load()
    w, h = im.size
    out = {"water": [], "brick": [], "pink": [], "darkgreen": [], "beige": []}
    for y in range(h):
        for x in range(w):
            r, g, b = px[x, y]
            if b > r + 15 and b > g + 5 and b > 90:
                out["water"].append((x, y))
            elif r > g + 25 and r > 95 and b < 130:
                out["brick"].append((x, y))
            elif r > 205 and g > 150 and b > 165 and r > g:
                out["pink"].append((x, y))
            elif g > r + 15 and g > b + 10 and g < 150 and r < 110:
                out["darkgreen"].append((x, y))
            elif r > 195 and g > 180 and b > 130 and r - b > 35:
                out["beige"].append((x, y))
    return out, w, h


def bbox(pts):
    if not pts:
        return None
    xs = [p[0] for p in pts]
    ys = [p[1] for p in pts]
    return min(xs), min(ys), max(xs), max(ys)


def to_world(b, w):
    if b is None:
        return None
    mpp = 32.0 / w  # 米/像素
    x0, y0, x1, y1 = b
    return (round(x0 * mpp - 16, 2), round(16 - y1 * mpp, 2),
            round((x1 - x0) * mpp, 2), round((y1 - y0) * mpp, 2))


im = Image.open(os.path.join(W, "maps", "art", KEY + ".png")).convert("RGB")
m, w, h = masks(im)

half = w // 2

regions = {
    "pond": ("water", (0, 0, half, h)),
    "right_building": ("brick", (int(w * 0.6), int(h * 0.35), w, h)),
    "top_building": ("brick", (0, 0, w, int(h * 0.2))),
    "left_building": ("brick", (0, int(h * 0.3), int(w * 0.25), h)),
}

data = json.load(open(os.path.join(W, "maps", "json", KEY + ".json"), encoding="utf-8"))
print("布局碰撞：")
for c in data["colliders"]:
    print("  ", c)

print("\n美术量出的 bbox（世界米，x,y,w,h；y 为底边）：")
for name, (kind, (x0, y0, x1, y1)) in regions.items():
    pts = [p for p in m[kind] if x0 <= p[0] < x1 and y0 <= p[1] < y1]
    print(f"  {name:14s}", to_world(bbox(pts), w))
