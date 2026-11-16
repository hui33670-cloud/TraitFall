#!/usr/bin/env python3
"""Generate dark-fantasy dungeon SFX and brave hero voice lines via ElevenLabs API.

Reads ELEVENLABS_API_KEY strictly from environment variables or `<repo>/.env`.
Never hardcodes or prints API secrets.
"""

from __future__ import annotations

import argparse
import base64
import json
import math
import os
import re
import shutil
import struct
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid
import wave
from pathlib import Path
from typing import Dict, List, Optional, Tuple


API_BASE = "https://api.elevenlabs.io/v1"
SAMPLE_RATE = 44100
SAMPLE_WIDTH = 2  # 16-bit signed PCM

VOICE_NAME = "Thomas - Young Apprentice Knight"
VOICE_CANDIDATE_SPECS: Dict[str, dict] = {
    "1": {
        "slug": "cand1_warm_tenor",
        "name": "Thomas Cand1 - Warm Tenor",
        "label": "후보 1 (따뜻한 20대 초반 청년 테너 — 진솔하고 부드러운 대화 톤)",
        "description": (
            "A sincere, gentle young Korean male apprentice knight in his early twenties. "
            "Clear, warm light tenor voice with natural conversational pacing, soft steady breath, "
            "and subtle earnest emotion. Calm, respectful, never shouting, never gravelly or robotic."
        ),
    },
    "2": {
        "slug": "cand2_calm_knight",
        "name": "Thomas Cand2 - Calm Knight",
        "label": "후보 2 (차분한 젊은 기사 — 안정적이고 또렷한 RPG 동료 내레이션 톤)",
        "description": (
            "A composed, grounded young Korean male knight in his early twenties. "
            "Smooth, clear light-baritone voice like a Korean RPG companion voice actor, "
            "speaking naturally with thoughtful pauses, quiet confidence, and understated emotion. "
            "Never yelling, never booming."
        ),
    },
    "3": {
        "slug": "cand3_earnest_youth",
        "name": "Thomas Cand3 - Earnest Youth",
        "label": "후보 3 (생동감 있는 청년 모험가 — 안도·긴장·격려 감정이 잘 실리는 톤)",
        "description": (
            "An expressive, earnest young Korean male adventurer in his early twenties. "
            "Natural melodic Korean voice acting with warm relief, slight sighing tension, "
            "and gentle encouragement, crisp modern Seoul articulation at a comfortable indoor speaking volume."
        ),
    },
}
VOICE_DESCRIPTION = VOICE_CANDIDATE_SPECS["1"]["description"]
VOICE_DESIGN_PREVIEW_TEXT = (
    "안녕하세요, 지휘관님. 제 목소리가 잘 들리십니까. "
    "왕실 서고 깊은 곳에서 봉인되어 있던 고대 마법서를 발견했습니다... "
    "휴, 아찔한 추락이었지만 다행히 괜찮습니다. "
    "지휘관님과 함께라면 저 꼭대기까지 무사히 올라갈 수 있습니다."
)

# 감정 그룹별 보이스 세팅 (과장된 고함 방지를 위해 style은 0.14~0.22로 절제)
EMOTION_CALM = {"stability": 0.62, "similarity_boost": 0.78, "style": 0.14, "use_speaker_boost": True}
EMOTION_WARM = {"stability": 0.55, "similarity_boost": 0.80, "style": 0.20, "use_speaker_boost": True}
EMOTION_TENSE = {"stability": 0.50, "similarity_boost": 0.78, "style": 0.22, "use_speaker_boost": True}

VOICE_EMOTION_SETTINGS: Dict[str, dict] = {
    "Vo_Guide_Card0": EMOTION_WARM,
    "Vo_Guide_Card1": EMOTION_WARM,
    "Vo_Guide_Card2": EMOTION_WARM,
    "Vo_Guide_StageClear": EMOTION_WARM,
    "Vo_Intro_Act4": EMOTION_WARM,
    "Vo_Guide_Lava0": EMOTION_TENSE,
    "Vo_Guide_Lava1": EMOTION_TENSE,
    "Vo_Guide_Monster0": EMOTION_TENSE,
    "Vo_Guide_Monster1": EMOTION_TENSE,
    "Vo_Guide_Spike0": EMOTION_TENSE,
    "Vo_Guide_Spike1": EMOTION_TENSE,
    "Vo_Guide_Fall0": EMOTION_TENSE,
    "Vo_Guide_Fall1": EMOTION_TENSE,
    "Vo_Guide_Fall2": EMOTION_TENSE,
    "Vo_Guide_StageStart": EMOTION_CALM,
    "Vo_Guide_Welcome": EMOTION_CALM,
    "Vo_Guide_TutFinish": EMOTION_CALM,
    "Vo_Tut_Ch1": EMOTION_CALM,
    "Vo_Tut_Ch2": EMOTION_CALM,
    "Vo_Tut_Ch3": EMOTION_CALM,
    "Vo_Intro_Act1": EMOTION_CALM,
    "Vo_Intro_Act2": EMOTION_CALM,
    "Vo_Intro_Act3": EMOTION_CALM,
}

VOICE_LINES: Dict[str, str] = {
    "Vo_Guide_Card0": "좋습니다, 지휘관님. 열어주신 길로 바로 나아가겠습니다.",
    "Vo_Guide_Card1": "지휘관님의 마법이군요. 믿고 힘껏 뛰어오르겠습니다.",
    "Vo_Guide_Card2": "든든한 배치입니다. 이 발판을 딛고 올라가 보겠습니다.",
    "Vo_Guide_Lava0": "앗, 용암의 열기가 매섭습니다... 발판을 이어 조심히 건너가겠습니다.",
    "Vo_Guide_Lava1": "휴, 불길이 생각보다 뜨겁군요... 지휘관님, 안전한 길을 열어주십시오.",
    "Vo_Guide_Monster0": "윽, 마물에게 빈틈을 보이고 말았습니다... 움직임을 잘 살피며 다시 노려보겠습니다.",
    "Vo_Guide_Monster1": "마물의 공격이 꽤 날카롭군요. 타이밍을 맞춰 침착하게 넘어가겠습니다.",
    "Vo_Guide_Spike0": "아야... 바닥에 날카로운 가시가 숨어 있었습니다. 다음엔 타이밍을 맞춰 뛰어넘겠습니다.",
    "Vo_Guide_Spike1": "윽, 가시 함정에 스쳤습니다... 발끝을 더 주의하며 나아가겠습니다.",
    "Vo_Guide_Fall0": "휴, 아찔한 추락이었습니다... 다행히 괜찮으니 다시 올라가 보겠습니다.",
    "Vo_Guide_Fall1": "발을 헛디디고 말았군요... 숨을 고르고 다시 도전하겠습니다.",
    "Vo_Guide_Fall2": "아직 포기하기엔 이릅니다. 지휘관님과 함께라면 끝까지 오를 수 있습니다.",
    "Vo_Guide_StageStart": "준비를 마쳤습니다, 지휘관님. 저 꼭대기를 향해 함께 나아가시죠.",
    "Vo_Guide_StageClear": "무사히 골 지점에 도착했습니다. 이끌어주신 덕분입니다, 지휘관님!",
    "Vo_Guide_Welcome": "제 목소리가 들리십니까, 지휘관님. 앞으로 잘 부탁드립니다.",
    "Vo_Guide_TutFinish": "기초 훈련을 모두 마쳤습니다. 이제 본격적으로 던전에 올라가 보겠습니다.",
    "Vo_Tut_Ch1": "방향키나 조이스틱으로 이동하고, 점프 버튼으로 발판을 가볍게 뛰어넘을 수 있습니다.",
    "Vo_Tut_Ch2": "발판 모서리에 닿았을 때 점프 버튼을 한 번 더 누르면, 벽을 짚고 올라설 수 있습니다.",
    "Vo_Tut_Ch3": "아래의 특성 카드를 발판에 놓아주시면, 마법의 힘으로 높은 곳까지 단번에 도약할 수 있습니다.",
    "Vo_Intro_Act1": (
        "왕실 서고 깊은 곳에서 봉인되어 있던 고대 마법서를 발견했습니다. "
        "조심스레 손을 뻗은 그 순간, 눈부신 마력의 빛이 서고를 가득 채웠습니다."
    ),
    "Vo_Intro_Act2": (
        "거센 마력의 소용돌이와 함께 발밑의 바닥이 무너져 내렸고, "
        "저는 아득한 심연의 지하 미궁으로 끝없이 추락하고 말았습니다."
    ),
    "Vo_Intro_Act3": (
        "정신을 차려보니 차가운 절벽과 함정으로 둘러싸인 낯선 던전이었습니다. "
        "막막했지만, 수습 기사로서 이대로 주저앉을 수는 없었습니다."
    ),
    "Vo_Intro_Act4": (
        "바로 그때, 마법서가 은은한 빛을 내며 차원 너머의 지휘관님과 저를 이어주었습니다. "
        "지휘관님의 특성 카드로 제게 길을 열어주십시오. 함께라면 이 미궁을 반드시 빠져나갈 수 있습니다."
    ),
}

# (prompt, duration_seconds, prompt_influence, target_peak, trim_leading_silence)
SFX_SPECS: Dict[str, Tuple[str, float, float, float, bool]] = {
    # UI & System SFX (obsidian / bronze / parchment - grounded, dark-fantasy, non-casual)
    "UI_Click": (
        "Crisp ancient carved obsidian rune stone click with subtle dark bronze latch snap, "
        "short dry weighty dark fantasy dungeon interface button tick, no chime, no slime",
        0.5,
        0.65,
        0.82,
        True,
    ),
    "Open": (
        "Heavy ancient leather-bound grimoire parchment and stone seal unfastening cleanly, "
        "dark fantasy dungeon UI panel open swoosh, crisp warm resonant release",
        0.65,
        0.6,
        0.84,
        True,
    ),
    "ScrollSound": (
        "Heavy carved stone dial detent tick and ancient brass gear click with faint parchment brush, "
        "crisp short dark fantasy stage carousel scroll step",
        0.5,
        0.65,
        0.78,
        True,
    ),
    "StartButton": (
        "Solemn dark fantasy dungeon expedition start sound, heavy iron gate bolt unlocking "
        "followed by a deep heroic knight horn swell and obsidian rumble",
        1.4,
        0.6,
        0.88,
        True,
    ),
    # Renewed Player, Card, & Core Gimmick SFX
    "Player_Jump": (
        "Young armored knight leaping sharply off cold dungeon stone floor, crisp leather and "
        "light chainmail rustle with firm stone push off, athletic medieval action jump",
        0.55,
        0.6,
        0.84,
        True,
    ),
    "Player_DoubleJump": (
        "Agile armored knight mid-air arcane wind burst boost, sharp magical cloak snap and "
        "crisp upward air surge, dark fantasy heroic double jump",
        0.55,
        0.6,
        0.84,
        True,
    ),
    "Player_Land": (
        "Armored knight heavy leather boots landing firmly on solid stone dungeon tile with "
        "brief muted chainmail settle, dry grounded stone impact",
        0.5,
        0.65,
        0.86,
        True,
    ),
    "Player_Climb": (
        "Armored leather gauntlet gripping sturdy iron ladder rung in stone dungeon, "
        "crisp metallic leather grasp climb sound",
        0.5,
        0.65,
        0.80,
        True,
    ),
    "Card_Pick": (
        "Stiff ancient enchanted parchment tarot card sliding swiftly into gloved hand with "
        "faint warm arcane crystal glint, dark fantasy card pick",
        0.5,
        0.65,
        0.82,
        True,
    ),
    "Card_Place": (
        "Enchanted trait rune card slamming firmly onto carved stone slab with deep resonant "
        "arcane seal burst and warm ember hum, dark fantasy spell placement",
        0.75,
        0.65,
        0.86,
        True,
    ),
    "Card_Recall": (
        "Crisp reverse arcane wind pull snatching a parchment rune card back into hand with "
        "subtle dark crystal snap, medieval magic card recall",
        0.55,
        0.65,
        0.82,
        True,
    ),
    "Platform_Step": (
        "Single crisp leather knight boot step tapping firmly on cold dungeon stone floor, "
        "short grounded dry stone footstep",
        0.5,
        0.7,
        0.78,
        True,
    ),
    "Platform_Bounce": (
        "Ancient carved dungeon rune pad discharging forceful arcane kinetic upward thrust, "
        "firm stone resonance and crisp wind surge, NOT cartoonish boing or rubber spring",
        0.75,
        0.65,
        0.88,
        True,
    ),
    "Platform_SuperBounce": (
        "Massive ancient sigil stone pad erupting with powerful heroic arcane shockwave and "
        "surging gale wind launch upward, dark fantasy high leap pad",
        1.1,
        0.65,
        0.90,
        True,
    ),
    "Booster_Launch": (
        "Fierce horizontal arcane wind tunnel blast firing forward with metallic rune ignition "
        "and tearing air rush, dark fantasy dash booster",
        0.9,
        0.65,
        0.88,
        True,
    ),
    "Platform_Teleport": (
        "Mystical dark cavern arcane warp portal shimmer, deep resonant spatial fold chime and "
        "sudden ethereal air displacement, dark fantasy teleport",
        1.0,
        0.6,
        0.86,
        True,
    ),
    "Catapult_Launch": (
        "Heavy medieval timber and iron siege catapult mechanism snapping free with deep taut "
        "rope release and heavy projectile wind rush",
        1.0,
        0.65,
        0.88,
        True,
    ),
    "Lava_Splash": (
        "Scorching molten magma pit erupting with thick heavy lava splash and fierce hissing "
        "steam burst in stone dungeon cavern",
        1.0,
        0.65,
        0.88,
        True,
    ),
    "StageClear": (
        "Heroic dark fantasy dungeon victory fanfare, noble medieval brass horn triumph chord "
        "with shimmering steel ring and warm cathedral resolve",
        2.2,
        0.55,
        0.90,
        True,
    ),
    # New Interactive Dungeon Mechanic & Feedback SFX
    "Card_Deny": (
        "Dull hollow carved stone thud followed by brief dying dark ember fizzle, "
        "solemn invalid action rejection in dark fantasy dungeon, no harsh electronic buzzer",
        0.55,
        0.65,
        0.84,
        True,
    ),
    "Monster_Stomp": (
        "Armored knight heavy decisive boot stomp crushing a shadowy dungeon fiend into "
        "dissolving dark smoke burst, punchy heroic melee defeat impact",
        0.75,
        0.65,
        0.88,
        True,
    ),
    "Checkpoint_Activate": (
        "Ancient iron dungeon brazier igniting with warm roaring flame whoosh followed by a "
        "clear solemn bronze temple chime, hero checkpoint activated",
        1.2,
        0.6,
        0.86,
        True,
    ),
    "Bridge_Slam": (
        "Heavy hewn dungeon stone bridge slab falling and slamming solidly onto stone floor "
        "with deep cavernous thud, grounded realistic stone impact",
        0.85,
        0.65,
        0.88,
        True,
    ),
    "SafetyNet_Bounce": (
        "Heavy enchanted woven rope safety net catching armored weight and snapping upward "
        "with firm wind rebound, grounded medieval net bounce, no squeak",
        0.75,
        0.65,
        0.86,
        True,
    ),
    "Updraft_Wind": (
        "Mystical deep cavern thermal updraft wind surging upward with swirling hollow stone "
        "air current, smooth atmospheric dark fantasy wind burst",
        1.2,
        0.6,
        0.82,
        False,
    ),
    "Magnet_Pull": (
        "Deep vibrating arcane lodestone magnetic pull humming with heavy metallic iron "
        "resonance and focused energy sweep in stone dungeon",
        1.0,
        0.6,
        0.84,
        False,
    ),
    "Platform_Sink": (
        "Heavy dungeon stone slab grinding slowly downward under weight with low deep "
        "stone-on-stone rumble in dark cavern",
        0.9,
        0.65,
        0.84,
        False,
    ),
    "Player_HitSpike": (
        "Sharp cold iron dungeon spike striking knight armor with crisp steel pierce clash "
        "and heavy stone scrape, dark fantasy trap hit",
        0.65,
        0.65,
        0.88,
        True,
    ),
    "Player_HitMonster": (
        "Heavy dark monster claw slam striking iron breastplate with dull armored thud and "
        "brief menacing dungeon fiend snarl",
        0.75,
        0.65,
        0.88,
        True,
    ),
    "Player_Respawn": (
        "Warm arcane restoration wave reforming armored knight at stone checkpoint with crisp "
        "rune chime and resolute breath of wind",
        1.1,
        0.6,
        0.86,
        True,
    ),
}

DEFAULT_SFX_META = """fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: 1
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 0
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
    env_key = os.environ.get("ELEVENLABS_API_KEY", "").strip()
    if env_key:
        return env_key

    dotenv_path = repo_root / ".env"
    if dotenv_path.is_file():
        for raw_line in dotenv_path.read_text(encoding="utf-8", errors="ignore").splitlines():
            line = raw_line.strip()
            if not line or line.startswith("#") or "=" not in line:
                continue
            k, v = line.split("=", 1)
            if k.strip() == "ELEVENLABS_API_KEY":
                cleaned = v.strip().strip('"').strip("'")
                if cleaned:
                    return cleaned

    raise RuntimeError(
        "ELEVENLABS_API_KEY is not set in environment variables or <repo>/.env. "
        "Please configure ELEVENLABS_API_KEY before running."
    )


def http_json(
    method: str,
    url: str,
    api_key: str,
    payload: Optional[dict] = None,
    timeout: int = 90,
) -> dict:
    body = json.dumps(payload).encode("utf-8") if payload is not None else None
    headers = {
        "xi-api-key": api_key,
        "Accept": "application/json",
    }
    if body is not None:
        headers["Content-Type"] = "application/json"
    req = urllib.request.Request(url, data=body, headers=headers, method=method)
    try:
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            return json.loads(resp.read().decode("utf-8"))
    except urllib.error.HTTPError as exc:
        err_text = exc.read().decode("utf-8", errors="replace")
        raise RuntimeError(f"HTTP {exc.code} {method} {url}: {err_text[:400]}") from exc


def http_bytes(
    method: str,
    url: str,
    api_key: str,
    payload: dict,
    timeout: int = 120,
) -> Tuple[bytes, str]:
    body = json.dumps(payload).encode("utf-8")
    headers = {
        "xi-api-key": api_key,
        "Content-Type": "application/json",
    }
    req = urllib.request.Request(url, data=body, headers=headers, method=method)
    try:
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            content_type = resp.headers.get("Content-Type", "")
            return resp.read(), content_type
    except urllib.error.HTTPError as exc:
        err_text = exc.read().decode("utf-8", errors="replace")
        raise RuntimeError(f"HTTP {exc.code} {method} {url}: {err_text[:400]}") from exc


def get_subscription(api_key: str) -> dict:
    return http_json("GET", f"{API_BASE}/user/subscription", api_key)


def request_voice_design_previews(api_key: str, voice_description: str, text: str) -> List[dict]:
    design_payload = {
        "voice_description": voice_description,
        "text": text,
    }
    previews_resp = None
    last_err = None
    for endpoint in (f"{API_BASE}/text-to-voice/design", f"{API_BASE}/text-to-voice/create-previews"):
        try:
            previews_resp = http_json("POST", endpoint, api_key, design_payload, timeout=120)
            if previews_resp and previews_resp.get("previews"):
                return previews_resp["previews"]
        except RuntimeError as exc:
            last_err = exc
    raise RuntimeError(f"Failed to design voice previews: {last_err}")


def save_voice_from_generated_id(api_key: str, voice_name: str, voice_description: str, generated_voice_id: str) -> str:
    save_payload = {
        "voice_name": voice_name,
        "voice_description": voice_description,
        "generated_voice_id": generated_voice_id,
    }
    saved = None
    last_err = None
    for endpoint in (f"{API_BASE}/text-to-voice", f"{API_BASE}/text-to-voice/create-voice-from-preview"):
        try:
            saved = http_json("POST", endpoint, api_key, save_payload, timeout=90)
            if saved.get("voice_id"):
                return saved["voice_id"]
        except RuntimeError as exc:
            last_err = exc
    raise RuntimeError(f"Failed to save designed voice '{voice_name}': {last_err}")


def find_existing_voice_id(api_key: str, voice_name: str) -> Optional[str]:
    voices_resp = http_json("GET", f"{API_BASE}/voices", api_key)
    for voice in voices_resp.get("voices", []):
        if voice.get("name") == voice_name:
            return voice.get("voice_id")
    return None


def preview_voice_candidates(api_key: str, candidates_dir: Path) -> Path:
    candidates_dir.mkdir(parents=True, exist_ok=True)
    meta_records: Dict[str, dict] = {}
    for key, spec in VOICE_CANDIDATE_SPECS.items():
        print(f"[Preview] Generating Voice Design previews for Candidate {key} ({spec['name']})...")
        previews = request_voice_design_previews(api_key, spec["description"], VOICE_DESIGN_PREVIEW_TEXT)
        chosen = previews[0]
        gen_id = chosen["generated_voice_id"]
        b64 = chosen.get("audio_base_64") or chosen.get("audio_base64") or ""
        out_wav = candidates_dir / f"{spec['slug']}.wav"
        if b64:
            raw_bytes = base64.b64decode(b64)
            frames = decode_audio_bytes(raw_bytes, expected_duration=None, default_channels=1)
            frames = trim_silence(frames, trim_lead=True, trim_tail=True, threshold_db=-46.0)
            frames = apply_lowpass(frames, cutoff_hz=13500.0)
            apply_cosine_fades(frames, fade_in_ms=5.0, fade_out_ms=28.0)
            normalize_peak(frames, target_peak=0.84)
            dur, peak = write_wav(out_wav, frames)
            print(f"[Preview]   Candidate {key} saved -> {out_wav} ({dur:.2f}s, peak={peak:.2f})")
        else:
            # Fallback: save temp voice and synthesize sample line if preview did not include audio bytes
            temp_id = save_voice_from_generated_id(api_key, spec["name"], spec["description"], gen_id)
            dur, peak, _ = generate_voice_clip(api_key, temp_id, "Vo_Preview", VOICE_DESIGN_PREVIEW_TEXT, out_wav, write_meta=False)
            print(f"[Preview]   Candidate {key} saved -> {out_wav} ({dur:.2f}s, peak={peak:.2f})")
        meta_records[key] = {
            "slug": spec["slug"],
            "name": spec["name"],
            "label": spec["label"],
            "description": spec["description"],
            "generated_voice_id": gen_id,
            "wav_path": str(out_wav),
        }
        time.sleep(0.2)

    meta_file = candidates_dir / "candidates.json"
    meta_file.write_text(json.dumps(meta_records, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"[Preview] Saved candidate metadata -> {meta_file}")
    return meta_file


def get_or_create_hero_voice(
    api_key: str,
    candidate_key: str = "1",
    explicit_voice_id: str = "",
    candidates_dir: Optional[Path] = None,
) -> str:
    if explicit_voice_id:
        print(f"[Voice] Using explicit --voice-id {explicit_voice_id}")
        return explicit_voice_id

    spec = VOICE_CANDIDATE_SPECS.get(candidate_key, VOICE_CANDIDATE_SPECS["1"])
    target_name = spec["name"]
    existing_id = find_existing_voice_id(api_key, target_name)
    if existing_id:
        print(f"[Voice] Reusing saved voice '{target_name}' ({existing_id})")
        return existing_id

    if candidates_dir is not None:
        meta_file = candidates_dir / "candidates.json"
        if meta_file.is_file():
            try:
                records = json.loads(meta_file.read_text(encoding="utf-8"))
                rec = records.get(candidate_key)
                gen_id = rec.get("generated_voice_id") if rec else None
                if gen_id:
                    print(f"[Voice] Saving preview candidate {candidate_key} ('{target_name}') from generated_voice_id...")
                    vid = save_voice_from_generated_id(api_key, target_name, spec["description"], gen_id)
                    print(f"[Voice] Saved '{target_name}' ({vid})")
                    return vid
            except Exception as exc:
                print(f"[Voice] Cached preview id unavailable ({exc}); designing fresh voice...")

    print(f"[Voice] Creating Voice Design preview for '{target_name}'...")
    previews = request_voice_design_previews(api_key, spec["description"], VOICE_DESIGN_PREVIEW_TEXT)
    generated_id = previews[0]["generated_voice_id"]
    voice_id = save_voice_from_generated_id(api_key, target_name, spec["description"], generated_id)
    print(f"[Voice] Created & saved '{target_name}' ({voice_id})")
    return voice_id


def infer_pcm_channels(raw_pcm: bytes, expected_duration: Optional[float], default_channels: int) -> int:
    if len(raw_pcm) < 4:
        return default_channels
    if expected_duration and expected_duration > 0.0:
        mono_bytes = expected_duration * SAMPLE_RATE * SAMPLE_WIDTH
        stereo_bytes = mono_bytes * 2.0
        mono_err = abs(len(raw_pcm) - mono_bytes) / mono_bytes
        stereo_err = abs(len(raw_pcm) - stereo_bytes) / stereo_bytes
        # If clearly closer to 2ch, use stereo; if clearly closer to 1ch, use mono.
        return 2 if stereo_err < mono_err else 1
    return default_channels


def bytes_to_float_frames(raw_pcm: bytes, channels: int) -> List[List[float]]:
    total_samples = len(raw_pcm) // 2
    usable_samples = (total_samples // channels) * channels
    unpacked = struct.unpack(f"<{usable_samples}h", raw_pcm[: usable_samples * 2])
    if channels == 1:
        return [[s / 32768.0] for s in unpacked]
    return [
        [unpacked[i] / 32768.0, unpacked[i + 1] / 32768.0]
        for i in range(0, usable_samples, 2)
    ]


def apply_lowpass(frames: List[List[float]], cutoff_hz: float) -> List[List[float]]:
    if not frames or cutoff_hz >= SAMPLE_RATE * 0.48:
        return frames
    dt = 1.0 / SAMPLE_RATE
    rc = 1.0 / (2.0 * math.pi * cutoff_hz)
    alpha = dt / (rc + dt)
    channels = len(frames[0])
    state = [0.0] * channels
    out: List[List[float]] = []
    for sample in frames:
        row = []
        for ch in range(channels):
            state[ch] = state[ch] + alpha * (sample[ch] - state[ch])
            row.append(state[ch])
        out.append(row)
    return out


def trim_silence(
    frames: List[List[float]],
    trim_lead: bool,
    trim_tail: bool,
    threshold_db: float = -48.0,
) -> List[List[float]]:
    if len(frames) < 100:
        return frames
    thresh = 10.0 ** (threshold_db / 20.0)
    lead_pad = int(SAMPLE_RATE * 0.004)
    tail_pad = int(SAMPLE_RATE * 0.025)

    start_idx = 0
    if trim_lead:
        for i, sample in enumerate(frames):
            if max(abs(x) for x in sample) > thresh:
                start_idx = max(0, i - lead_pad)
                break

    end_idx = len(frames)
    if trim_tail:
        for i in range(len(frames) - 1, start_idx, -1):
            if max(abs(x) for x in frames[i]) > thresh:
                end_idx = min(len(frames), i + tail_pad)
                break

    if end_idx - start_idx < int(SAMPLE_RATE * 0.06):
        return frames
    return frames[start_idx:end_idx]


def apply_cosine_fades(frames: List[List[float]], fade_in_ms: float, fade_out_ms: float) -> None:
    n = len(frames)
    if n == 0:
        return
    channels = len(frames[0])
    in_len = min(n // 2, int(SAMPLE_RATE * (fade_in_ms / 1000.0)))
    out_len = min(n // 2, int(SAMPLE_RATE * (fade_out_ms / 1000.0)))
    for i in range(in_len):
        gain = 0.5 * (1.0 - math.cos(math.pi * (i + 1) / max(1, in_len)))
        for ch in range(channels):
            frames[i][ch] *= gain
    for i in range(out_len):
        idx = n - 1 - i
        gain = 0.5 * (1.0 - math.cos(math.pi * (i + 1) / max(1, out_len)))
        for ch in range(channels):
            frames[idx][ch] *= gain


def normalize_peak(frames: List[List[float]], target_peak: float) -> float:
    peak = 0.0
    for sample in frames:
        m = max(abs(x) for x in sample)
        if m > peak:
            peak = m
    if peak < 1e-6:
        return 0.0
    scale = target_peak / peak
    channels = len(frames[0])
    for sample in frames:
        for ch in range(channels):
            val = sample[ch] * scale
            if val > 0.999:
                val = 0.999
            elif val < -0.999:
                val = -0.999
            sample[ch] = val
    return target_peak


def write_wav(path: Path, frames: List[List[float]]) -> Tuple[float, float]:
    channels = len(frames[0]) if frames else 1
    flat_ints = []
    peak = 0.0
    for sample in frames:
        for ch in range(channels):
            v = max(-0.9999, min(0.9999, sample[ch]))
            if abs(v) > peak:
                peak = abs(v)
            flat_ints.append(int(round(v * 32767.0)))
    packed = struct.pack(f"<{len(flat_ints)}h", *flat_ints)
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(channels)
        wf.setsampwidth(SAMPLE_WIDTH)
        wf.setframerate(SAMPLE_RATE)
        wf.writeframes(packed)
    duration_sec = len(frames) / float(SAMPLE_RATE)
    return duration_sec, peak


def ensure_sfx_meta(wav_path: Path, preferred_guid: Optional[str] = None) -> None:
    meta_path = wav_path.with_suffix(".wav.meta")
    if meta_path.is_file():
        return
    guid = preferred_guid or uuid.uuid4().hex
    meta_path.write_text(DEFAULT_SFX_META.format(guid=guid), encoding="utf-8", newline="\n")


def read_meta_guid(meta_path: Path) -> Optional[str]:
    if not meta_path.is_file():
        return None
    m = re.search(r"^\s*guid:\s*([0-9a-fA-F]{32})\s*$", meta_path.read_text(encoding="utf-8", errors="ignore"), re.MULTILINE)
    return m.group(1).lower() if m else None


_MP32PCM_EXE_CACHE: Optional[Path] = None


def ensure_mp32pcm_exe() -> Path:
    global _MP32PCM_EXE_CACHE
    if _MP32PCM_EXE_CACHE and _MP32PCM_EXE_CACHE.is_file():
        return _MP32PCM_EXE_CACHE

    exe_path = Path(tempfile.gettempdir()) / "traitfall_mp32pcm.exe"
    cs_path = Path(__file__).resolve().with_name("mp32pcm.cs")
    if exe_path.is_file() and cs_path.is_file() and exe_path.stat().st_mtime >= cs_path.stat().st_mtime:
        _MP32PCM_EXE_CACHE = exe_path
        return exe_path

    if not cs_path.is_file():
        raise RuntimeError(f"Missing MP3 decoder source: {cs_path}")

    csc_candidates = [
        Path(r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"),
        Path(r"C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"),
    ]
    csc = next((p for p in csc_candidates if p.is_file()), None)
    if csc is None:
        raise RuntimeError("Microsoft.NET csc.exe not found to compile mp32pcm.cs")

    subprocess.run(
        [str(csc), "/nologo", "/optimize+", f"/out:{exe_path}", str(cs_path)],
        check=True,
    )
    _MP32PCM_EXE_CACHE = exe_path
    return exe_path


def decode_mp3_bytes_to_pcm_mono(mp3_bytes: bytes) -> bytes:
    exe = ensure_mp32pcm_exe()
    with tempfile.TemporaryDirectory(prefix="tf_aud_") as td:
        in_mp3 = Path(td) / "in.mp3"
        out_pcm = Path(td) / "out.pcm"
        in_mp3.write_bytes(mp3_bytes)
        subprocess.run([str(exe), str(in_mp3), str(out_pcm)], check=True)
        return out_pcm.read_bytes()


def decode_audio_bytes(data: bytes, expected_duration: Optional[float], default_channels: int) -> List[List[float]]:
    if data[:4] == b"RIFF" and data[8:12] == b"WAVE":
        import io
        with wave.open(io.BytesIO(data), "rb") as wf:
            ch = wf.getnchannels()
            raw = wf.readframes(wf.getnframes())
            return bytes_to_float_frames(raw, ch)
    if data[:3] == b"ID3" or (len(data) >= 2 and data[0] == 0xFF and (data[1] & 0xE0) == 0xE0):
        pcm_mono = decode_mp3_bytes_to_pcm_mono(data)
        return bytes_to_float_frames(pcm_mono, 1)
    channels = infer_pcm_channels(data, expected_duration, default_channels)
    return bytes_to_float_frames(data, channels)


def request_audio_with_format_fallback(url_base: str, api_key: str, payload: dict) -> bytes:
    last_err: Optional[Exception] = None
    for fmt in ("mp3_44100_192", "mp3_44100_128", ""):
        url = f"{url_base}?output_format={fmt}" if fmt else url_base
        try:
            raw_bytes, _ = http_bytes("POST", url, api_key, payload, timeout=120)
            return raw_bytes
        except RuntimeError as exc:
            last_err = exc
            msg = str(exc)
            if "output_format" in msg or "403" in msg or "422" in msg:
                continue
            raise
    raise RuntimeError(f"Audio request failed for {url_base}: {last_err}")


def generate_voice_clip(
    api_key: str,
    voice_id: str,
    clip_name: str,
    text: str,
    out_path: Path,
    write_meta: bool = True,
) -> Tuple[float, float, int]:
    emotion = VOICE_EMOTION_SETTINGS.get(clip_name, EMOTION_CALM)
    payload = {
        "text": text,
        "model_id": "eleven_multilingual_v2",
        "voice_settings": emotion,
    }
    raw_bytes = request_audio_with_format_fallback(
        f"{API_BASE}/text-to-speech/{voice_id}",
        api_key,
        payload,
    )
    frames = decode_audio_bytes(raw_bytes, expected_duration=None, default_channels=1)
    frames = trim_silence(frames, trim_lead=True, trim_tail=True, threshold_db=-46.0)
    frames = apply_lowpass(frames, cutoff_hz=13500.0)
    apply_cosine_fades(frames, fade_in_ms=5.0, fade_out_ms=28.0)
    normalize_peak(frames, target_peak=0.84)
    dur, peak = write_wav(out_path, frames)
    if write_meta:
        ensure_sfx_meta(out_path)
    return dur, peak, len(frames[0])


def generate_sfx_clip(
    api_key: str,
    clip_name: str,
    prompt: str,
    duration_seconds: float,
    prompt_influence: float,
    target_peak: float,
    trim_lead: bool,
    out_path: Path,
) -> Tuple[float, float, int]:
    payload = {
        "text": prompt,
        "duration_seconds": duration_seconds,
        "prompt_influence": prompt_influence,
    }
    raw_bytes = request_audio_with_format_fallback(
        f"{API_BASE}/sound-generation",
        api_key,
        payload,
    )
    frames = decode_audio_bytes(raw_bytes, expected_duration=duration_seconds, default_channels=1)
    frames = trim_silence(frames, trim_lead=trim_lead, trim_tail=True, threshold_db=-50.0)
    frames = apply_lowpass(frames, cutoff_hz=13000.0)
    fade_in = 3.0 if trim_lead else 20.0
    apply_cosine_fades(frames, fade_in_ms=fade_in, fade_out_ms=32.0)
    normalize_peak(frames, target_peak=target_peak)
    dur, peak = write_wav(out_path, frames)
    ensure_sfx_meta(out_path)
    return dur, peak, len(frames[0])


def cleanup_legacy_mp3(sounds_dir: Path, stem: str) -> None:
    mp3_path = sounds_dir / f"{stem}.mp3"
    mp3_meta_path = sounds_dir / f"{stem}.mp3.meta"
    wav_path = sounds_dir / f"{stem}.wav"
    if wav_path.is_file() and not wav_path.with_suffix(".wav.meta").is_file():
        migrated_guid = read_meta_guid(mp3_meta_path)
        ensure_sfx_meta(wav_path, preferred_guid=migrated_guid)
    if mp3_path.is_file():
        mp3_path.unlink()
        print(f"[Cleanup] Removed legacy {mp3_path.name}")
    if mp3_meta_path.is_file():
        mp3_meta_path.unlink()
        print(f"[Cleanup] Removed legacy {mp3_meta_path.name}")


def sync_bundle_copies(sounds_dir: Path, bundles_sounds_dir: Path) -> None:
    super_bounce = sounds_dir / "Platform_SuperBounce.wav"
    trampoline = sounds_dir / "Platform_Trampoline.wav"
    if super_bounce.is_file():
        shutil.copy2(super_bounce, trampoline)
        ensure_sfx_meta(trampoline)
        print("[Sync] Copied Platform_SuperBounce.wav -> Platform_Trampoline.wav (meta preserved)")

    for ui_name in ("UI_Click.wav", "Open.wav"):
        src = sounds_dir / ui_name
        dst = bundles_sounds_dir / ui_name
        if src.is_file() and dst.parent.is_dir():
            shutil.copy2(src, dst)
            print(f"[Sync] Copied {ui_name} -> Assets/0_Common/1_LocalBundles/Sounds/{ui_name} (meta preserved)")


def main() -> int:
    parser = argparse.ArgumentParser(description="Generate dungeon SFX & young knight voice lines via ElevenLabs.")
    parser.add_argument("--voices-only", action="store_true", help="Generate only Vo_* hero voice clips.")
    parser.add_argument("--sfx-only", action="store_true", help="Generate only dark-fantasy SFX clips.")
    parser.add_argument("--preview-candidates", action="store_true", help="Generate 3 young male voice candidate samples in Tools/AudioGen/candidates/.")
    parser.add_argument("--candidate", type=str, default="1", choices=tuple(VOICE_CANDIDATE_SPECS.keys()), help="Candidate index (1, 2, or 3) to use for hero voice.")
    parser.add_argument("--voice-id", type=str, default="", help="Explicit ElevenLabs voice_id override.")
    parser.add_argument("--only", type=str, default="", help="Comma-separated clip stems to regenerate.")
    parser.add_argument("--skip-existing", action="store_true", help="Skip clips whose .wav already exists.")
    args = parser.parse_args()

    repo_root = find_repo_root()
    sounds_dir = repo_root / "Assets" / "Resources" / "Sounds"
    bundles_sounds_dir = repo_root / "Assets" / "0_Common" / "1_LocalBundles" / "Sounds"
    candidates_dir = Path(__file__).resolve().parent / "candidates"

    api_key = load_api_key(repo_root)
    sub_before = get_subscription(api_key)
    before_used = int(sub_before.get("character_count", 0))
    before_limit = int(sub_before.get("character_limit", 0))
    print(
        f"[Quota Before] tier={sub_before.get('tier', 'unknown')} "
        f"used={before_used} limit={before_limit} remaining={before_limit - before_used}"
    )

    if args.preview_candidates:
        preview_voice_candidates(api_key, candidates_dir)
        sub_after = get_subscription(api_key)
        after_used = int(sub_after.get("character_count", 0))
        after_limit = int(sub_after.get("character_limit", 0))
        print(
            f"[Quota After]  tier={sub_after.get('tier', 'unknown')} "
            f"used={after_used} limit={after_limit} remaining={after_limit - after_used} "
            f"delta_used={after_used - before_used}"
        )
        return 0

    only_set = {x.strip() for x in args.only.split(",") if x.strip()} if args.only else None

    generated_voice_paths: List[Path] = []
    if not args.sfx_only:
        voice_id = get_or_create_hero_voice(
            api_key,
            candidate_key=args.candidate,
            explicit_voice_id=args.voice_id.strip(),
            candidates_dir=candidates_dir,
        )
        for clip_name, text in VOICE_LINES.items():
            if only_set and clip_name not in only_set:
                continue
            out_path = sounds_dir / f"{clip_name}.wav"
            if args.skip_existing and out_path.is_file():
                print(f"[Skip] {clip_name}.wav exists")
                continue
            dur, peak, ch = generate_voice_clip(api_key, voice_id, clip_name, text, out_path)
            generated_voice_paths.append(out_path)
            print(f"[Voice] {clip_name}.wav -> {dur:.2f}s ch={ch} peak={peak:.2f}")
            time.sleep(0.15)

        if generated_voice_paths:
            try:
                import trim_voice_silences
                for vp in generated_voice_paths:
                    orig_d, new_d, cuts = trim_voice_silences.trim_silence_gaps(str(vp))
                    if cuts > 0:
                        print(f"[Trim]  {vp.name}: {orig_d:.2f}s -> {new_d:.2f}s (cuts={cuts})")
            except Exception as exc:
                print(f"[Trim] Skipped pause compression ({exc})")

    if not args.voices_only:
        for clip_name, (prompt, dur_sec, influence, target_peak, trim_lead) in SFX_SPECS.items():
            if only_set and clip_name not in only_set:
                continue
            out_path = sounds_dir / f"{clip_name}.wav"
            if args.skip_existing and out_path.is_file():
                print(f"[Skip] {clip_name}.wav exists")
                continue
            # Migrate MP3 GUID before removing legacy MP3
            if clip_name in ("StartButton", "ScrollSound"):
                mp3_meta = sounds_dir / f"{clip_name}.mp3.meta"
                migrated_guid = read_meta_guid(mp3_meta)
                ensure_sfx_meta(out_path, preferred_guid=migrated_guid)
            dur, peak, ch = generate_sfx_clip(
                api_key, clip_name, prompt, dur_sec, influence, target_peak, trim_lead, out_path
            )
            print(f"[SFX]   {clip_name}.wav -> {dur:.2f}s ch={ch} peak={peak:.2f}")
            if clip_name in ("StartButton", "ScrollSound"):
                cleanup_legacy_mp3(sounds_dir, clip_name)
            time.sleep(0.15)

    if not only_set and not args.voices_only:
        sync_bundle_copies(sounds_dir, bundles_sounds_dir)
    elif only_set:
        # Still keep synced copies up to date if UI/SuperBounce were touched
        if "Platform_SuperBounce" in only_set:
            sync_bundle_copies(sounds_dir, bundles_sounds_dir)
        elif "UI_Click" in only_set or "Open" in only_set:
            for ui_name in ("UI_Click", "Open"):
                if ui_name in only_set:
                    shutil.copy2(sounds_dir / f"{ui_name}.wav", bundles_sounds_dir / f"{ui_name}.wav")
                    print(f"[Sync] Copied {ui_name}.wav -> LocalBundles")

    sub_after = get_subscription(api_key)
    after_used = int(sub_after.get("character_count", 0))
    after_limit = int(sub_after.get("character_limit", 0))
    delta = after_used - before_used
    print(
        f"[Quota After]  tier={sub_after.get('tier', 'unknown')} "
        f"used={after_used} limit={after_limit} remaining={after_limit - after_used} "
        f"delta_used={delta}"
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
