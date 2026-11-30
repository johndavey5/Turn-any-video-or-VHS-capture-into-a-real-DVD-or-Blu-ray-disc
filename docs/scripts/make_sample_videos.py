#!/usr/bin/env python3
"""
Creates the two sample clips used for the screenshots and example pictures in README.md:

  sample_vhs_pal.mpg  - a fake 1994 home-video VHS capture: 720x576 PAL, 4:3, interlaced 25i,
                        soft, noisy, colour bleed and a VCR "PLAY" on-screen display
  sample_hd_1080.mp4  - a clean 1920x1080 16:9 HD clip at 30 fps (like a phone / camera video)

Everything is drawn by this script (no copyrighted footage). Needs Pillow and ffmpeg on PATH.
usage: python make_sample_videos.py OUTPUT_DIR
"""
import math
import os
import subprocess
import sys

from PIL import Image, ImageDraw, ImageFont


def font(size, mono=False):
    names = (["DejaVuSansMono-Bold.ttf", "consolab.ttf", "cour.ttf"] if mono
             else ["DejaVuSans-Bold.ttf", "arialbd.ttf", "segoeuib.ttf"])
    for n in names:
        for d in ["/usr/share/fonts/truetype/dejavu", r"C:\Windows\Fonts", ""]:
            try:
                return ImageFont.truetype(os.path.join(d, n), size)
            except OSError:
                pass
    return ImageFont.load_default()


def sky(d, w, h, top, bottom):
    for y in range(h):
        t = y / max(1, h - 1)
        d.line([(0, y), (w, y)], fill=tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)))


def countryside(i, fps, w=768, h=576):
    """4:3 garden scene with a fast moving ball (shows interlacing) and VCR text."""
    t = i / fps
    im = Image.new("RGB", (w, h))
    d = ImageDraw.Draw(im)
    sky(d, w, int(h * 0.62), (70, 130, 210), (190, 220, 245))
    d.ellipse([w * 0.74, h * 0.08, w * 0.88, h * 0.26], fill=(255, 225, 90))
    for cx, cy, r in [(0.2, 0.15, 40), (0.27, 0.14, 50), (0.34, 0.16, 36)]:   # cloud, drifting
        x = (cx * w + t * 12) % (w + 120) - 60
        d.ellipse([x - r, cy * h - r * 0.6, x + r, cy * h + r * 0.6], fill=(250, 250, 252))
    d.ellipse([-200, h * 0.45, w * 0.7, h * 1.2], fill=(90, 160, 70))
    d.ellipse([w * 0.35, h * 0.5, w * 1.4, h * 1.25], fill=(70, 140, 55))
    d.rectangle([0, h * 0.78, w, h], fill=(80, 150, 60))
    # house
    hx, hy = w * 0.12, h * 0.42
    d.rectangle([hx, hy, hx + 210, hy + 150], fill=(235, 220, 190), outline=(90, 70, 50), width=3)
    d.polygon([(hx - 20, hy), (hx + 105, hy - 85), (hx + 230, hy)], fill=(170, 60, 50), outline=(90, 40, 30))
    d.rectangle([hx + 85, hy + 70, hx + 125, hy + 150], fill=(110, 70, 40))
    for wx in (hx + 25, hx + 150):
        d.rectangle([wx, hy + 35, wx + 40, hy + 75], fill=(150, 200, 240), outline=(255, 255, 255), width=3)
    # tree
    d.rectangle([w * 0.62, h * 0.45, w * 0.62 + 24, h * 0.75], fill=(110, 75, 40))
    d.ellipse([w * 0.62 - 70, h * 0.22, w * 0.62 + 95, h * 0.55], fill=(50, 120, 45))
    # bouncing ball moving fast left/right (interlace combing shows on fast motion)
    bx = w * 0.5 + math.sin(t * 2.2) * w * 0.38
    by = h * 0.80 - abs(math.sin(t * 5.0)) * h * 0.22
    d.ellipse([bx - 30, by - 30, bx + 30, by + 30], fill=(220, 40, 40), outline=(255, 255, 255), width=4)
    d.line([(bx - 30, by), (bx + 30, by)], fill=(255, 255, 255), width=4)
    # VCR on-screen display
    f = font(30, mono=True)
    if (i // 25) % 2 == 0 or t > 2:
        d.text((40, 32), "PLAY \u25B6", font=f, fill=(255, 255, 255), stroke_width=2, stroke_fill=(0, 0, 0))
    d.text((w - 300, h - 70), "AUG 14 1994", font=f, fill=(255, 255, 255), stroke_width=2, stroke_fill=(0, 0, 0))
    return im


def beach(i, fps, w=1920, h=1080):
    """16:9 HD beach scene with a sailing boat."""
    t = i / fps
    im = Image.new("RGB", (w, h))
    d = ImageDraw.Draw(im)
    sky(d, w, int(h * 0.55), (40, 120, 220), (170, 215, 250))
    d.ellipse([w * 0.12, h * 0.1, w * 0.2, h * 0.24], fill=(255, 236, 140))
    for y in range(int(h * 0.55), int(h * 0.78)):
        tt = (y - h * 0.55) / (h * 0.23)
        d.line([(0, y), (w, y)], fill=(int(20 + 30 * tt), int(110 + 60 * tt), int(170 + 40 * tt)))
    for k in range(14):  # wave glints
        x = (k * 157 + t * 60) % w
        y = h * 0.6 + (k % 5) * 30
        d.line([(x, y), (x + 60, y)], fill=(220, 240, 255), width=3)
    d.polygon([(0, h * 0.78), (w, h * 0.72), (w, h), (0, h)], fill=(238, 214, 160))
    # boat
    bx = w * 0.25 + t * 140
    by = h * 0.62 + math.sin(t * 2) * 6
    d.polygon([(bx - 110, by), (bx + 110, by), (bx + 80, by + 40), (bx - 80, by + 40)], fill=(250, 250, 250), outline=(40, 40, 60))
    d.line([(bx, by), (bx, by - 200)], fill=(80, 60, 40), width=6)
    d.polygon([(bx + 4, by - 195), (bx + 4, by - 15), (bx + 120, by - 15)], fill=(235, 80, 60))
    # palm tree
    px, py = w * 0.82, h * 0.9
    for k in range(12):
        a = k / 12
        d.ellipse([px - 18 + a * 60, py - a * 520 - 18, px + 18 + a * 60, py - a * 520 + 18], fill=(130, 95, 55))
    top = (px + 60, py - 520)
    for ang in range(0, 360, 45):
        r = math.radians(ang + 10 * math.sin(t))
        d.line([top, (top[0] + math.cos(r) * 230, top[1] + math.sin(r) * 110 + 60)], fill=(40, 140, 60), width=26)
    d.text((80, h - 120), "Beach trip", font=font(64), fill=(255, 255, 255), stroke_width=3, stroke_fill=(0, 0, 0))
    return im


def render(path, frames, fps, size, ffargs):
    w, h = size
    cmd = ["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{w}x{h}", "-r", str(fps),
           "-i", "-"] + ffargs + [path]
    p = subprocess.Popen(cmd, stdin=subprocess.PIPE)
    for im in frames:
        p.stdin.write(im.tobytes())
    p.stdin.close()
    if p.wait() != 0:
        raise SystemExit("ffmpeg failed for " + path)
    print("wrote", path)


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    os.makedirs(out, exist_ok=True)
    secs = 6

    # VHS: draw at 50 progressive frames/s, then degrade and interlace to 25i (bottom field first, like DV/VHS captures)
    vhs_filter = ("scale=720:576,setsar=16/15,avgblur=sizeX=2:sizeY=1,chromashift=cbh=5:crh=-4,"
                  "eq=saturation=0.8:contrast=0.92,noise=c0s=16:c1s=10:c2s=10:allf=t,interlace=scan=bff:lowpass=0")
    render(os.path.join(out, "sample_vhs_pal.mpg"), (countryside(i, 50) for i in range(secs * 50)), 50, (768, 576),
           ["-f", "lavfi", "-i", f"sine=f=330:r=48000:d={secs},volume=0.2", "-vf", vhs_filter,
            "-c:v", "mpeg2video", "-b:v", "8M", "-flags", "+ilme+ildct", "-top", "0", "-aspect", "4:3",
            "-c:a", "mp2", "-b:a", "192k", "-shortest"])

    render(os.path.join(out, "sample_hd_1080.mp4"), (beach(i, 30) for i in range(secs * 30)), 30, (1920, 1080),
           ["-f", "lavfi", "-i", f"sine=f=440:r=48000:d={secs},volume=0.2", "-c:v", "libx264", "-preset", "veryfast",
            "-crf", "20", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "128k", "-shortest", "-movflags", "+faststart"])


if __name__ == "__main__":
    main()
