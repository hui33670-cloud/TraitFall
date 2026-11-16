#!/usr/bin/env python3
"""Generate pixel-art running hero knight sprites via PixelLab REST API.

Reads PIXELLAB_API_KEY strictly from environment variables or `<repo>/.env`.
Never hardcodes or prints API secrets.
"""

from __future__ import annotations

import argparse
import base64
import collections
import json
import os
import re
import struct
import sys
import urllib.error
import urllib.request
import uuid
import zlib
from pathlib import Path
from typing import Dict, List, Optional, Tuple

import numpy as np


API_V1_BASE = "https://api.pixellab.ai/v1"
API_V2_BASE = "https://api.pixellab.ai/v2"

PIXEL_SPRITE_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 0
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 64
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Standalone
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Android
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: 
    physicsShape: []
    bones: []
    spriteID: {sprite_id}
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def find_repo_root() -> Path:
    here = Path(__file__).resolve()
    for candidate in (here.parent.parent.parent, Path.cwd()):
        if (candidate / "Assets").is_dir():
            return candidate
    return Path.cwd()


def load_api_key(repo_root: Path) -> str:
    env_key = os.environ.get("PIXELLAB_API_KEY", "").strip()
    if env_key:
        return env_key

    dotenv_path = repo_root / ".env"
    if dotenv_path.is_file():
        for raw_line in dotenv_path.read_text(encoding="utf-8", errors="ignore").splitlines():
            line = raw_line.strip()
            if not line or line.startswith("#") or "=" not in line:
                continue
            k, v = line.split("=", 1)
            if k.strip() == "PIXELLAB_API_KEY":
                cleaned = v.strip().strip('"').strip("'")
                if cleaned:
                    return cleaned

    raise RuntimeError(
        "PIXELLAB_API_KEY is not set in environment variables or <repo>/.env. "
        "Please configure PIXELLAB_API_KEY before running."
    )


def http_json(
    method: str,
    url: str,
    api_key: str,
    payload: Optional[dict] = None,
    timeout: int = 120,
) -> dict:
    body = json.dumps(payload).encode("utf-8") if payload is not None else None
    headers = {
        "Authorization": f"Bearer {api_key}",
        "Accept": "application/json",
        "User-Agent": "TraitFall-PixelLabGen/1.0",
    }
    if body is not None:
        headers["Content-Type"] = "application/json"
    req = urllib.request.Request(url, data=body, headers=headers, method=method)
    try:
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            return json.loads(resp.read().decode("utf-8"))
    except urllib.error.HTTPError as exc:
        err_text = exc.read().decode("utf-8", errors="replace")
        raise RuntimeError(f"HTTP {exc.code} {method} {url}: {err_text[:500]}") from exc


def get_balance(api_key: str) -> dict:
    return http_json("GET", f"{API_V2_BASE}/balance", api_key, timeout=20)


def format_balance(bal: dict) -> str:
    sub = bal.get("subscription", {})
    gens = sub.get("generations", "?")
    total = sub.get("total", "?")
    plan = sub.get("plan", "unknown")
    usd = bal.get("credits", {}).get("usd", 0.0)
    return f"plan='{plan}' generations={gens}/{total} usd={usd}"


def decode_png_rgba(png_bytes: bytes) -> np.ndarray:
    if png_bytes[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("Invalid PNG header")
    pos = 8
    w = h = bit_depth = ctype = 0
    idat = bytearray()
    palette: Optional[bytes] = None
    trns: Optional[bytes] = None
    while pos < len(png_bytes):
        ln, tp = struct.unpack(">I4s", png_bytes[pos : pos + 8])
        chunk = png_bytes[pos + 8 : pos + 8 + ln]
        pos += 12 + ln
        if tp == b"IHDR":
            w, h, bit_depth, ctype = struct.unpack(">IIBB", chunk[:10])
        elif tp == b"PLTE":
            palette = chunk
        elif tp == b"tRNS":
            trns = chunk
        elif tp == b"IDAT":
            idat.extend(chunk)
        elif tp == b"IEND":
            break

    if bit_depth != 8:
        raise ValueError(f"Unsupported PNG bit depth: {bit_depth}")

    raw = zlib.decompress(bytes(idat))
    channels = {2: 3, 3: 1, 6: 4}.get(ctype)
    if channels is None:
        raise ValueError(f"Unsupported PNG color type: {ctype}")

    bpp = channels
    stride = 1 + w * bpp
    rgba = np.zeros((h, w, 4), dtype=np.uint8)
    prev = bytearray(w * bpp)

    for y in range(h):
        ft = raw[y * stride]
        row = bytearray(raw[y * stride + 1 : (y + 1) * stride])
        if ft == 1:
            for i in range(bpp, len(row)):
                row[i] = (row[i] + row[i - bpp]) & 0xFF
        elif ft == 2:
            for i in range(len(row)):
                row[i] = (row[i] + prev[i]) & 0xFF
        elif ft == 3:
            for i in range(len(row)):
                a = row[i - bpp] if i >= bpp else 0
                row[i] = (row[i] + ((a + prev[i]) >> 1)) & 0xFF
        elif ft == 4:
            for i in range(len(row)):
                a = row[i - bpp] if i >= bpp else 0
                b_val = prev[i]
                c = prev[i - bpp] if i >= bpp else 0
                p = a + b_val - c
                pa, pb, pc = abs(p - a), abs(p - b_val), abs(p - c)
                pr = a if (pa <= pb and pa <= pc) else (b_val if pb <= pc else c)
                row[i] = (row[i] + pr) & 0xFF
        prev = row

        arr = np.frombuffer(row, dtype=np.uint8)
        if ctype == 6:
            rgba[y] = arr.reshape((w, 4))
        elif ctype == 2:
            rgba[y, :, :3] = arr.reshape((w, 3))
            rgba[y, :, 3] = 255
        elif ctype == 3:
            if palette is None:
                raise ValueError("Missing PLTE chunk for indexed PNG")
            for x in range(w):
                idx = int(arr[x])
                rgba[y, x, 0] = palette[idx * 3]
                rgba[y, x, 1] = palette[idx * 3 + 1]
                rgba[y, x, 2] = palette[idx * 3 + 2]
                rgba[y, x, 3] = trns[idx] if (trns and idx < len(trns)) else 255

    return rgba


def encode_png_rgba(rgba: np.ndarray) -> bytes:
    h, w, ch = rgba.shape
    if ch != 4:
        raise ValueError("Expected HxWx4 RGBA array")

    def make_chunk(chunk_type: bytes, data: bytes) -> bytes:
        body = chunk_type + data
        crc = zlib.crc32(body) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + body + struct.pack(">I", crc)

    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    scanlines = bytearray()
    for y in range(h):
        scanlines.append(0)
        scanlines.extend(rgba[y].tobytes())
    compressed = zlib.compress(bytes(scanlines), level=9)
    return (
        b"\x89PNG\r\n\x1a\n"
        + make_chunk(b"IHDR", ihdr)
        + make_chunk(b"IDAT", compressed)
        + make_chunk(b"IEND", b"")
    )


def flood_remove_corner_bg(rgba: np.ndarray, tol: int = 18) -> np.ndarray:
    h, w, _ = rgba.shape
    out = rgba.copy()
    visited = np.zeros((h, w), dtype=bool)
    corners = [(0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)]
    q: collections.deque[Tuple[int, int]] = collections.deque()

    seed_colors: List[Tuple[int, int, int]] = []
    for cx, cy in corners:
        a = int(out[cy, cx, 3])
        if a > 0:
            seed_colors.append((int(out[cy, cx, 0]), int(out[cy, cx, 1]), int(out[cy, cx, 2])))
            visited[cy, cx] = True
            q.append((cx, cy))

    if not seed_colors:
        return out

    while q:
        x, y = q.popleft()
        out[y, x] = (0, 0, 0, 0)
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < w and 0 <= ny < h and not visited[ny, nx]:
                if int(out[ny, nx, 3]) == 0:
                    visited[ny, nx] = True
                    continue
                r, g, b = int(out[ny, nx, 0]), int(out[ny, nx, 1]), int(out[ny, nx, 2])
                if any(abs(r - sr) + abs(g - sg) + abs(b - sb) <= tol for sr, sg, sb in seed_colors):
                    visited[ny, nx] = True
                    q.append((nx, ny))
    return out


def align_sprite_frame(rgba: np.ndarray, target_foot_y: int = 61) -> np.ndarray:
    cleaned = flood_remove_corner_bg(rgba)
    h, w, _ = cleaned.shape
    ys, xs = np.where(cleaned[:, :, 3] > 10)
    if len(xs) == 0:
        return cleaned

    min_x, max_x = int(xs.min()), int(xs.max())
    min_y, max_y = int(ys.min()), int(ys.max())
    spr_w = max_x - min_x + 1
    spr_h = max_y - min_y + 1

    dst_x = (w - spr_w) // 2
    dst_y = target_foot_y - spr_h + 1
    if dst_y < 0:
        dst_y = 0
    if dst_y + spr_h > h:
        dst_y = max(0, h - spr_h)

    aligned = np.zeros_like(cleaned)
    copy_h = min(spr_h, h - dst_y)
    copy_w = min(spr_w, w - dst_x)
    src_x0 = max(0, min_x)
    src_y0 = max(0, min_y)
    dst_x0 = max(0, dst_x)
    aligned[dst_y : dst_y + copy_h, dst_x0 : dst_x0 + copy_w] = cleaned[
        src_y0 : src_y0 + copy_h, src_x0 : src_x0 + copy_w
    ]
    return aligned


def read_existing_guid(meta_path: Path) -> Optional[str]:
    if not meta_path.is_file():
        return None
    m = re.search(
        r"^\s*guid:\s*([0-9a-fA-F]{32})\s*$",
        meta_path.read_text(encoding="utf-8", errors="ignore"),
        re.MULTILINE,
    )
    return m.group(1).lower() if m else None


def read_existing_sprite_id(meta_path: Path) -> Optional[str]:
    if not meta_path.is_file():
        return None
    m = re.search(
        r"^\s*spriteID:\s*([0-9a-fA-F]{32})\s*$",
        meta_path.read_text(encoding="utf-8", errors="ignore"),
        re.MULTILINE,
    )
    return m.group(1).lower() if m else None


def write_pixel_sprite_meta(png_path: Path) -> None:
    meta_path = Path(str(png_path) + ".meta")
    guid = read_existing_guid(meta_path) or uuid.uuid4().hex
    sprite_id = read_existing_sprite_id(meta_path) or uuid.uuid4().hex
    meta_path.write_text(
        PIXEL_SPRITE_META_TEMPLATE.format(guid=guid, sprite_id=sprite_id),
        encoding="utf-8",
        newline="\n",
    )


def generate_candidates(api_key: str, cfg: dict, candidates_dir: Path) -> None:
    candidates_dir.mkdir(parents=True, exist_ok=True)
    seeds: List[int] = list(cfg.get("candidate_seeds", [101, 202, 303]))
    for idx, seed in enumerate(seeds, start=1):
        payload = {
            "description": cfg["description"],
            "negative_description": cfg.get("negative_description", ""),
            "image_size": cfg["image_size"],
            "text_guidance_scale": cfg.get("text_guidance_scale", 8.5),
            "outline": cfg.get("outline", "single color black outline"),
            "shading": cfg.get("shading", "detailed shading"),
            "detail": cfg.get("detail", "medium detail"),
            "view": cfg.get("view", "side"),
            "direction": cfg.get("direction", "east"),
            "no_background": True,
            "seed": seed,
        }
        resp = http_json("POST", f"{API_V1_BASE}/generate-image-pixflux", api_key, payload, timeout=120)
        raw_png = base64.b64decode(resp["image"]["base64"])
        out_path = candidates_dir / f"candidate_{idx}.png"
        out_path.write_bytes(raw_png)
        rgba = decode_png_rgba(raw_png)
        ys, xs = np.where(rgba[:, :, 3] > 10)
        bbox = f"{int(xs.max()-xs.min()+1)}x{int(ys.max()-ys.min()+1)}" if len(xs) else "empty"
        print(f"[Candidate {idx}] seed={seed} saved={out_path.name} size={rgba.shape[1]}x{rgba.shape[0]} opaque_bbox={bbox}")


def generate_animation(api_key: str, cfg: dict, candidates_dir: Path, resources_runner_dir: Path, candidate_index: int) -> None:
    ref_path = candidates_dir / f"candidate_{candidate_index}.png"
    if not ref_path.is_file():
        raise FileNotFoundError(f"Candidate image not found: {ref_path}")

    ref_b64 = base64.b64encode(ref_path.read_bytes()).decode("ascii")
    payload = {
        "image_size": cfg["image_size"],
        "description": cfg["description"],
        "negative_description": cfg.get("negative_description", ""),
        "action": cfg.get("action", "run"),
        "text_guidance_scale": cfg.get("text_guidance_scale", 8.5),
        "image_guidance_scale": cfg.get("image_guidance_scale", 1.5),
        "n_frames": int(cfg.get("n_frames", 4)),
        "start_frame_index": 0,
        "view": cfg.get("view", "side"),
        "direction": cfg.get("direction", "east"),
        "reference_image": {"type": "base64", "base64": ref_b64},
        "seed": int(cfg.get("candidate_seeds", [101, 202, 303])[candidate_index - 1]),
    }

    resp = http_json("POST", f"{API_V1_BASE}/animate-with-text", api_key, payload, timeout=180)
    images = resp.get("images", [])
    if len(images) < 4:
        raise RuntimeError(f"Expected 4 frames from animate-with-text, got {len(images)}")

    candidates_dir.mkdir(parents=True, exist_ok=True)
    resources_runner_dir.mkdir(parents=True, exist_ok=True)

    for i, img_obj in enumerate(images[:4]):
        raw_png = base64.b64decode(img_obj["base64"])
        raw_out = candidates_dir / f"c{candidate_index}_run_frame_{i}.png"
        raw_out.write_bytes(raw_png)

        rgba = decode_png_rgba(raw_png)
        aligned = align_sprite_frame(rgba, target_foot_y=61)
        unity_png = encode_png_rgba(aligned)

        unity_out = resources_runner_dir / f"Loading_Runner_{i}.png"
        unity_out.write_bytes(unity_png)
        write_pixel_sprite_meta(unity_out)

        ys, xs = np.where(aligned[:, :, 3] > 10)
        bbox = f"x=[{int(xs.min())}..{int(xs.max())}] y=[{int(ys.min())}..{int(ys.max())}]" if len(xs) else "empty"
        print(f"[Frame {i}] saved={unity_out.name} {bbox}")


def main() -> int:
    parser = argparse.ArgumentParser(description="Generate loading runner sprites using PixelLab API.")
    parser.add_argument("--step", choices=("candidates", "animate"), required=True)
    parser.add_argument("--candidate", type=int, default=1, help="Candidate index (1..3) for --step animate")
    args = parser.parse_args()

    repo_root = find_repo_root()
    script_dir = Path(__file__).resolve().parent
    prompt_path = script_dir / "loading_runner_prompt.json"
    cfg = json.loads(prompt_path.read_text(encoding="utf-8"))

    candidates_dir = script_dir / "Candidates"
    resources_runner_dir = repo_root / "Assets" / "Resources" / "UI" / "LoadingRunner"

    api_key = load_api_key(repo_root)
    bal_before = get_balance(api_key)
    print(f"[Balance Before] {format_balance(bal_before)}")

    if args.step == "candidates":
        generate_candidates(api_key, cfg, candidates_dir)
    elif args.step == "animate":
        generate_animation(api_key, cfg, candidates_dir, resources_runner_dir, args.candidate)

    bal_after = get_balance(api_key)
    print(f"[Balance After]  {format_balance(bal_after)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
