"""Minimal ComfyUI API client: queue an SDXL txt2img job and pull the PNG back.

Usage:
    python comfy_gen.py --prompt "..." --neg "..." --w 1216 --h 704 \
        --steps 28 --cfg 6 --seed 123 --ckpt animagine --out out/foo.png
"""
import argparse
import json
import os
import sys
import time
import urllib.parse
import urllib.request
import uuid

SERVER = os.environ.get("COMFY_SERVER", "http://127.0.0.1:8188")

CKPTS = {
    "animagine": "animagine-xl-4.0.safetensors",
    "illustrious": "obsessionIllustrious_vPredV20.safetensors",
}


def _post(path, payload):
    req = urllib.request.Request(
        SERVER + path,
        data=json.dumps(payload).encode("utf-8"),
        headers={"Content-Type": "application/json"},
    )
    with urllib.request.urlopen(req, timeout=60) as r:
        return json.loads(r.read().decode("utf-8"))


def _get(path):
    with urllib.request.urlopen(SERVER + path, timeout=60) as r:
        return json.loads(r.read().decode("utf-8"))


def build(prompt, neg, w, h, steps, cfg, seed, ckpt, sampler="dpmpp_2m", scheduler="karras"):
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": ckpt}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"text": prompt, "clip": ["1", 1]}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"text": neg, "clip": ["1", 1]}},
        "4": {"class_type": "EmptyLatentImage", "inputs": {"width": w, "height": h, "batch_size": 1}},
        "5": {
            "class_type": "KSampler",
            "inputs": {
                "model": ["1", 0],
                "positive": ["2", 0],
                "negative": ["3", 0],
                "latent_image": ["4", 0],
                "seed": seed,
                "steps": steps,
                "cfg": cfg,
                "sampler_name": sampler,
                "scheduler": scheduler,
                "denoise": 1.0,
            },
        },
        "6": {"class_type": "VAEDecode", "inputs": {"samples": ["5", 0], "vae": ["1", 2]}},
        "7": {"class_type": "SaveImage", "inputs": {"images": ["6", 0], "filename_prefix": "ustc"}},
        "8": {"class_type": "PreviewImage", "inputs": {"images": ["6", 0]}},
    }


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--prompt", required=True)
    ap.add_argument("--neg", default="")
    ap.add_argument("--w", type=int, default=1216)
    ap.add_argument("--h", type=int, default=704)
    ap.add_argument("--steps", type=int, default=28)
    ap.add_argument("--cfg", type=float, default=6.0)
    ap.add_argument("--seed", type=int, default=0)
    ap.add_argument("--ckpt", default="animagine")
    ap.add_argument("--sampler", default="dpmpp_2m")
    ap.add_argument("--scheduler", default="karras")
    ap.add_argument("--out", required=True)
    a = ap.parse_args()

    seed = a.seed if a.seed else int(uuid.uuid4().int % 2**31)
    wf = build(a.prompt, a.neg, a.w, a.h, a.steps, a.cfg, seed,
               CKPTS.get(a.ckpt, a.ckpt), a.sampler, a.scheduler)

    t0 = time.time()
    pid = _post("/prompt", {"prompt": wf, "client_id": "dsh-" + uuid.uuid4().hex[:8]})["prompt_id"]
    print(f"[gen] queued {pid} seed={seed} {a.w}x{a.h}", flush=True)

    while True:
        hist = _get("/history/" + pid)
        if pid in hist:
            entry = hist[pid]
            status = entry.get("status", {})
            if status.get("status_str") == "error":
                print(json.dumps(status)[:2000], flush=True)
                sys.exit(2)
            outs = entry.get("outputs", {})
            imgs = []
            for node in outs.values():
                imgs.extend(node.get("images", []))
            if not imgs:
                print("no images in history", flush=True)
                sys.exit(3)
            img = imgs[-1]
            q = urllib.parse.urlencode({
                "filename": img["filename"],
                "subfolder": img.get("subfolder", ""),
                "type": img.get("type", "output"),
            })
            data = urllib.request.urlopen(SERVER + "/view?" + q, timeout=120).read()
            os.makedirs(os.path.dirname(os.path.abspath(a.out)), exist_ok=True)
            with open(a.out, "wb") as f:
                f.write(data)
            print(f"[gen] saved {a.out} ({len(data)//1024} KB) in {time.time()-t0:.1f}s", flush=True)
            print(json.dumps({"file": a.out, "seed": seed}))
            return
        if time.time() - t0 > 900:
            print("timeout", flush=True)
            sys.exit(4)
        time.sleep(2)


if __name__ == "__main__":
    main()
