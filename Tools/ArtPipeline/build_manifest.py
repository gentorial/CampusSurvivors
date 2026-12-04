# -*- coding: utf-8 -*-
r"""
build_manifest.py —— 扫描 Unity/团结 工程的 .asset，生成 AI 美术批量表格 (assets.csv)

【为什么要有这一步】
  手写 64 个天赋节点 + 24 个配件的 id 是纯浪费生命。
  工程里 .asset 已经存了所有 id 和中文名，直接读出来，
  你只需要在 CSV 的 subject 列填「这东西长什么样」。

【注意：团结引擎的坑】
  团结引擎 .meta 的 guid 是 56 字符 base64，但 .asset 的 m_Script
  还是旧式 32 位 hex，两者对不上。所以这里不靠 guid 识别类型，
  而是靠**字段名**（itemId / partId / enemyId / skillId / coreType / weaponId）。
  这套判定不依赖引擎版本，稳。

【用法】
  <ComfyUI 自带 python> Tools/ArtPipeline/build_manifest.py --force

【输出列】
  category   素材类别（决定文件名前缀 + Unity 绑定目标）
  asset_id   对应 .asset 里的 id（绑定用的唯一键）
  asset_path 源资产相对路径
  display_name 中文名（自动从 \uXXXX 解码）
  subject    英文主体描述（生成的核心 prompt）
  style      风格补充词（留空用 art_bible 里的默认）
  negative   额外负面词（可留空）
  size       生成尺寸（留空用类别默认）
  seed       固定种子（留空=随机，填了可复现）
  bg         背景模式：white / transparent
  status     pending / done / approved / rejected（脚本只处理 pending）
  note       备注
"""

import os
import re
import csv
import sys
import argparse

sys.stdout.reconfigure(encoding="utf-8", errors="replace")
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from name_en import NAME_EN  # noqa: E402

ROOT = r"D:\unity\CampusSurvivors"
ASSETS = os.path.join(ROOT, "Assets")
DATA = os.path.join(ASSETS, "Data")
OUT_DIR = os.path.join(ROOT, "Tools", "ArtPipeline")

# ---------------------------------------------------------------- 工具


def read_text(path):
    with open(path, "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def unescape(s):
    r"""Unity YAML 里的 "\u8D85\u91CD" -> 超重；也处理 \xNN"""
    s = s.strip()
    if s.startswith('"') and s.endswith('"') and len(s) >= 2:
        s = s[1:-1]
    return re.sub(
        r"\\u([0-9a-fA-F]{4})|\\x([0-9a-fA-F]{2})",
        lambda m: chr(int(m.group(1) or m.group(2), 16)),
        s,
    )


def scalar(text, key):
    """取顶层标量字段：'  weaponId: A_01'"""
    m = re.search(rf"^  {re.escape(key)}:\s*(.+?)\s*$", text, re.M)
    return unescape(m.group(1)) if m else ""


def int_field(text, key, default=0):
    v = scalar(text, key)
    try:
        return int(v)
    except Exception:
        return default


# ---------------------------------------------------------------- 类型识别（靠字段名）

def detect_kind(text):
    # 顺序不能乱：ShopItemConfig 同时有 weaponId/partId 字段，必须先测 itemId
    if re.search(r"^  itemId:", text, re.M):
        return "ShopItemConfig"
    if re.search(r"^  partId:", text, re.M):
        return "WeaponPartConfig"
    if re.search(r"^  enemyId:", text, re.M):
        return "EnemyConfig"
    if re.search(r"^  skillId:", text, re.M):
        return "SkillConfig"
    if re.search(r"^  coreType:", text, re.M):
        return "TalentTreeConfig"
    if re.search(r"^  weaponId:", text, re.M):
        return "WeaponConfig"
    return ""


# ---------------------------------------------------------------- 采集

WEAPON_TYPE = {0: "Melee", 1: "Barrage", 2: "Pierce", 3: "Ground"}
ENEMY_RANK = {0: "Normal", 1: "Elite", 2: "Boss"}
SKILL_SHAPE = {
    0: "Projectile", 1: "Dash", 2: "Cone",
    3: "GroundSpike", 4: "PoisonPool", 5: "Summon",
}
RARITY = {0: "Common", 1: "Rare", 2: "Epic", 3: "Legendary"}
CORE_TYPE = {0: "Frost", 1: "Fire", 2: "Poison", 3: "Electric"}


def nested_scalar(text, key):
    """节点内部字段是 4 空格缩进，单独一套正则"""
    m = re.search(rf"^\s{{2,}}{re.escape(key)}:\s*(.+?)\s*$", text, re.M)
    return unescape(m.group(1)) if m else ""


def parse_talent_nodes(text):
    """解析 TalentTreeConfig 的 nodes 列表"""
    nodes = []
    blocks = re.split(r"^  - id:\s*", text, flags=re.M)
    for blk in blocks[1:]:
        node_id = blk.split("\n", 1)[0].strip()
        body = "\n" + blk
        tier_raw = nested_scalar(body, "tier").strip()
        nodes.append(
            {
                "id": node_id,
                "name": nested_scalar(body, "displayName"),
                "branch": nested_scalar(body, "branchName"),
                "tier": int(tier_raw) if tier_raw.isdigit() else 1,
            }
        )
    return nodes


def collect_rows():
    rows = []
    seen = set()

    for dirpath, _, files in os.walk(DATA):
        for fname in files:
            if not fname.endswith(".asset"):
                continue
            path = os.path.join(dirpath, fname)
            rel = os.path.relpath(path, ROOT).replace("\\", "/")
            text = read_text(path)
            cls = detect_kind(text)
            if not cls:
                continue

            def add(category, asset_id, name, **kw):
                key = (category, asset_id)
                if not asset_id or key in seen:
                    return
                seen.add(key)
                row = {
                    "category": category,
                    "asset_id": asset_id,
                    "asset_path": rel,
                    "display_name": name,
                    "subject": "",
                    "style": "",
                    "negative": "",
                    "size": "",
                    "seed": "",
                    "bg": "white",
                    "status": "pending",
                    "note": "",
                }
                row.update(kw)
                rows.append(row)

            if cls == "WeaponConfig":
                add("weapon_icon", scalar(text, "weaponId"),
                    scalar(text, "displayName"),
                    note=WEAPON_TYPE.get(int_field(text, "type"), ""))

            elif cls == "EnemyConfig":
                add("enemy", scalar(text, "enemyId"),
                    scalar(text, "displayName"),
                    note=ENEMY_RANK.get(int_field(text, "rank"), ""))

            elif cls == "SkillConfig":
                add("skill_icon", scalar(text, "skillId"),
                    scalar(text, "skillId"),
                    note=SKILL_SHAPE.get(int_field(text, "shape"), ""))

            elif cls == "WeaponPartConfig":
                add("part", scalar(text, "partId"),
                    scalar(text, "displayName"),
                    note=RARITY.get(int_field(text, "rarity"), ""))

            elif cls == "ShopItemConfig":
                add("shop", scalar(text, "itemId"),
                    scalar(text, "displayName"),
                    note=RARITY.get(int_field(text, "rarity"), ""))

            elif cls == "TalentTreeConfig":
                core = CORE_TYPE.get(int_field(text, "coreType"), "")
                add("talent_core", core, scalar(text, "coreName"),
                    note=scalar(text, "faculty"))
                for n in parse_talent_nodes(text):
                    add("talent_node", n["id"], n["name"],
                        note=f"{n['branch']}|T{n['tier']}")

    order = {
        "weapon_icon": 0, "enemy": 1, "talent_core": 2, "talent_node": 3,
        "part": 4, "skill_icon": 5, "shop": 6,
    }
    rows.sort(key=lambda r: (order.get(r["category"], 99), r["asset_id"]))
    return rows


# ---------------------------------------------------------------- 默认可填项

DEFAULT_SUBJECT = {
    "weapon_icon": "a cartoon campus student weapon, {name}",
    "enemy": "a cartoon campus monster creature, {name}",
    "talent_core": "an elemental emblem symbol of {name}",
    "talent_node": "a small talent skill emblem icon representing {name}",
    "part": "a small handheld gadget equipment, {name}",
    "skill_icon": "a magic skill effect icon, {name}",
    "shop": "a shop item, {name}",
}

DEFAULT_SIZE = {
    "weapon_icon": 768,
    "enemy": 768,
    "talent_core": 512,
    "talent_node": 512,
    "part": 512,
    "skill_icon": 512,
    "shop": 512,
}


def fill_defaults(rows):
    missing = []
    for r in rows:
        key = r["display_name"] or r["asset_id"]

        if not r["subject"]:
            if key in NAME_EN:
                r["subject"] = NAME_EN[key]
            else:
                r["subject"] = DEFAULT_SUBJECT[r["category"]].format(name=key)
                # 中文直接塞进 SD 提示词效果极差，标记出来提醒手填英文
                if re.search(r"[\u4e00-\u9fff]", r["subject"]):
                    missing.append(r["asset_id"])

        if not r["size"]:
            r["size"] = str(DEFAULT_SIZE[r["category"]])
    return missing


# ---------------------------------------------------------------- main

FIELDS = [
    "category", "asset_id", "asset_path", "display_name",
    "subject", "style", "negative", "size", "seed", "bg", "status", "note",
]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--force", action="store_true", help="覆盖已存在的 assets.csv")
    ap.add_argument("--out", default=os.path.join(OUT_DIR, "assets.csv"))
    args = ap.parse_args()

    rows = collect_rows()
    missing = fill_defaults(rows)

    out = args.out
    if os.path.exists(out) and not args.force:
        out = out + ".new"

    os.makedirs(os.path.dirname(out), exist_ok=True)
    with open(out, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=FIELDS)
        w.writeheader()
        w.writerows(rows)

    by_cat = {}
    for r in rows:
        by_cat[r["category"]] = by_cat.get(r["category"], 0) + 1

    print(f"[OK] {len(rows)} 行 -> {out}")
    for k, v in sorted(by_cat.items()):
        print(f"     {k:<14} {v}")
    if missing:
        print(f"\n[!] {len(missing)} 条 subject 含中文（直接喂 SD 效果差），建议改成英文：")
        for aid in missing[:40]:
            print("     -", aid)
        if len(missing) > 40:
            print(f"     ... 还有 {len(missing) - 40} 条")


if __name__ == "__main__":
    main()
