# -*- coding: utf-8 -*-
r"""
map_data.py —— 东校区核心区的网格布局（40 × 36 格，每格 1 米）

【为什么用代码画而不是手敲 ASCII】
  手敲 36 行 × 40 列，错一个空格整张图就歪。
  这里用矩形填充，改一个坐标就动一块区域，还能被 render_preview 直接 import。

【字符表】
  地面： . 草   = 石板路   ~ 水   # 砖地   : 土路
  物体： T 樱花树  P 松树  B 楼  Z 亭子  F 围栏  S 桥  R 孺子牛

【方位（对照东区平面图）】
  北   老北门、眼镜湖（东西两湖，中间玉泉北路）
  中   樱花大道、教一楼、石榴园 / 占断群芳亭
  中偏南 郭沫若广场、水上报告厅
  南   图书馆、办公楼
  西南 体育教学楼 + 田径场
  东南 32# 宿舍楼群
  最南 孺子牛
"""

W, H = 40, 36

GROUND_CHARS = " . = ~ # :".replace(" ", "")
PROP_CHARS = " TPBZFSR"


def build():
    g = [["." for _ in range(W)] for _ in range(H)]
    p = [[" " for _ in range(W)] for _ in range(H)]

    def fill(layer, x0, y0, x1, y1, ch):
        for y in range(max(0, y0), min(H - 1, y1) + 1):
            for x in range(max(0, x0), min(W - 1, x1) + 1):
                layer[y][x] = ch

    # ── 外围：北门围栏（中间留门洞）────────────────
    fill(p, 0, 1, W - 1, 1, "F")
    p[1][17] = " "
    p[1][18] = " "
    p[1][19] = " "

    # ── 玉泉北路：贯穿南北的主路 ─────────────────
    fill(g, 17, 2, 21, H - 1, "=")

    # ── 眼镜湖：东西两湖 ─────────────────────────
    fill(g, 6, 3, 16, 7, "~")
    fill(g, 22, 3, 31, 7, "~")

    # 湖岸石板
    fill(g, 6, 2, 16, 2, "=")
    fill(g, 22, 2, 31, 2, "=")
    fill(g, 6, 8, 16, 8, "=")
    fill(g, 22, 8, 31, 8, "=")

    # 一鉴亭（东湖东岸）
    fill(p, 31, 4, 31, 4, "Z")

    # ── 樱花大道：东西向主路，两侧樱花树 ─────────
    fill(g, 2, 9, 37, 10, "=")

    for x in range(3, 37, 3):
        if p[9][x] == " ":
            p[9][x] = "T"      # 路北侧
        if p[11][x] == " ":
            p[11][x] = "T"     # 路南侧

    # ── 教一楼（L 形，两个锚点各画一栋）────────
    p[14][11] = "B"
    p[14][19] = "B"

    # 教一楼内部庭院保留草

    # ── 石榴园 + 占断群芳亭 ─────────────────────
    fill(g, 26, 12, 33, 16, ".")
    fill(p, 29, 14, 29, 14, "Z")
    for x in (27, 31):
        p[13][x] = "T"

    # ── 郭沫若广场：圆形砖地 ───────────────────
    fill(g, 11, 18, 25, 23, "#")
    # 广场中央的 1958 花坛（用松树围一圈示意）
    for (x, y) in [(17, 20), (19, 20), (17, 22), (19, 22)]:
        p[y][x] = "P"

    # ── 水上报告厅（东侧）────────────────────────
    p[20][30] = "B"

    # ── 图书馆 ────────────────────────────────
    p[26][17] = "B"

    # ── 办公楼 ────────────────────────────────
    p[26][28] = "B"

    # ── 连接道路 ──────────────────────────────
    fill(g, 2, 17, 37, 17, "=")     # 广场北侧横路
    fill(g, 2, 24, 37, 24, "=")     # 广场南侧横路
    fill(g, 2, 29, 37, 29, "=")     # 田径场北侧横路
    fill(g, 7, 11, 7, 29, "=")      # 西侧纵路
    fill(g, 34, 11, 34, 29, "=")    # 东侧纵路

    # ── 田径场：跑道 + 内场 ─────────────────────
    fill(g, 3, 30, 15, 33, "#")
    fill(g, 1, 30, 2, 33, "=")
    fill(g, 16, 30, 16, 33, "=")
    fill(g, 3, 34, 15, 34, "=")

    # ── 32# 宿舍楼群（三栋，单点锚，避免 sprite 重叠）─────
    for bx in (18, 23, 28):
        p[33][bx] = "B"

    # ── 孺子牛（最南，中轴线上）────────────────
    p[35][17] = "R"

    return g, p


def to_text(g, p):
    lines = ["GROUND"]
    lines += ["".join(row) for row in g]
    lines.append("PROPS")
    lines += ["".join(row) for row in p]
    return "\n".join(lines) + "\n"


def main():
    g, p = build()
    txt = to_text(g, p)

    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "map_layout.txt")
    with open(out, "w", encoding="utf-8") as f:
        f.write(txt)

    # 校验行宽
    bad = [(i, len(r)) for i, r in enumerate(g) if len(r) != W]
    print(f"[ok] {W}x{H} -> {out}")

    if bad:
        print("[!] 行宽异常:", bad)

    # 统计
    from collections import Counter
    cg = Counter("".join("".join(r) for r in g))
    cp = Counter("".join("".join(r) for r in p))
    print("ground:", dict(cg))
    print("props :", {k: v for k, v in cp.items() if k != " "})


if __name__ == "__main__":
    import os
    main()
