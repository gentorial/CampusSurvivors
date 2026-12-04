"""四张地图的布局定义（32x32 tile，y 向上，1 tile = 1m = 32px）。

布局坐标 = 世界坐标（米，原点在地图中心，y 向上）。
JSON 里的 collision / portal 会按这个坐标系换算，和 Unity 侧一致。
"""
import math
import os
import sys

from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from layout import C, H, TILE_PX, W, Layout  # noqa: E402


def sakura():
    """樱花大道：南北主路，两侧樱花与绿篱；西池塘石桥，东红砖教学楼，北图书馆，南校门。"""
    m = Layout("sakura_avenue", "樱花大道")
    m.rect(0, 0, W, H, C["lawn"])
    # 主路 + 人行道
    m.rect(12, 0, 8, H, C["road"])
    m.rect(10, 0, 2, H, C["stone"])
    m.rect(20, 0, 2, H, C["stone"])
    # 绿篱
    m.rect(7, 1, 1, 30, C["hedge"], solid=True)
    m.rect(24, 1, 1, 30, C["hedge"], solid=True)
    # 樱花行道树
    for i, y in enumerate(range(3, 31, 3)):
        m.ellipse(9.0, y + 0.5, 1.8, 1.8, C["tree"] if i % 2 == 0 else C["tree_dark"])
        m.ellipse(23.0, y + 0.5, 1.8, 1.8, C["tree"] if i % 2 == 0 else C["tree_dark"])
    # 西侧池塘 + 石桥
    m.ellipse(4.5, 10.0, 3.6, 3.8, C["stone"])
    m.ellipse(4.5, 10.0, 3.2, 3.4, C["water"], solid=True)
    m.rect(1, 10, 7, 1.6, C["stone"])
    # 东侧红砖教学楼
    m.rect(26, 15, 6, 9, C["brick"], solid=True)
    m.rect(27, 14, 4, 1, C["stone"], solid=True)
    # 北端图书馆
    m.rect(8, 28, 16, 4, C["brick"], solid=True)
    m.rect(14, 27, 4, 1, C["stone"], solid=True)
    # 南端校门
    m.rect(13, 0, 1.6, 2, C["gate"], solid=True)
    m.rect(17.4, 0, 1.6, 2, C["gate"], solid=True)
    # 角落松树
    for (x, y) in [(2, 29), (29, 29), (2, 3), (29, 3), (5, 25)]:
        m.ellipse(x, y, 1.4, 1.4, C["pine"], solid=True)
    m.spawn = (16, 3.5)
    m.portal(13, 0, 6, 1.4, "guo_moruo_plaza", spawn_at=[16, 3.5], label="南门")
    m.portal(14, 27, 4, 1.2, "canteen", spawn_at=[16, 20.0], label="图书馆")
    return m


def field():
    """操场：红色跑道 + 绿色内场，北侧看台，四周围网。"""
    m = Layout("sports_field", "操场")
    m.rect(0, 0, W, H, C["lawn"])
    # 跑道外圈（砖红）+ 内圈（草）
    m.ellipse(16, 16, 14.4, 12.4, C["brick"])
    m.ellipse(16, 16, 11.4, 9.4, C["lawn"])
    # 内场白线示意：不画，交给美术
    # 北侧看台
    m.rect(5, 28, 22, 3, C["stone"], solid=True)
    m.rect(5, 30, 22, 1, C["hedge"], solid=True)
    # 南侧入口
    m.rect(14, 0, 4, 2, C["road"])
    # 四角树 + 围网
    for (x, y) in [(2, 29), (29, 29), (2, 3), (29, 3), (6, 15), (26, 15)]:
        m.ellipse(x, y, 1.5, 1.5, C["pine"], solid=True)
    m.spawn = (16, 3.5)
    m.portal(14, 0, 4, 1.2, "sakura_avenue", spawn_at=[16, 5.0], label="操场入口")
    return m


def plaza():
    """郭沫若广场：圆形铺装广场，中心铜像基座，四周围草坪与教学楼。"""
    m = Layout("guo_moruo_plaza", "郭沫若广场")
    m.rect(0, 0, W, H, C["lawn"])
    # 外圈道路 + 铺装广场
    m.ellipse(16, 16, 14.6, 13.0, C["road"])
    m.ellipse(16, 16, 12.0, 10.4, C["plaza"])
    # 中心花坛 + 铜像基座
    m.ellipse(16, 16, 3.4, 3.0, C["hedge"], solid=True)
    m.rect(14.6, 14.2, 2.8, 3.2, C["stone"], solid=True)
    # 旗杆
    m.rect(6, 15, 1, 1, C["stone"], solid=True)
    # 东西两侧教学楼
    m.rect(0, 21, 6, 8, C["brick"], solid=True)
    m.rect(26, 21, 6, 8, C["brick"], solid=True)
    m.rect(0, 2, 5, 6, C["brick"], solid=True)
    # 樱花环
    for i in range(10):
        a = math.pi * 2 * i / 10
        m.ellipse(16 + 13.6 * math.cos(a), 16 + 11.8 * math.sin(a), 1.7, 1.7,
                  C["tree"] if i % 2 == 0 else C["tree_dark"])
    # 南北入口
    m.rect(14, 0, 4, 3, C["road"])
    m.rect(14, 29, 4, 3, C["road"])
    m.spawn = (16, 3.5)
    m.portal(14, 0, 4, 1.2, "sakura_avenue", spawn_at=[16, 3.0], label="樱花大道")
    m.portal(14, 30.8, 4, 1.2, "sports_field", spawn_at=[16, 3.0], label="操场")
    return m


def canteen():
    """食堂：室内，北墙打饭窗口，长条餐桌成排，南门入口。"""
    m = Layout("canteen", "食堂")
    m.rect(0, 0, W, H, C["plaza"])
    # 外墙
    m.rect(0, 0, W, 1, C["brick"], solid=True)
    m.rect(0, 31, W, 1, C["brick"], solid=True)
    m.rect(0, 1, 1, 30, C["brick"], solid=True)
    m.rect(31, 1, 1, 30, C["brick"], solid=True)
    # 北墙打饭窗口
    m.rect(2, 26, 26, 3, C["stone"], solid=True)
    # 长条餐桌：三排
    for ry in (7, 13, 19):
        m.rect(4, ry, 24, 1.4, C["brick"])
        m.rect(4, ry + 1.6, 24, 0.6, C["stone"])
    # 东侧窗边小桌
    for y in (5, 9, 14, 23):
        m.rect(27, y, 3, 2, C["brick"])
    # 南门
    m.rect(14, 0, 4, 2, C["road"])
    m.spawn = (16, 3.0)
    m.portal(14, 0, 4, 1.0, "sakura_avenue", spawn_at=[16, 26.0], label="食堂出口")
    return m


LAYOUTS = {
    "sakura_avenue": sakura,
    "sports_field": field,
    "guo_moruo_plaza": plaza,
    "canteen": canteen,
}


def sketch(m, path):
    img = Image.new("RGB", (W * TILE_PX, H * TILE_PX))
    d = ImageDraw.Draw(img)
    for ty in range(H):
        for tx in range(W):
            col = m.grid[ty][tx]
            d.rectangle([tx * TILE_PX, (H - 1 - ty) * TILE_PX,
                         (tx + 1) * TILE_PX - 1, (H - ty) * TILE_PX - 1], fill=col)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.save(path)


def mask(m, path):
    img = Image.new("RGB", (W * TILE_PX, H * TILE_PX), (255, 255, 255))
    d = ImageDraw.Draw(img)
    for ty in range(H):
        for tx in range(W):
            if m.block[ty][tx]:
                d.rectangle([tx * TILE_PX, (H - 1 - ty) * TILE_PX,
                             (tx + 1) * TILE_PX - 1, (H - ty) * TILE_PX - 1],
                            fill=(0, 0, 0))
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.save(path)


def main():
    outdir = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "maps"))
    for key, fn in LAYOUTS.items():
        m = fn()
        sketch(m, os.path.join(outdir, "sketch", key + ".png"))
        mask(m, os.path.join(outdir, "mask", key + ".png"))
        p = m.write(os.path.join(outdir, "json"), "Art/Maps/" + key)
        print(f"{key}: {p}  colliders={len(m.blocked_rects())}")


if __name__ == "__main__":
    main()

