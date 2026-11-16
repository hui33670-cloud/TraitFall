import glob
import math
import os
import struct
import wave


def trim_silence_gaps(path: str, max_gap_sec: float = 0.28, keep_gap_sec: float = 0.14) -> tuple[float, float, int]:
    """Compresses awkward dead-air gaps inside speech WAVs with smooth 10ms fades."""
    with wave.open(path, "rb") as wf:
        ch = wf.getnchannels()
        sw = wf.getsampwidth()
        sr = wf.getframerate()
        raw = wf.readframes(wf.getnframes())

    if sw != 2 or ch < 1:
        return 0.0, 0.0, 0

    total_frames = len(raw) // (2 * ch)
    vals = struct.unpack("<" + "h" * (total_frames * ch), raw)
    # Build per-frame mono envelope
    mono = [
        max(abs(vals[i * ch + c]) for c in range(ch)) / 32768.0
        for i in range(total_frames)
    ]

    orig_dur = total_frames / sr
    win = max(1, int(sr * 0.02))  # 20ms RMS/peak analysis window
    thresh = 0.012

    silent_flags = []
    for start in range(0, total_frames, win):
        end = min(total_frames, start + win)
        rms = math.sqrt(sum(mono[i] * mono[i] for i in range(start, end)) / (end - start))
        silent_flags.append((start, end, rms < thresh))

    # Build keep-ranges
    keep_chunks = []
    lead_pad = int(sr * 0.025)
    trail_pad = int(sr * 0.03)
    fade_len = max(1, int(sr * 0.010))

    # Find first and last active window
    act_indices = [idx for idx, (_, _, is_sil) in enumerate(silent_flags) if not is_sil]
    if not act_indices:
        return orig_dur, orig_dur, 0

    first_act, last_act = act_indices[0], act_indices[-1]
    start_frame = max(0, silent_flags[first_act][0] - lead_pad)
    end_frame = min(total_frames, silent_flags[last_act][1] + trail_pad)

    gaps_trimmed = 0
    cur_keep_start = start_frame
    gap_start_win = None

    for idx in range(first_act, last_act + 1):
        w_start, w_end, is_sil = silent_flags[idx]
        if is_sil:
            if gap_start_win is None:
                gap_start_win = w_start
        else:
            if gap_start_win is not None:
                gap_end_win = w_start
                gap_dur = (gap_end_win - gap_start_win) / sr
                if gap_dur > max_gap_sec:
                    half_keep = int(sr * (keep_gap_sec * 0.5))
                    cut_out_end = min(total_frames, gap_start_win + half_keep)
                    cut_in_start = max(0, gap_end_win - half_keep)
                    if cut_in_start > cut_out_end:
                        keep_chunks.append((cur_keep_start, cut_out_end))
                        cur_keep_start = cut_in_start
                        gaps_trimmed += 1
                gap_start_win = None

    keep_chunks.append((cur_keep_start, end_frame))

    out_frames = []
    for c_idx, (c_start, c_end) in enumerate(keep_chunks):
        chunk = list(vals[c_start * ch : c_end * ch])
        n_c = (c_end - c_start)
        if n_c <= 0:
            continue
        # Fade in at chunk boundary (except natural leading pad)
        if c_idx > 0:
            fl = min(fade_len, n_c // 3)
            for k in range(fl):
                gain = 0.5 * (1.0 - math.cos(math.pi * k / fl))
                for c in range(ch):
                    chunk[k * ch + c] = int(round(chunk[k * ch + c] * gain))
        # Fade out at chunk boundary (except trailing pad)
        if c_idx < len(keep_chunks) - 1:
            fl = min(fade_len, n_c // 3)
            for k in range(fl):
                gain = 0.5 * (1.0 - math.cos(math.pi * k / fl))
                idx_pos = (n_c - 1 - k) * ch
                for c in range(ch):
                    chunk[idx_pos + c] = int(round(chunk[idx_pos + c] * gain))
        out_frames.extend(chunk)

    if len(out_frames) < ch:
        return orig_dur, orig_dur, 0

    out_bytes = struct.pack("<" + "h" * len(out_frames), *out_frames)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(ch)
        wf.setsampwidth(sw)
        wf.setframerate(sr)
        wf.writeframes(out_bytes)

    new_dur = (len(out_frames) // ch) / sr
    return orig_dur, new_dur, gaps_trimmed


def main() -> None:
    files = sorted(glob.glob("Assets/Resources/Sounds/Vo_*.wav"))
    for p in files:
        orig_d, new_d, cuts = trim_silence_gaps(p)
        print(f"{os.path.basename(p):28s} {orig_d:.2f}s -> {new_d:.2f}s (cuts={cuts})")


if __name__ == "__main__":
    main()
