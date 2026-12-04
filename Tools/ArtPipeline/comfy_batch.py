#!/usr/bin/env python
# -*- coding: utf-8 -*-
r"""
comfy_batch.py —— 按 assets.csv 批量生成美术图

【它做了什么】
  读 CSV -> 逐行拼 prompt -> 提交 ComfyUI -> 等待 -> 下载 -> 回写 CSV 的 status/seed

【为什么逐张提交而不是一股脑塞队列】
  ComfyUI 重启 = 队列清空。139 张卡在第 100 张时全丢，是新手最常踩的坑。
  这里一张完成才处理下一张，任何时候 Ctrl+C 都能接着跑。

【用法】
  # 先试 3 张看风格
  python comfy_batch.py --limit 3

  # 只跑武器图标
  python comfy_batch.py --only weapon_icon

  # 只跑指定 id
  python comfy_batch.py --only A_01,B_01,Enemy_A_001

  # 全部重跑（忽略 status）
  python comfy_batch.py --all

  # 只看 prompt 不生成
  python comfy_batch.py --dry-run --limit 5
"""

import os
import sys
import csv
import time
import json
import random
import argparse
import urllib.parse

import requests

sys.stdout.reconfigure(encoding="utf-8", errors="replace")
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import art_bible  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_CSV = os.path.join(HERE, "assets.csv")
DEFAULT_OUT = os.path.join(HERE, "out")
DEFAULT_HOST = "http://127.0.0.1:8189"

MAX_SEED = 2 ** 32 - 1


# ---------------------------------------------------------------- ComfyUI 客户端


class Comfy:
    def __init__(self, host):
        self.host = host.rstrip("/")
        self.s = requests.Session()

    def _get(self, path, **kw):
        return self.s.get(self.host + path, timeout=kw.pop("timeout", 30), **kw)

    def ping(self):
        try:
            r = self._get("/system_stats", timeout=5)
            r.raise_for_status()
            return r.json()
        except Exception as e:  # noqa: BLE001
            raise SystemExit(
                f"[x] 连不上 ComfyUI: {self.host}\n"
                f"    确认绘世启动器已开、端口是 8189。原始错误: {e}"
            )

    def submit(self, workflow):
        r = self.s.post(
            self.host + "/prompt",
            json={"prompt": workflow, "client_id": "campus-art-pipeline"},
            timeout=60,
        )
        if r.status_code != 200:
            raise RuntimeError(f"提交失败 {r.status_code}: {r.text[:800]}")
        data = r.json()
        if data.get("node_errors"):
            raise RuntimeError(f"节点报错: {json.dumps(data['node_errors'], ensure_ascii=False)[:1200]}")
        return data["prompt_id"]

    def wait(self, prompt_id, timeout=600, poll=1.5):
        deadline = time.time() + timeout
        while time.time() < deadline:
            try:
                h = self._get(f"/history/{prompt_id}", timeout=20).json()
            except Exception:
                time.sleep(poll)
                continue

            if prompt_id in h:
                entry = h[prompt_id]
                status = entry.get("status", {})
                if status.get("status_str") == "error":
                    raise RuntimeError(
                        "执行出错: "
                        + json.dumps(status.get("messages", []), ensure_ascii=False)[:1200]
                    )
                if entry.get("outputs"):
                    return entry["outputs"]
            time.sleep(poll)
        raise TimeoutError(f"等待 {prompt_id} 超时 ({timeout}s)")

    def download(self, image_info, dest):
        q = urllib.parse.urlencode(
            {
                "filename": image_info["filename"],
                "subfolder": image_info.get("subfolder", ""),
                "type": image_info.get("type", "output"),
            }
        )
        r = self._get(f"/view?{q}", timeout=120)
        r.raise_for_status()
        os.makedirs(os.path.dirname(dest), exist_ok=True)
        with open(dest, "wb") as f:
            f.write(r.content)
        return len(r.content)


# ---------------------------------------------------------------- workflow


def build_workflow(positive, negative, seed, width, height, prefix,
                   cfg=None, steps=None, sampler=None, scheduler=None, sampling=None,
                   ckpt=None):
    """SDXL 最小工作流（不依赖你手动导出 API JSON）"""
    cfg = art_bible.CFG if cfg is None else cfg
    steps = art_bible.STEPS if steps is None else steps
    sampler = art_bible.SAMPLER if sampler is None else sampler
    scheduler = art_bible.SCHEDULER if scheduler is None else scheduler
    sampling = art_bible.SAMPLING if sampling is None else sampling
    ckpt = art_bible.CHECKPOINT if ckpt is None else ckpt

    model_link = ["1", 0]

    wf = {
        "1": {
            "class_type": "CheckpointLoaderSimple",
            "inputs": {"ckpt_name": ckpt},
        },
        "2": {
            "class_type": "CLIPTextEncode",
            "inputs": {"text": positive, "clip": ["1", 1]},
        },
        "3": {
            "class_type": "CLIPTextEncode",
            "inputs": {"text": negative, "clip": ["1", 1]},
        },
        "4": {
            "class_type": "EmptyLatentImage",
            "inputs": {"width": width, "height": height, "batch_size": 1},
        },
        "6": {
            "class_type": "KSampler",
            "inputs": {
                "model": model_link,
                "seed": seed,
                "steps": steps,
                "cfg": cfg,
                "sampler_name": sampler,
                "scheduler": scheduler,
                "positive": ["2", 0],
                "negative": ["3", 0],
                "latent_image": ["4", 0],
                "denoise": 1.0,
            },
        },
        "7": {
            "class_type": "VAEDecode",
            "inputs": {"samples": ["6", 0], "vae": ["1", 2]},
        },
        "8": {
            "class_type": "SaveImage",
            "inputs": {"images": ["7", 0], "filename_prefix": prefix},
        },
    }

    # 只有显式指定时才插采样方式节点；auto 交给 checkpoint 自己声明
    if sampling in ("v_prediction", "eps"):
        wf["5"] = {
            "class_type": "ModelSamplingDiscrete",
            "inputs": {"model": ["1", 0], "sampling": sampling, "zsnr": False},
        }
        wf["6"]["inputs"]["model"] = ["5", 0]

    return wf


# ---------------------------------------------------------------- CSV


def load_rows(path):
    with open(path, "r", encoding="utf-8-sig", newline="") as f:
        reader = csv.DictReader(f)
        rows = list(reader)
        fields = reader.fieldnames or []
    return rows, fields


def save_rows(path, rows, fields):
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=fields)
        w.writeheader()
        w.writerows(rows)
    os.replace(tmp, path)


# ---------------------------------------------------------------- main


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--csv", default=DEFAULT_CSV)
    ap.add_argument("--host", default=DEFAULT_HOST)
    ap.add_argument("--out", default=DEFAULT_OUT, help="下载目录")
    ap.add_argument("--only", default="", help="类别名或 asset_id，逗号分隔")
    ap.add_argument("--limit", type=int, default=0, help="最多跑几张，0=不限")
    ap.add_argument("--all", action="store_true", help="忽略 status，全部重跑")
    ap.add_argument("--dry-run", action="store_true", help="只打印 prompt")
    ap.add_argument("--timeout", type=int, default=600, help="单张超时秒数")
    ap.add_argument("--retries", type=int, default=2, help="单张失败重试次数")

    # 调参 / 风格试验用
    ap.add_argument("--subject", default="", help="覆盖所有行的 subject（只跑 1 张调风格）")
    ap.add_argument("--cfg", type=float, default=None)
    ap.add_argument("--steps", type=int, default=None)
    ap.add_argument("--sampler", default=None)
    ap.add_argument("--scheduler", default=None)
    ap.add_argument("--sampling", default=None,
                    choices=["auto", "v_prediction", "eps"])
    ap.add_argument("--out-name", default="", help="覆盖输出文件名（单张测试用）")
    ap.add_argument("--reseed", action="store_true", help="忽略 CSV 里的 seed，重新随机")
    ap.add_argument("--ckpt", default=None, help="临时换 checkpoint（不写回 art_bible）")
    args = ap.parse_args()

    rows, fields = load_rows(args.csv)
    if not rows:
        raise SystemExit(f"[x] CSV 是空的: {args.csv}")

    only = [x.strip() for x in args.only.split(",") if x.strip()]

    def wanted(r):
        if only and not (r["category"] in only or r["asset_id"] in only):
            return False
        if args.dry_run:
            return True
        if not args.all and r.get("status", "") in ("done", "approved"):
            return True  # 交给下面跳过
        return True

    picked = []
    skipped = 0
    for r in rows:
        if not wanted(r):
            continue
        if not args.all and not args.dry_run and r.get("status", "") in ("done", "approved"):
            skipped += 1
            continue
        picked.append(r)

    if args.limit:
        picked = picked[: args.limit]

    if not picked:
        print(f"[i] 没有待处理条目（跳过 {skipped} 条已完成）。用 --all 强制重跑。")
        return

    if args.dry_run:
        for r in picked:
            subject = args.subject or r["subject"]
            pos, neg = art_bible.build_prompt(
                r["category"], subject, r.get("style", ""), r.get("negative", "")
            )
            name = args.out_name or art_bible.build_filename(r["category"], r["asset_id"])
            print(f"\n=== {name} ===")
            print("POS:", pos[:400])
            print("NEG:", neg[:200])
        return

    client = Comfy(args.host)
    stats = client.ping()
    dev = (stats.get("devices") or [{}])[0]
    print(f"[i] ComfyUI 就绪 | {dev.get('name', '?')} | "
          f"可用显存 {dev.get('vram_free', 0) / 1024 ** 3:.1f}GB")
    print(f"[i] 待生成 {len(picked)} 张，输出到 {args.out}")
    used_ckpt = args.ckpt or art_bible.CHECKPOINT
    print(f"[i] 模型 {used_ckpt} | sampling={art_bible.SAMPLING} | "
          f"{art_bible.STEPS}步 cfg={art_bible.CFG}\n")

    os.makedirs(args.out, exist_ok=True)
    failed = []
    t_start = time.time()

    for i, r in enumerate(picked, 1):
        name = args.out_name or art_bible.build_filename(r["category"], r["asset_id"])
        dest = os.path.join(args.out, name + ".png")

        if os.path.exists(dest) and not args.all:
            print(f"[{i}/{len(picked)}] {name}  已存在，跳过")
            r["status"] = "done"
            continue

        seed_csv = str(r.get("seed", "")).strip()
        if args.reseed or not seed_csv.isdigit():
            seed = random.randint(0, MAX_SEED)
        else:
            seed = int(seed_csv)
        width = int(r["size"] or art_bible.SIZE_BY_CATEGORY.get(r["category"], 768))
        height = width

        subject = args.subject or r["subject"]
        positive, negative = art_bible.build_prompt(
            r["category"], subject, r.get("style", ""), r.get("negative", "")
        )
        wf = build_workflow(
            positive, negative, seed, width, height, f"campus/{name}",
            cfg=args.cfg, steps=args.steps, sampler=args.sampler,
            scheduler=args.scheduler, sampling=args.sampling, ckpt=args.ckpt,
        )

        t0 = time.time()
        last_err = None
        for attempt in range(args.retries + 1):
            try:
                pid = client.submit(wf)
                outputs = client.wait(pid, timeout=args.timeout)
                images = outputs.get("8", {}).get("images") or []
                if not images:
                    raise RuntimeError("没有输出图片")
                size = client.download(images[0], dest)
                elapsed = time.time() - t0
                print(f"[{i}/{len(picked)}] {name}  {elapsed:5.1f}s  "
                      f"{width}x{height}  {size / 1024:.0f}KB  -> {os.path.basename(dest)}")
                r["status"] = "done"
                r["seed"] = str(seed)
                last_err = None
                break
            except Exception as e:  # noqa: BLE001
                last_err = e
                print(f"[{i}/{len(picked)}] {name}  第 {attempt + 1} 次失败: {e}")
                time.sleep(3)

        if last_err is not None:
            r["status"] = "failed"
            r["note"] = (r.get("note", "") + " | failed").strip(" |")
            failed.append(name)

        # 每张都落盘，防止中途断电丢进度
        save_rows(args.csv, rows, fields)

    total = time.time() - t_start
    done = len(picked) - len(failed)
    print(f"\n[✓] 完成 {done}/{len(picked)}，用时 {total / 60:.1f} 分钟")
    if failed:
        print(f"[!] 失败 {len(failed)} 张: {', '.join(failed)}")
        print("    重跑同一命令会自动跳过已完成的，只补失败项。")
    print(f"[i] CSV 已更新: {args.csv}")
    print(f"[i] 下一步: python postprocess.py")


if __name__ == "__main__":
    main()
