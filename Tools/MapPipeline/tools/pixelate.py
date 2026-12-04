"""Turn a smooth AI illustration into a true pixel-art sprite sheet frame.

Pipeline: crop -> resample to the game's native pixel canvas -> palette
quantisation (with optional Floyd-Steinberg dithering) -> nearest-neighbour
upscale for the preview.

Usage:
  python pixelate.py --src raw/sakura_a.png --out pix/sakura_a.png \
      --base-w 640 --upscale 3 --colors 56 --dither
"""
import argparse
import os
from PIL import Image, ImageEnhance


def crop_to_ratio(im, ratio):
    w, h = im.size
    cur = w / h
    if cur > ratio:
        nw = int(h * ratio)
        x = (w - nw) // 2
        return im.crop((x, 0, x + nw, h))
    nh = int(w / ratio)
    y = (h - nh) // 2
    return im.crop((0, y, w, y + nh))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--base-w", type=int, default=640)
    ap.add_argument("--upscale", type=int, default=1)
    ap.add_argument("--colors", type=int, default=56)
    ap.add_argument("--dither", action="store_true")
    ap.add_argument("--sat", type=float, default=1.12)
    ap.add_argument("--contrast", type=float, default=1.06)
    ap.add_argument("--brightness", type=float, default=1.0)
    ap.add_argument("--ratio", type=float, default=16 / 9)
    ap.add_argument("--native-out", default="", help="extra copy at base resolution (PNG)")
    a = ap.parse_args()

    im = Image.open(a.src).convert("RGB")
    im = crop_to_ratio(im, a.ratio)
    bh = max(1, round(a.base_w / a.ratio))
    small = im.resize((a.base_w, bh), Image.LANCZOS)

    if a.sat != 1.0:
        small = ImageEnhance.Color(small).enhance(a.sat)
    if a.contrast != 1.0:
        small = ImageEnhance.Contrast(small).enhance(a.contrast)
    if a.brightness != 1.0:
        small = ImageEnhance.Brightness(small).enhance(a.brightness)

    dither = Image.FLOYDSTEINBERG if a.dither else Image.NONE
    small = small.quantize(colors=a.colors, method=Image.MEDIANCUT, dither=dither).convert("RGB")

    os.makedirs(os.path.dirname(os.path.abspath(a.out)), exist_ok=True)
    if a.native_out:
        os.makedirs(os.path.dirname(os.path.abspath(a.native_out)), exist_ok=True)
        small.save(a.native_out)

    out = small.resize((a.base_w * a.upscale, bh * a.upscale), Image.NEAREST)
    out.save(a.out)
    print(f"{a.out}  {out.size[0]}x{out.size[1]}  (base {a.base_w}x{bh}, {a.colors} colors)")


if __name__ == "__main__":
    main()
