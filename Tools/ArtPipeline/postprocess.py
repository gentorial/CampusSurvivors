#!/usr/bin/env python
# -*- coding: utf-8 -*-
r"""
postprocess.py —— 把 ComfyUI 的白底图处理成 Unity 能直接用的精灵

【做了什么】
  白底 -> 透明 -> 裁到内容 -> 统一尺寸 -> 可选描边 -> 输出

【为什么不用 AI 去背】
  你的图是「纯白背景 + 卡通主体」，用 flood fill 从四边灌水就够，
  不用跑 BiRefNet（那玩意儿每个模型要单独下 1-2GB，还容易把描边吃掉）。
  真遇到复杂背景再开 --birefnet 那条路。

【用法】
  # 处理 out/ 下全部，输出到 Assets/Art/Generated
  python postprocess.py

  # 只处理某个前缀
  python postprocess.py --prefix weapon_,enemy_

  # 加 2px 深色描边 + 输出 256
  python postprocess.py --outline 2 --size 256

  # 预览结果拼成一张大图
  python postprocess.py --contact-sheet
"""

import os
import re
import sys
import glob
import argparse

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_IN = os.path.join(HERE, "out")
DEFAULT_OUT = os.path.join(HERE, "processed")


# ---------------------------------------------------------------- 白底 -> 透明


def remove_white_bg(im, thresh=38):
    """
    从四边 flood fill 白色，再转成 alpha。
    thresh 是颜色容差：纯白背景设 30-45 比较稳；
    背景有轻微渐变就调大，但别超过 60，否则会吃掉浅色主体。
    """
    rgb = im.convert("RGB")
    w, h = rgb.size

    # 用「品红」当临时标记色，选它是因为正常画面里几乎不会出现
    marker = (255, 0, 255)

    # 四边都要灌：有的图主体贴边，只灌一个角会漏
    seeds = [
        (0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1),
        (w // 2, 0), (w // 2, h - 1), (0, h // 2), (w - 1, h // 2),
    ]
    for xy in seeds:
        try:
            ImageDraw.floodfill(rgb, xy, marker, thresh=thresh)
        except Exception:
            pass

    arr = np.array(rgb)
    is_bg = (arr[:, :, 0] >= 250) & (arr[:, :, 1] <= 5) & (arr[:, :, 2] >= 250)

    alpha = np.where(is_bg, 0, 255).astype(np.uint8)

    # 1px 羽化，去掉锯齿
    a_img = Image.fromarray(alpha, "L").filter(ImageFilter.GaussianBlur(0.6))
    alpha = np.array(a_img)

    out = im.convert("RGBA")
    out.putalpha(Image.fromarray(alpha, "L"))
    return out


# ---------------------------------------------------------------- 裁切 + 居中缩放


def crop_and_fit(im, size, padding_ratio=0.08, outline=0):
    """裁到 alpha 包围盒，等比缩放进 size×size，居中留白"""
    if outline > 0:
        im = add_outline(im, outline)

    bbox = im.getbbox()  # 基于 alpha
    if bbox is None:
        return None

    im = im.crop(bbox)

    pad = int(size * padding_ratio)
    inner = max(1, size - pad * 2)

    w, h = im.size
    scale = min(inner / w, inner / h)
    nw, nh = max(1, int(round(w * scale))), max(1, int(round(h * scale)))
    im = im.resize((nw, nh), Image.LANCZOS)

    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    canvas.paste(im, ((size - nw) // 2, (size - nh) // 2), im)
    return canvas


def add_outline(im, px, color=(20, 20, 28, 255)):
    """
    基于 alpha 膨胀画外描边。
    比让 AI 画描边稳得多：AI 的描边粗细不匀、还会断。
    """
    alpha = im.getchannel("A")
    grow = alpha.filter(ImageFilter.MaxFilter(px * 2 + 1))
    edge = Image.new("RGBA", im.size, color)
    edge.putalpha(grow)

    out = Image.new("RGBA", im.size, (0, 0, 0, 0))
    out.alpha_composite(edge)
    out.alpha_composite(im)
    return out


# ---------------------------------------------------------------- 总图


def contact_sheet(files, out_path, cols=6, cell=192):
    """拼一张缩略图总览，挑图时一张图看完，比翻文件夹快十倍"""
    if not files:
        return

    rows = (len(files) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * cell, rows * cell), (28, 28, 32))

    for i, p in enumerate(files):
        try:
            im = Image.open(p).convert("RGBA")
        except Exception:
            continue
        im.thumbnail((cell - 12, cell - 12), Image.LANCZOS)
        x = (i % cols) * cell + (cell - im.width) // 2
        y = (i // cols) * cell + (cell - im.height) // 2
        sheet.paste(im, (x, y), im)

    sheet.save(out_path, quality=90)
    print(f"[i] 总览图: {out_path}  ({len(files)} 张)")


# ---------------------------------------------------------------- main


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--in", dest="in_dir", default=DEFAULT_IN)
    ap.add_argument("--out", dest="out_dir", default=DEFAULT_OUT)
    ap.add_argument("--prefix", default="", help="只处理这些前缀，逗号分隔")
    ap.add_argument("--size", type=int, default=0, help="输出边长，0=保持原尺寸")
    ap.add_argument("--outline", type=int, default=0, help="描边像素，0=不描")
    ap.add_argument("--thresh", type=int, default=38, help="白底容差")
    ap.add_argument("--contact-sheet", action="store_true")
    ap.add_argument("--contact-out", default="")
    args = ap.parse_args()

    files = sorted(glob.glob(os.path.join(args.in_dir, "*.png")))
    if args.prefix:
        prefixes = [p.strip() for p in args.prefix.split(",") if p.strip()]
        files = [f for f in files if any(os.path.basename(f).startswith(p) for p in prefixes)]

    if not files:
        print(f"[x] {args.in_dir} 下没找到 png")
        return

    os.makedirs(args.out_dir, exist_ok=True)
    done = 0

    for f in files:
        name = os.path.splitext(os.path.basename(f))[0]
        try:
            im = Image.open(f)
            before = im.size

            im = remove_white_bg(im, args.thresh)

            size = args.size or max(before)
            out = crop_and_fit(im, size, outline=args.outline)
            if out is None:
                print(f"[!] {name}: 全是背景，跳过")
                continue

            dst = os.path.join(args.out_dir, name + ".png")
            out.save(dst)
            done += 1
            print(f"[{done}/{len(files)}] {name}  {before[0]}x{before[1]} -> {size}x{size}")
        except Exception as e:  # noqa: BLE001
            print(f"[!] {name}: {e}")

    print(f"\n[✓] {done} 张 -> {args.out_dir}")

    if args.contact_sheet:
        out_png = args.contact_out or os.path.join(args.out_dir, "_contact_sheet.jpg")
        contact_sheet(
            sorted(glob.glob(os.path.join(args.out_dir, "*.png"))),
            out_png,
        )


if __name__ == "__main__":
    main()
