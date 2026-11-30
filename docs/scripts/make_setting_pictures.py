#!/usr/bin/env python3
"""
Builds the "what does this setting do" comparison pictures in docs/images.

Every picture is a real frame produced by the program's own conversion code: the filter graph is
printed by tools/CoreCli (which compiles src/Core) and run through ffmpeg exactly as the app does.

usage (from the repository root, with ffmpeg + .NET 8 SDK installed):
    python docs/scripts/make_sample_videos.py docs/samples
    python docs/scripts/make_setting_pictures.py
"""
import os
import subprocess
import tempfile

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
VHS = os.path.join(ROOT, "docs", "samples", "sample_vhs_pal.mpg")
HD = os.path.join(ROOT, "docs", "samples", "sample_hd_1080.mp4")
OUT = os.path.join(ROOT, "docs", "images")
CLI = ["dotnet", "run", "--project", os.path.join(ROOT, "tools", "CoreCli"), "-c", "Release", "--"]
TMP = tempfile.mkdtemp()

BG = (245, 247, 252)
INK = (20, 24, 40)
ACCENT = (18, 64, 224)
GOOD = (20, 130, 60)
BAD = (190, 40, 40)


def font(size, bold=True):
    for n in (["DejaVuSans-Bold.ttf", "arialbd.ttf"] if bold else ["DejaVuSans.ttf", "arial.ttf"]):
        for d in ["/usr/share/fonts/truetype/dejavu", r"C:\Windows\Fonts"]:
            try:
                return ImageFont.truetype(os.path.join(d, n), size)
            except OSError:
                pass
    return ImageFont.load_default()


def app_filter(src, disc, std, aspect, fit="Pad", interlace="Auto", denoise=0, sharpen=0, iout=0):
    out = subprocess.run(CLI + ["filter", src, disc, std, aspect, fit, interlace, str(denoise), str(sharpen), str(iout)],
                         capture_output=True, text=True, check=True).stdout.strip().splitlines()
    return out[-2]


def frame(src, t, vf, name):
    """Run the app's filter on the source and grab one output frame, shown at its true display shape."""
    path = os.path.join(TMP, name + ".png")
    # -ss after -i keeps the deinterlacer / fps filter state identical to a full encode
    # interlaced output frames are shown the way a TV displays them (deinterlaced)
    show = ",bwdif=mode=send_frame" if "interlace=" in vf or "1920:1080" in vf else ""
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", src, "-ss", str(t), "-vf",
                    vf + show + ",scale=trunc(ih*dar/2)*2:ih:flags=lanczos,setsar=1", "-frames:v", "1", path], check=True)
    return Image.open(path).convert("RGB")


def source_frame(src, t, name):
    path = os.path.join(TMP, name + ".png")
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", src, "-ss", str(t), "-vf",
                    "scale=trunc(ih*dar/2)*2:ih,setsar=1", "-frames:v", "1", path], check=True)
    return Image.open(path).convert("RGB")


def fit_h(im, h):
    return im.resize((round(im.width * h / im.height), h), Image.LANCZOS)


def zoom(im, box, size, nearest=False):
    """Crop a region given in fractions of the picture and enlarge it."""
    x0, y0, x1, y1 = box
    c = im.crop((int(x0 * im.width), int(y0 * im.height), int(x1 * im.width), int(y1 * im.height)))
    return c.resize(size, Image.NEAREST if nearest else Image.LANCZOS)


def sheet(title, subtitle, rows, path, panel_h=300):
    """rows: list of (row_label or None, [(caption, image, colour), ...])"""
    pad, cap_h, label_w = 24, 54, 0
    if any(r[0] for r in rows):
        label_w = 210
    rows = [(lab, [(c, fit_h(im, panel_h), col) for c, im, col in panels]) for lab, panels in rows]
    width = max(label_w + sum(im.width + pad for _, im, _ in panels) for _, panels in rows) + pad
    head = 110 if subtitle else 70
    height = head + len(rows) * (panel_h + cap_h + pad) + pad
    sheet_im = Image.new("RGB", (width, height), BG)
    d = ImageDraw.Draw(sheet_im)
    d.rectangle([0, 0, width, 8], fill=ACCENT)
    d.text((pad, 24), title, font=font(30), fill=INK)
    if subtitle:
        d.text((pad, 66), subtitle, font=font(19, False), fill=(80, 86, 110))
    y = head
    for lab, panels in rows:
        x = pad
        if lab:
            d.multiline_text((pad, y + panel_h // 2 - 20), lab, font=font(20), fill=INK, spacing=6)
            x += label_w
        for cap, im, col in panels:
            sheet_im.paste(im, (x, y))
            d.rectangle([x - 1, y - 1, x + im.width, y + im.height], outline=(200, 205, 220))
            d.text((x, y + panel_h + 10), cap, font=font(19), fill=col or INK)
            x += im.width + pad
        y += panel_h + cap_h + pad
    sheet_im.save(path, optimize=True)
    print("wrote", os.path.relpath(path, ROOT))


def main():
    os.makedirs(OUT, exist_ok=True)
    T = 2.86   # moment where the ball moves fastest (interlacing shows best)

    # --- Aspect ratio + picture fit -------------------------------------------------------
    hd_rows, vhs_rows = [], []
    for fit, cap in [("Pad", "Keep whole picture (black bars)"), ("Crop", "Fill the screen (crop)"), ("Stretch", "Stretch (distorted)")]:
        hd_rows.append((cap, frame(HD, 3, app_filter(HD, "DVD", "PAL", "Aspect4x3", fit), "fit43" + fit),
                        BAD if fit == "Stretch" else None))
        vhs_rows.append((cap, frame(VHS, 2, app_filter(VHS, "DVD", "PAL", "Aspect16x9", fit, "Interlaced"), "fit169" + fit),
                         BAD if fit == "Stretch" else None))
    sheet("Aspect ratio + Picture fit",
          "What happens when the video's shape differs from the disc's shape you pick",
          [("16:9 HD video\non a 4:3 disc", hd_rows), ("4:3 VHS video\non a 16:9 disc", vhs_rows)],
          os.path.join(OUT, "setting-aspect-fit.png"), panel_h=250)

    # --- Blu-ray: 4:3 kept 4:3, 16:9 fills -------------------------------------------------
    bd43 = frame(VHS, 2, app_filter(VHS, "BluRay", "PAL", "Aspect4x3", interlace="Interlaced"), "bd43")
    bd169 = frame(HD, 3, app_filter(HD, "BluRay", "NTSC", "Aspect16x9"), "bd169")
    sheet("Blu-ray: 4:3 VHS stays 4:3, 16:9 HD fills the screen",
          "Both are 1920x1080 HD discs. The 4:3 tape is upscaled to 1440x1080 and centred, so it is never stretched.",
          [(None, [("Aspect 4:3 - VHS tape upscaled, black side bars", bd43, GOOD),
                   ("Aspect 16:9 - HD video, full screen", bd169, GOOD)])],
          os.path.join(OUT, "setting-bluray-aspect.png"), panel_h=330)

    # --- Disc type: how much detail / upscaling ------------------------------------------
    src = source_frame(VHS, 2, "src")
    dvd = frame(VHS, 2, app_filter(VHS, "DVD", "PAL", "Aspect4x3", interlace="Interlaced"), "dvdq")
    bd = frame(VHS, 2, app_filter(VHS, "BluRay", "PAL", "Aspect4x3", interlace="Interlaced", sharpen=1), "bdq")
    bd = bd.crop(((bd.width - round(bd.height * 4 / 3)) // 2, 0, (bd.width + round(bd.height * 4 / 3)) // 2, bd.height))
    box = (0.10, 0.22, 0.42, 0.66)
    sheet("Disc type: DVD vs Blu-ray upscale (zoomed in on the house)",
          "DVD keeps standard definition (720x576 / 720x480). Blu-ray upscales the same tape to 1080 lines.",
          [(None, [("Original VHS capture (576 lines)", zoom(src, box, (480, 384)), None),
                   ("DVD output (576 lines)", zoom(dvd, box, (480, 384)), None),
                   ("Blu-ray upscale (1080 lines)", zoom(bd, box, (480, 384)), GOOD)])],
          os.path.join(OUT, "setting-disc-type.png"), panel_h=384)

    # --- Source video: interlaced vs progressive ------------------------------------------
    ball = (0.30, 0.45, 0.70, 0.85)
    wrong = frame(VHS, T, app_filter(VHS, "DVD", "PAL", "Aspect4x3", interlace="Progressive"), "ilwrong")
    right = frame(VHS, T, app_filter(VHS, "DVD", "PAL", "Aspect4x3", interlace="Interlaced"), "ilright")
    sheet("Source video: Interlaced (VHS / camcorder) vs Progressive",
          "VHS is recorded as two half-pictures (fields). Treating it as progressive leaves comb lines on movement.",
          [(None, [("Source video = Progressive (wrong for VHS)", zoom(wrong, ball, (480, 360)), BAD),
                   ("Source video = Interlaced / Auto-detect", zoom(right, ball, (480, 360)), GOOD)])],
          os.path.join(OUT, "setting-source-interlaced.png"), panel_h=360)

    # --- VHS noise reduction ----------------------------------------------------------------
    sky_box = (0.60, 0.03, 0.80, 0.33)   # inside the 4:3 picture (Blu-ray frame has side bars)
    n0 = frame(VHS, 2, app_filter(VHS, "BluRay", "PAL", "Aspect4x3", interlace="Interlaced"), "dn0")
    n1 = frame(VHS, 2, app_filter(VHS, "BluRay", "PAL", "Aspect4x3", interlace="Interlaced", denoise=1), "dn1")
    sheet("VHS noise reduction",
          "Removes the grain / tape noise. Best for VHS and old camcorder tapes; leave it off for clean HD video.",
          [(None, [("Off", zoom(n0, sky_box, (520, 360)), None), ("On", zoom(n1, sky_box, (520, 360)), GOOD)])],
          os.path.join(OUT, "setting-denoise.png"), panel_h=360)

    # --- Sharpen after upscaling ------------------------------------------------------------
    hb = (0.20, 0.38, 0.42, 0.62)
    s0 = frame(VHS, 2, app_filter(VHS, "BluRay", "PAL", "Aspect4x3", interlace="Interlaced", denoise=1), "sh0")
    s1 = frame(VHS, 2, app_filter(VHS, "BluRay", "PAL", "Aspect4x3", interlace="Interlaced", denoise=1, sharpen=1), "sh1")
    sheet("Sharpen after upscaling",
          "Adds a little crispness to edges after the picture is enlarged (shown with noise reduction on).",
          [(None, [("Off", zoom(s0, hb, (520, 360)), None), ("On", zoom(s1, hb, (520, 360)), GOOD)])],
          os.path.join(OUT, "setting-sharpen.png"), panel_h=360)

    # --- TV standard / disc formats diagram -----------------------------------------------
    W, H = 1420, 540
    im = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, W, 8], fill=ACCENT)
    d.text((24, 24), "TV standard, disc type and frame rate", font=font(30), fill=INK)
    d.text((24, 66), "Pick the standard used by the TVs / players in your country. Boxes are drawn to scale (pixels).",
           font=font(19, False), fill=(80, 86, 110))
    s = 0.24
    boxes = [("DVD NTSC", "720 x 480", "29.97 fps", (230, 240, 255)),
             ("DVD PAL", "720 x 576", "25 fps", (230, 250, 235)),
             ("Blu-ray NTSC", "1920 x 1080", "29.97i or 23.976p", (220, 232, 255)),
             ("Blu-ray PAL", "1920 x 1080", "25i", (220, 245, 228))]
    x = 24
    for name, res, fps, col in boxes:
        w, h = [int(v) for v in res.split(" x ")]
        bw, bh = int(w * s), int(h * s)
        y0 = 130 + (int(1080 * s) - bh)
        d.rectangle([x, y0, x + bw, y0 + bh], fill=col, outline=ACCENT, width=3)
        d.text((x + 10, y0 + 10), name, font=font(20), fill=INK)
        d.text((x + 10, y0 + 38), res, font=font(18, False), fill=INK)
        d.text((x, 130 + int(1080 * s) + 14), fps, font=font(19), fill=ACCENT)
        x += bw + 30
    d.text((24, H - 72), "NTSC: USA, Canada, Mexico, Japan, South Korea, Philippines ...", font=font(19, False), fill=INK)
    d.text((24, H - 42), "PAL: UK, Ireland, Europe, Australia, New Zealand, most of Asia & Africa ...", font=font(19, False), fill=INK)
    im.save(os.path.join(OUT, "setting-tv-standard.png"), optimize=True)
    print("wrote docs/images/setting-tv-standard.png")


if __name__ == "__main__":
    main()
