# -*- coding: utf-8 -*-
r"""
map_concept.py —— 校园地图概念图生成（一次性试验脚本）

【用途】
  在做正式 tile 之前，先用 4 个变体快速定「视角 + 风格」，
  避免 tile 都画完了才发现方向错了。

【试的四张】
  m01  3/4 俯视 + 像素风（你选的方向）
  m02  纯俯视 + 像素风（方位最准）
  m03  等距 + 像素风（你参考图那种）
  m04  3/4 俯视 + 高清插画（像素化前的原始素材）

【用法】
  <ComfyUI python> map_concept.py
"""

import os
import sys
import time
import random

sys.stdout.reconfigure(encoding="utf-8", errors="replace")
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import art_bible          # noqa: E402
import comfy_batch        # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "out", "map")
HOST = "http://127.0.0.1:8189"

# 地图是全景，负面词不能用「busy background」那种，否则会把场景压扁
NEG = (
    "text, letters, watermark, signature, ui, frame, border, "
    "blurry, lowres, bad anatomy, humans, people, characters, "
    "photorealistic, 3d render, dark, gloomy"
)

# 核心区域：眼镜湖 + 樱花大道 + 教一楼
SCENE = (
    "a small Chinese university campus courtyard in spring, "
    "a pond split into two by a narrow stone path, rows of pink cherry blossom trees, "
    "a green-roofed Chinese pavilion by the water, a red brick teaching building on the right, "
    "green lawn, stone bridge, warm hanging lanterns, soft afternoon sunlight"
)

PROMPTS = [
    (
        "m01_threequarter_pixel",
        f"masterpiece, best quality, pixel art, 16-bit, top-down 3/4 view game map, {SCENE}, "
        "crisp pixel edges, limited color palette, detailed",
    ),
    (
        "m02_topdown_pixel",
        f"masterpiece, best quality, pixel art, 16-bit, top-down view game map, {SCENE}, "
        "crisp pixel edges, limited color palette, detailed",
    ),
    (
        "m03_isometric_pixel",
        f"masterpiece, best quality, pixel art, 16-bit, isometric view game map, {SCENE}, "
        "crisp pixel edges, limited color palette, detailed",
    ),
    (
        "m04_threequarter_hd",
        f"masterpiece, best quality, high detail illustration, top-down 3/4 view game map, {SCENE}, "
        "clean shapes, flat colors, clear outlines, detailed",
    ),
]


def main():
    os.makedirs(OUT, exist_ok=True)
    client = comfy_batch.Comfy(HOST)
    client.ping()

    for name, prompt in PROMPTS:
        dest = os.path.join(OUT, name + ".png")
        if os.path.exists(dest):
            print(f"[skip] {name}")
            continue

        seed = random.randint(0, comfy_batch.MAX_SEED)
        t0 = time.time()

        wf = comfy_batch.build_workflow(
            prompt, NEG, seed, 1024, 1024, f"campus_map/{name}",
            cfg=6.0, steps=30,
        )

        pid = client.submit(wf)
        outputs = client.wait(pid, timeout=600)
        images = outputs.get("8", {}).get("images") or []
        if not images:
            print(f"[!] {name} 无输出")
            continue

        size = client.download(images[0], dest)
        print(f"[ok] {name}  {time.time() - t0:.1f}s  {size / 1024:.0f}KB")


if __name__ == "__main__":
    main()
