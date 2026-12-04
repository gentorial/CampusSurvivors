"""给 Unity 地图 PNG 生成 Sprite 导入设置的 .meta（PPU 32 / Point / 不压缩）。"""
import os
import re
import secrets

TEMPLATE = r"D:\unity\CampusSurvivors\Assets\Resources\Tiles\grass_0.png.meta"
MAPS = ["sakura_avenue", "sports_field", "guo_moruo_plaza", "canteen"]
DEST = r"D:\unity\CampusSurvivors\Assets\Resources\Art\Maps"

with open(TEMPLATE, encoding="utf-8") as f:
    base = f.read()

for name in MAPS:
    text = base
    text = re.sub(r"^guid: .*$", "guid: " + secrets.token_hex(16), text, flags=re.M)
    text = text.replace("enableMipMap: 1", "enableMipMap: 0")
    text = text.replace("filterMode: 1", "filterMode: 0")
    text = text.replace("textureFormat: 1\n", "textureFormat: -1\n")
    text = text.replace("spriteMode: 0", "spriteMode: 1")
    text = text.replace("spritePixelsToUnits: 100", "spritePixelsToUnits: 32")
    text = text.replace("alphaIsTransparency: 0", "alphaIsTransparency: 1")
    text = text.replace("textureType: 0", "textureType: 8")
    text = text.replace("textureCompression: 1", "textureCompression: 0")

    path = os.path.join(DEST, name + ".png.meta")
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    print("meta:", path)
