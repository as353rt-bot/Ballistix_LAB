import os
import wave
import subprocess
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
import imageio_ffmpeg

OUT_W, OUT_H = 1280, 720
W, H = 720, 720
PAD_X = (OUT_W - W) // 2
FPS = 60
DURATION = 7.00
N_FRAMES = int(round(DURATION * FPS))
SAMPLE_RATE = 44100

ROOT_DIR = os.path.dirname(os.path.abspath(__file__))
INTACT_PATH = os.path.join(ROOT_DIR, "logo_intact.png")
PIERCED_PATH = os.path.join(ROOT_DIR, "logo_pierced.png")
OUT_MP4 = os.path.join(ROOT_DIR, "ballistix_intro.mp4")
TMP_WAV = os.path.join(ROOT_DIR, "_intro_audio_tmp.wav")


def synthesize_audio(path_wav: str) -> None:
    n_samples = int(round(DURATION * SAMPLE_RATE))
    t = np.arange(n_samples, dtype=np.float64) / SAMPLE_RATE
    audio = np.zeros(n_samples, dtype=np.float64)

    # 1. Subtle crisp glass/particle break around t = 1.32 s
    rng = np.random.default_rng(42)
    t_hit = 1.32
    mask_hit = t >= t_hit
    dt = np.maximum(0.0, t - t_hit)

    snap = np.exp(-dt / 0.004) * np.sin(2 * np.pi * 1600.0 * dt) * 0.25
    freqs = [2850.0, 3920.0, 5240.0, 6780.0]
    glass = np.zeros_like(t)
    for idx, f in enumerate(freqs):
        tau = 0.045 + 0.02 * (len(freqs) - idx) / len(freqs)
        phase = rng.uniform(0, 2 * np.pi)
        glass += np.exp(-dt / tau) * np.sin(2 * np.pi * f * dt + phase) * (0.07 / (1.0 + 0.25 * idx))

    noise = rng.normal(0.0, 1.0, n_samples)
    hp_noise = np.concatenate([[0.0], np.diff(noise)]) * 0.5
    shatter_env = np.where((t >= 1.32) & (t <= 1.65), np.exp(-(t - 1.32) / 0.08), 0.0)
    shatter = hp_noise * shatter_env * 0.18

    audio += np.where(mask_hit, snap + glass, 0.0) + shatter

    # 2. User-provided pulse_sound.ogg starting at t = 2.50 s (synced with BALLISTIX LAB text pulse)
    pulse_ogg = os.path.join(ROOT_DIR, "pulse_sound.ogg")
    pulse_wav = os.path.join(ROOT_DIR, "_pulse_tmp.wav")
    ffmpeg_exe = imageio_ffmpeg.get_ffmpeg_exe()
    subprocess.run(
        [ffmpeg_exe, "-y", "-i", pulse_ogg, "-ac", "1", "-ar", str(SAMPLE_RATE), "-sample_fmt", "s16", pulse_wav],
        stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=True
    )
    with wave.open(pulse_wav, "rb") as pwf:
        p_raw = np.frombuffer(pwf.readframes(pwf.getnframes()), dtype=np.int16).astype(np.float64) / 32768.0
    if os.path.exists(pulse_wav):
        os.remove(pulse_wav)

    start_idx = int(round(2.50 * SAMPLE_RATE))
    end_idx = min(n_samples, start_idx + len(p_raw))
    if end_idx > start_idx:
        audio[start_idx:end_idx] += p_raw[: (end_idx - start_idx)] * 0.90

    # Compute per-frame normalized loudness envelope of pulse_sound.ogg for beat-synced glow
    env_frames = np.zeros(N_FRAMES, dtype=np.float32)
    pulse_audio = np.zeros(n_samples, dtype=np.float64)
    if end_idx > start_idx:
        pulse_audio[start_idx:end_idx] = np.abs(p_raw[: (end_idx - start_idx)])
    spf = SAMPLE_RATE // FPS
    for fi in range(N_FRAMES):
        i0 = fi * spf
        i1 = min(n_samples, i0 + spf)
        if i1 > i0:
            env_frames[fi] = float(np.sqrt(np.mean(pulse_audio[i0:i1] ** 2)))
    # Smooth and apply noise gate (ignore quiet initial bumps < 22% of peak)
    kernel = np.array([0.08, 0.14, 0.18, 0.20, 0.18, 0.14, 0.08], dtype=np.float32)
    env_frames = np.convolve(env_frames, kernel, mode="same")
    e_max = float(env_frames.max())
    if e_max > 1e-6:
        norm = np.clip(env_frames / e_max, 0.0, 1.0)
        env_frames = np.clip((norm - 0.22) / 0.78, 0.0, 1.0) ** 1.35

    # Normalize safely
    peak = np.max(np.abs(audio))
    if peak > 0.92:
        audio = audio * (0.92 / peak)

    pcm = np.clip(audio * 32767.0, -32767, 32767).astype(np.int16)
    with wave.open(path_wav, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SAMPLE_RATE)
        wf.writeframes(pcm.tobytes())
    return env_frames


def main() -> None:
    env_frames = synthesize_audio(TMP_WAV)

    im0 = Image.open(INTACT_PATH).convert("RGB").resize((W, H), Image.LANCZOS)
    im1 = Image.open(PIERCED_PATH).convert("RGB").resize((W, H), Image.LANCZOS)
    a0 = np.asarray(im0, dtype=np.float32)
    a1 = np.asarray(im1, dtype=np.float32)

    # Exact straight line of the right trail & bullet in logo_pierced.png (scaled 1024 -> 720)
    scale = W / 1024.0
    slope = -0.35625
    intercept = 679.625 * scale
    a1_clean = a1.copy()
    yy_i, xx_i = np.mgrid[0:H, 0:W]
    left_old = (xx_i < 495 * scale) & (np.abs(yy_i - (-0.35883 * xx_i + 681.63 * scale)) < 14 * scale)
    a1_clean[left_old] = a0[left_old]
    im1_fixed = Image.fromarray(np.clip(a1_clean, 0, 255).astype(np.uint8))
    draw1 = ImageDraw.Draw(im1_fixed)
    x_join = int(round(500 * scale))
    draw1.line((0, int(round(intercept)), x_join, int(round(slope * x_join + intercept))), fill=(85, 177, 183), width=max(3, int(round(6 * scale))))
    a1 = np.asarray(im1_fixed, dtype=np.float32)
    dx_u = 1.0 / np.sqrt(1.0 + slope * slope)
    dy_u = slope / np.sqrt(1.0 + slope * slope)

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    s_grid = xx * dx_u + (yy - intercept) * dy_u
    d_perp = np.abs(-slope * xx + yy - intercept) / np.sqrt(1.0 + slope * slope)

    text_region = (yy >= 765 * scale) & (yy <= 875 * scale) & (xx >= 190 * scale) & (xx <= 840 * scale)
    bright_text = np.maximum(a1.max(axis=2) - 85.0, 0.0) / 170.0
    text_mask = np.where(text_region, np.clip(bright_text, 0.0, 1.0), 0.0)
    text_only_img = Image.fromarray(np.clip(a1 * text_mask[:, :, None], 0, 255).astype(np.uint8))
    text_bloom = np.asarray(text_only_img.filter(ImageFilter.GaussianBlur(radius=7)), dtype=np.float32)

    edge_fade = np.ones((H, W, 1), dtype=np.float32)
    fw = 28
    ramp = np.linspace(0.0, 1.0, fw, dtype=np.float32)[None, :, None]
    edge_fade[:, :fw, :] = ramp
    edge_fade[:, -fw:, :] = ramp[:, ::-1, :]

    rng = np.random.default_rng(7)
    n_debris = 85
    deb_s0 = rng.uniform(260.0 * scale, 780.0 * scale, n_debris)
    deb_p0 = rng.normal(0.0, 18.0 * scale, n_debris)
    deb_x0 = deb_s0 * dx_u - deb_p0 * dy_u
    deb_y0 = intercept + deb_s0 * dy_u + deb_p0 * dx_u
    deb_vx = rng.uniform(480.0 * scale, 1050.0 * scale, n_debris) * dx_u + rng.normal(0.0, 140.0 * scale, n_debris)
    deb_vy = rng.uniform(480.0 * scale, 1050.0 * scale, n_debris) * dy_u + rng.normal(0.0, 140.0 * scale, n_debris)
    deb_r = rng.uniform(1.4, 3.0, n_debris)
    deb_col = [
        (110, 235, 255) if i % 3 != 0 else (200, 250, 255)
        for i in range(n_debris)
    ]

    ffmpeg_exe = imageio_ffmpeg.get_ffmpeg_exe()
    cmd = [
        ffmpeg_exe,
        "-y",
        "-f", "rawvideo",
        "-vcodec", "rawvideo",
        "-pix_fmt", "rgb24",
        "-s", f"{OUT_W}x{OUT_H}",
        "-r", str(FPS),
        "-i", "-",
        "-i", TMP_WAV,
        "-c:v", "libx264",
        "-pix_fmt", "yuv420p",
        "-crf", "16",
        "-preset", "medium",
        "-c:a", "aac",
        "-b:a", "192k",
        "-shortest",
        OUT_MP4,
    ]
    proc = subprocess.Popen(cmd, stdin=subprocess.PIPE)

    # Extract the real bullet sprite from logo_pierced.png near s_end
    s_end = 971.7 * scale
    bullet_diff = np.clip(a1 - a0, 0.0, 255.0)
    bullet_mask = ((s_grid >= s_end - 115.0 * scale) & (s_grid <= s_end + 10.0 * scale) & (d_perp <= 22.0 * scale)).astype(np.float32)
    tail_feather = np.clip((s_grid - (s_end - 115.0 * scale)) / (30.0 * scale), 0.0, 1.0)
    bullet_mask *= tail_feather
    bullet_rgb = bullet_diff * bullet_mask[:, :, None]
    bullet_alpha = np.clip(bullet_rgb.max(axis=2) / 180.0, 0.0, 1.0)[:, :, None]
    # Crop tight bounding box of the bullet sprite for fast affine translation
    by_idx, bx_idx = np.where(bullet_mask > 0.05)
    bx0, bx1 = int(bx_idx.min()), int(bx_idx.max()) + 1
    by0, by1 = int(by_idx.min()), int(by_idx.max()) + 1
    spr_rgb = bullet_rgb[by0:by1, bx0:bx1]
    spr_a = bullet_alpha[by0:by1, bx0:bx1]

    # Bullet travel: t in [1.10, 1.85], stops at exact bullet tip in logo_pierced.png
    t_b0, t_b1 = 1.10, 1.85
    s_start = -80.0 * scale

    for f in range(N_FRAMES):
        t = f / FPS

        if t < t_b0:
            frame = a0.copy()
        elif t <= t_b1 + 0.70:
            u = min(1.0, (t - t_b0) / (t_b1 - t_b0))
            s_cur = s_start + (s_end - s_start) * u
            # Reveal pierced state smoothly behind the bullet sprite
            if t >= t_b1:
                frame = a1.copy()
            else:
                reveal = np.clip(((s_cur - 30.0) - s_grid) / 35.0, 0.0, 1.0)[:, :, None]
                frame = a0 * (1.0 - reveal) + a1 * reveal

            # Add flying debris particles with inertia once bullet passes their s0
            img_tmp = Image.fromarray(np.clip(frame, 0, 255).astype(np.uint8))
            draw = ImageDraw.Draw(img_tmp, "RGBA")
            for i in range(n_debris):
                if s_cur > deb_s0[i]:
                    t_pass = t_b0 + (deb_s0[i] - s_start) / ((s_end - s_start) / (t_b1 - t_b0))
                    dt_d = max(0.0, t - t_pass)
                    px = deb_x0[i] + deb_vx[i] * dt_d * 0.65
                    py = deb_y0[i] + deb_vy[i] * dt_d * 0.65
                    alpha = int(max(0, min(255, 255 * (1.0 - dt_d / 0.65))))
                    if alpha > 8 and -20 <= px <= W + 20 and -20 <= py <= H + 20:
                        r = deb_r[i]
                        c = deb_col[i] + (alpha,)
                        draw.ellipse((px - r, py - r, px + r, py + r), fill=c)
            frame = np.asarray(img_tmp, dtype=np.float32)

            if t < t_b1:
                # Composite the real bullet sprite from logo_pierced.png translated to s_cur
                shift_s = s_cur - s_end
                dx_px = int(round(shift_s * dx_u))
                dy_px = int(round(shift_s * dy_u))
                dst_x0 = bx0 + dx_px
                dst_y0 = by0 + dy_px
                dst_x1 = dst_x0 + (bx1 - bx0)
                dst_y1 = dst_y0 + (by1 - by0)
                cx0 = max(0, dst_x0)
                cy0 = max(0, dst_y0)
                cx1 = min(W, dst_x1)
                cy1 = min(H, dst_y1)
                if cx1 > cx0 and cy1 > cy0:
                    sx0 = cx0 - dst_x0
                    sy0 = cy0 - dst_y0
                    sx1 = sx0 + (cx1 - cx0)
                    sy1 = sy0 + (cy1 - cy0)
                    sa = spr_a[sy0:sy1, sx0:sx1]
                    sr = spr_rgb[sy0:sy1, sx0:sx1]
                    frame[cy0:cy1, cx0:cx1] = np.clip(frame[cy0:cy1, cx0:cx1] * (1.0 - sa * 0.6) + sr, 0.0, 255.0)
        else:
            frame = a1.copy()

        # Gentle fade-in at start (0.00 - 0.45 s)
        if t < 0.45:
            frame = frame * np.clip(t / 0.45, 0.0, 1.0)

        # Beat-synced text-only glow pulse driven by actual loudness envelope of pulse_sound.ogg
        g = float(env_frames[f])
        if g > 0.01:
            frame = frame + text_bloom * (1.85 * g) + (a1 * text_mask[:, :, None]) * (1.15 * g)

        # Smooth fade to black at the end (5.80 - 7.00 s)
        if t >= 5.80:
            fade = np.clip((DURATION - t) / (DURATION - 5.80), 0.0, 1.0)
            frame = frame * fade

        canvas = np.zeros((OUT_H, OUT_W, 3), dtype=np.uint8)
        canvas[:, PAD_X : PAD_X + W] = np.clip(frame * edge_fade, 0, 255).astype(np.uint8)
        proc.stdin.write(canvas.tobytes())

    proc.stdin.close()
    ret = proc.wait()
    if os.path.exists(TMP_WAV):
        os.remove(TMP_WAV)
    if ret != 0:
        raise RuntimeError(f"ffmpeg exited with code {ret}")
    print(f"Generated {OUT_MP4} ({os.path.getsize(OUT_MP4)} bytes)")


if __name__ == "__main__":
    main()
