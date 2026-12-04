"""单源地图布局生成器。

一份布局 = 同一份数据出三样东西，保证美术 / 碰撞 / 传送门完全对齐：
  1) sketch_*.png   给 AI 的布局草图（纯色块，按 32px=1m 的方格）
  2) mask_*.png     碰撞遮罩（白=可走，黑=阻挡），给 Unity 调试用
  3) colliders      JSON：世界坐标（米，地图中心为原点）的阻挡矩形
另外输出 portals / spawn，直接给运行时用。

tile = 1m = 32px，地图默认 32x32 米（1024x1024 像素）。
"""
import json
import os

TILE_PX = 32
W, H = 32, 32  # tiles

# ── 调色板：草图色块（AI 只认"位置"，颜色只作示意）────────────────
C = {
    "grass": (110, 143, 78),
    "lawn": (124, 158, 88),
    "road": (203, 185, 143),
    "plaza": (207, 199, 182),
    "water": (63, 127, 154),
    "brick": (138, 75, 60),
    "stone": (168, 164, 152),
    "hedge": (63, 107, 58),
    "tree": (230, 161, 184),
    "tree_dark": (200, 120, 150),
    "pine": (78, 122, 74),
    "gate": (176, 170, 156),
}


class Layout:
    def __init__(self, map_id, name):
        self.id = map_id
        self.name = name
        self.grid = [[C["grass"] for _ in range(W)] for _ in range(H)]
        self.block = [[False for _ in range(W)] for _ in range(H)]
        self.portals = []
        self.spawn = (W / 2, 4.0)
        self.notes = []

    # ── 绘制 ──────────────────────────────────────────
    def rect(self, x, y, w, h, color, solid=False):
        for ty in range(int(y), int(y + h)):
            for tx in range(int(x), int(x + w)):
                if 0 <= tx < W and 0 <= ty < H:
                    self.grid[ty][tx] = color
                    if solid:
                        self.block[ty][tx] = True

    def ellipse(self, cx, cy, rx, ry, color, solid=False):
        for ty in range(H):
            for tx in range(W):
                dx = (tx + 0.5 - cx) / rx
                dy = (ty + 0.5 - cy) / ry
                if dx * dx + dy * dy <= 1.0:
                    self.grid[ty][tx] = color
                    if solid:
                        self.block[ty][tx] = True

    def row(self, x0, x1, y, color, solid=False):
        self.rect(x0, y, x1 - x0, 1, color, solid)

    def dots(self, points, color, solid=True, r=1):
        for (x, y) in points:
            self.rect(x - r, y - r, r * 2, r * 2, color, solid)

    def portal(self, x, y, w, h, target, spawn_at=None, label=""):
        self.portals.append({
            "id": f"{self.id}->{target}",
            "rect": [x, y, w, h],
            "target": target,
            "spawnAt": spawn_at or [W / 2, 3.0],
            "label": label,
        })

    # ── 导出 ──────────────────────────────────────────
    def blocked_rects(self):
        """贪心合并阻挡格 → 世界坐标矩形（米，中心原点，y 向上）。"""
        seen = [[False] * W for _ in range(H)]
        out = []
        for ty in range(H):
            for tx in range(W):
                if not self.block[ty][tx] or seen[ty][tx]:
                    continue
                # 向右扩
                x2 = tx
                while x2 < W and self.block[ty][x2] and not seen[ty][x2]:
                    x2 += 1
                # 向下扩（整行同宽才扩）
                y2 = ty + 1
                while y2 < H and all(self.block[y2][x] and not seen[y2][x]
                                     for x in range(tx, x2)):
                    y2 += 1
                for y in range(ty, y2):
                    for x in range(tx, x2):
                        seen[y][x] = True
                out.append({
                    "x": round(tx - W / 2 + (x2 - tx) / 2, 2),
                    "y": round(ty - H / 2 + (y2 - ty) / 2, 2),
                    "w": x2 - tx,
                    "h": y2 - ty,
                })
        return out

    def to_json(self, background):
        return {
            "id": self.id,
            "displayName": self.name,
            "widthTiles": W,
            "heightTiles": H,
            "tilePixels": TILE_PX,
            "background": background,
            "spawn": {"x": round(self.spawn[0] - W / 2, 2), "y": round(self.spawn[1] - H / 2, 2)},
            "portals": [{
                "target": p["target"],
                "rect": {"x": round(p["rect"][0] - W / 2, 2), "y": round(p["rect"][1] - H / 2, 2), "w": p["rect"][2], "h": p["rect"][3]},
                "spawnAt": {"x": round(p["spawnAt"][0] - W / 2, 2), "y": round(p["spawnAt"][1] - H / 2, 2)},
                "label": p["label"],
            } for p in self.portals],
            "colliders": self.blocked_rects(),
            "notes": self.notes,
        }

    def write(self, outdir, background):
        os.makedirs(outdir, exist_ok=True)
        p = os.path.join(outdir, self.id + ".json")
        with open(p, "w", encoding="utf-8") as f:
            json.dump(self.to_json(background), f, ensure_ascii=False, indent=1)
        return p


