# Video Disc Maker

**Turn any video or VHS capture into a real DVD or Blu-ray disc.**

Video Disc Maker is a free Windows program. It takes your video files (phone videos, camera clips, digitised VHS tapes and so on), converts and **upscales** them to a disc format that standalone players accept (**DVD** or **Blu-ray**, **NTSC** or **PAL**, at the correct frame rate), and **burns** the disc for you.
It keeps old **4:3 VHS** pictures in 4:3 and **16:9 HD** pictures in 16:9, so nothing comes out stretched.

![Video Disc Maker main window converting a VHS tape](docs/images/screenshot-converting.png)

<p align="center">
  <a href="../../releases/latest"><b>⬇ Download the latest version (Windows 10 / 11)</b></a>
</p>

---

## Contents

1. [Features](#features)
2. [Download and install](#download-and-install)
3. [First start: helper tools](#first-start-helper-tools)
4. [How to use it, step by step](#how-to-use-it-step-by-step)
5. [Every setting explained, with pictures](#every-setting-explained-with-pictures)
6. [Recommended settings](#recommended-settings)
7. [Burning the disc](#burning-the-disc)
8. [What files you get](#what-files-you-get)
9. [Troubleshooting](#troubleshooting)
10. [Technical details](#technical-details)
11. [Building from source](#building-from-source)

---

## Features

| | |
|---|---|
| **Inputs** | MP4, M4V, MKV, AVI, MOV, WMV, MPG, VOB, TS, M2TS, MTS, DV, FLV, WebM, 3GP and more: anything FFmpeg can read |
| **DVD output** | DVD-Video: NTSC 720×480 at 29.97 fps, PAL 720×576 at 25 fps, MPEG-2 video, Dolby Digital (AC-3) audio |
| **Blu-ray output** | Full HD 1920×1080: NTSC 29.97i or 23.976p, PAL 25i, H.264 video, Dolby Digital (AC-3) audio |
| **Aspect ratio** | 4:3 (VHS / old TV) or 16:9 (widescreen / HD), with black bars, crop or stretch for mismatched shapes |
| **Upscaling** | High-quality Lanczos scaling, optional sharpening |
| **VHS tools** | Proper deinterlace / re-interlace for smooth motion, VHS noise reduction |
| **Frame rate** | Converts between PAL, NTSC, film and phone rates |
| **Fits the disc** | Picks the bitrate automatically for DVD-5, DVD-9, BD-25 or BD-50 |
| **Chapters** | One at the start of every video plus one every N minutes |
| **Burning** | Burns with Windows' built-in burning engine (IMAPI2), or saves an ISO / folder for later |

---

## Download and install

1. Open the [**Releases**](../../releases/latest) page and download `VideoDiscMaker-vX.Y.Z-win.zip`.
2. Right-click the zip and choose **Extract All…**.
3. Double-click **`VideoDiscMaker.exe`**.

There is nothing else to install. The program runs on the .NET Framework 4.8, which is built into Windows 10 and 11.

> **Windows SmartScreen** may say "Windows protected your PC" because the program is not code-signed.
> Click **More info**, then **Run anyway**.

---

## First start: helper tools

Video Disc Maker uses three free, well-known programs to do the heavy work. Click **Helper tools…** to see their status:

![Helper tools window](docs/images/screenshot-helper-tools.png)

| Tool | Needed for | How to get it |
|---|---|---|
| **FFmpeg** (and FFprobe) | everything: reading, upscaling and encoding | On first start the program asks *"Download FFmpeg now?"*. Click **Yes** (about 200 MB, one time only). You can also use **Download** in this window. |
| **tsMuxeR** | Blu-ray discs | Click **Download** next to tsMuxeR. |
| **dvdauthor** | DVD discs | Install the free [**DVDStyler**](https://www.dvdstyler.org/en/downloads), which includes `dvdauthor.exe`, and Video Disc Maker finds it automatically. Or use **Browse…** to point at a `dvdauthor.exe` you already have. |

A green path means the tool was found; red "not found" means it is missing.
The tools are stored in `%LOCALAPPDATA%\VideoDiscMaker\tools`. You can also place them next to `VideoDiscMaker.exe`.

---

## How to use it, step by step

This is the main window when you open the program:

![Main window](docs/images/screenshot-main-window.png)

### Step 1: add your videos

* Click **Add videos…**, or **drag and drop** files (or a whole folder) onto the window.
* Each file is analysed right away. The **Details** column shows its size, shape (DAR), frame rate, whether it is interlaced, its length and its audio.
* Videos play **one after another** on the disc, in the order shown. Use **Move up / Move down** to reorder, and **Remove** or **Clear** to take them off the list.

### Step 2: choose the disc format

Choose the disc type, the TV standard, the aspect ratio and the other options (each one is [explained below](#every-setting-explained-with-pictures)).
The green **Result** line always shows exactly what will be made, for example *"DVD-Video PAL 720x576 25i (50 fields), 4:3"*.

Example: a **VHS tape → PAL DVD** with noise reduction:

![VHS to DVD settings](docs/images/screenshot-vhs-to-dvd.png)

Example: an **HD video → NTSC Blu-ray**:

![HD video to Blu-ray settings](docs/images/screenshot-hd-to-bluray.png)

### Step 3: choose output and burning options

* **Output folder**: where the disc files and ISO image are saved.
* **Disc name**: the volume label (up to 15 letters or digits).
* **Chapter every N minutes**: 0 means chapters only at the start of each video.
* **Create ISO image**: makes a single `.iso` file (needed for burning).
* **Burn to disc when finished**: tick it and choose your **Burner drive** to burn automatically.
* **Keep intermediate encoded files**: keeps the temporary MPEG-2 / H.264 files (usually not needed).

### Step 4: click **▶ Convert & create disc**

The progress bar and log show what is happening: analysing, encoding each video, authoring the disc, building the ISO and burning.
You can press **Cancel** at any time.

![Converting](docs/images/screenshot-converting.png)

When it finishes, the program offers to open the output folder:

![Finished](docs/images/screenshot-finished.png)

> **How long does it take?** DVD encoding usually runs at about real time or faster. Blu-ray at **Slow (best quality)** can take
> 1 to 3 times the video's length, depending on your PC. Choose **Fast** for quicker results.

---

## Every setting explained, with pictures

All pictures below are real frames produced by the program's own conversion code (see [`docs/scripts`](docs/scripts)), using two sample clips:
a drawn "1994 home video" VHS capture (4:3, PAL, interlaced, noisy) and a clean 16:9 HD "beach trip" clip.

### Disc type: DVD or Blu-ray

| Option | What you get | Plays on |
|---|---|---|
| **DVD** | Standard definition MPEG-2, 720×480 (NTSC) or 720×576 (PAL). Up to about 2 hours on a 4.7 GB DVD at good quality. | Every DVD and Blu-ray player, game consoles, PCs |
| **Blu-ray** | Full HD H.264, **upscaled to 1920×1080**. Several hours fit on a 25 GB disc. | Blu-ray players, PS3/PS4/PS5, Xbox One/Series X (not DVD-only players) |

Blu-ray upscales the picture to 1080 lines, so it holds much more detail than a DVD:

![Disc type comparison](docs/images/setting-disc-type.png)

> Upscaling cannot invent detail that was never on the tape, but Blu-ray avoids the extra softness a DVD player or TV adds when it
> enlarges a DVD, and it stores the picture at much higher quality.

### TV standard: NTSC or PAL

Choose the standard used by the **TVs and disc players in your country**, not the one your tape was recorded in. The program converts between them.

![TV standards and frame sizes](docs/images/setting-tv-standard.png)

* **NTSC**: USA, Canada, Mexico, Japan, South Korea, Philippines and others. 29.97 frames per second.
* **PAL**: UK, Ireland, Europe, Australia, New Zealand, most of Asia, Africa and South America. 25 frames per second.

> Most modern Blu-ray players are region-free for the TV standard. DVD players outside Europe often cannot play PAL, so if you are unsure, use the local standard.

### Aspect ratio: 4:3 or 16:9

* **4:3 (VHS tapes / old TV)**: the almost-square shape of old TVs, camcorders and VHS.
* **16:9 (widescreen / HD)**: the shape of modern TVs, phones (held sideways) and HD cameras.

On **Blu-ray**, the disc is always a 16:9 HD frame. With **4:3** selected, your tape is upscaled to 1440×1080 and placed in the middle with black side bars, so people still look normal:

![Blu-ray 4:3 vs 16:9](docs/images/setting-bluray-aspect.png)

### Picture fit

This controls what happens when a video's shape does **not** match the aspect ratio you chose:

![Aspect ratio and picture fit](docs/images/setting-aspect-fit.png)

| Option | Result |
|---|---|
| **Keep the whole picture (add black bars)**, recommended | Nothing is cut off and nothing is distorted. Bars appear top/bottom (letterbox) or left/right (pillarbox). |
| **Fill the screen (crop edges)** | No bars, but the edges of the picture are cut off. |
| **Stretch (distorts picture)** | Fills the screen by squashing or stretching. People look too fat or too thin. Not recommended. |

### Frame rate

| Option | When to use |
|---|---|
| **Standard TV rate (NTSC 29.97 / PAL 25)** | Almost always. Home videos, VHS, phones, TV recordings. |
| **Film 23.976p (Blu-ray NTSC only)** | Movies or footage shot at 24 fps (cinema-style cameras). |

Videos recorded at other rates (for example 25 fps PAL tapes on an NTSC disc, 30 or 60 fps phone video on a PAL disc) are converted automatically.
Interlaced sources are converted field by field, so motion stays smooth.

### Source video: Auto-detect, Interlaced or Progressive

VHS, Video8/Hi8, MiniDV camcorders and TV recordings are **interlaced**: each frame holds two half-pictures (fields) taken 1/50 or 1/60 of a second apart.
Phones, PCs, modern cameras and films are **progressive**.

* **Auto-detect** reads this from the file and is right most of the time.
* Choose **Interlaced** for VHS / camcorder captures if you see "comb" lines on moving things (some capture devices don't mark their files correctly).
* Choose **Progressive** for phone and computer video.

![Interlaced vs progressive](docs/images/setting-source-interlaced.png)

### Disc size

| Option | Capacity | About how much video fits (good quality) |
|---|---|---|
| **DVD-5** (single layer) | 4.7 GB | up to about 2 hours |
| **DVD-9** (dual layer, DVD+R DL) | 8.5 GB | up to about 4 hours |
| **BD-25** (single layer) | 25 GB | up to about 4 to 6 hours of HD |
| **BD-50** (dual layer) | 50 GB | up to about 8 to 12 hours of HD |

The program calculates the best bitrate to fill the disc. If your videos are too long for the disc it tells you before it starts.
If quality would drop too much it shows a warning in the log, and you can then choose a bigger disc.

### Blu-ray encoder speed

**Slow (best quality)** is the default. **Medium** and **Fast** finish sooner with slightly lower quality at the same size. **Very slow** gives the best quality but takes a long time. (DVD encoding is not affected.)

### Enhance options

**VHS noise reduction** removes the grain and "snow" of tape recordings. Use it for VHS and old camcorders, and leave it off for clean HD video.

![Noise reduction](docs/images/setting-denoise.png)

**Sharpen after upscaling** adds a little crispness to edges after the picture is enlarged. Useful for soft tapes; leave it off if the video already looks sharp.

![Sharpen](docs/images/setting-sharpen.png)

**Interlaced output (best for VHS on TVs)**, on by default, keeps interlaced sources interlaced on the disc, so motion is as smooth as the original tape.
(On Blu-ray the 1080-line HD formats for 25 and 29.97 fps are interlaced by definition, so this is always on there.)

---

## Recommended settings

| You have… | Disc type | Aspect | Source video | Enhance |
|---|---|---|---|---|
| **VHS / VHS-C / Video8 / Hi8 tape captures** | DVD, or Blu-ray for upscaling | **4:3** | **Interlaced** | Noise reduction ✔, Sharpen (Blu-ray) ✔ |
| **MiniDV camcorder (4:3)** | DVD or Blu-ray | 4:3 | Auto / Interlaced | Sharpen optional |
| **MiniDV / HDV widescreen** | DVD or Blu-ray | 16:9 | Auto | none |
| **Phone or camera HD video** | Blu-ray (best) or DVD | **16:9** | Progressive / Auto | none |
| **Old TV recordings** | DVD | 4:3 | Interlaced | Noise reduction ✔ |
| **Movies (24 fps)** | Blu-ray | 16:9 | Progressive | Frame rate: Film 23.976p (NTSC) |

Choose **NTSC** or **PAL** to match the players in your country.

---

## Burning the disc

* Put a **blank** disc in your burner: **DVD-R / DVD+R** (or DVD+R DL for DVD-9) for DVDs, and **BD-R** (or BD-R DL for BD-50) for Blu-ray.
* Tick **Burn to disc when finished** and choose the **Burner drive**. Click **Refresh** if you connected a drive after starting the program.
* The disc is finalised (closed) so it plays in standalone players, and it is ejected when done.
* **Burn an existing ISO…** burns any `.iso` you already have, for example to make a second copy.
* If no burner is detected, the program opens Windows' own **Disc Image Burner** instead.

> Rewritable discs (DVD±RW, BD-RE) must be blank. Erase them first in Windows Explorer if needed.

---

## What files you get

In the output folder:

| Disc | Files |
|---|---|
| **DVD** | `NAME_DVD\VIDEO_TS\…` (the DVD-Video folder) and `NAME_DVD.iso` |
| **Blu-ray** | `NAME_BD.iso`, or a `NAME_BD\BDMV\…` folder if *Create ISO image* is unticked |

You can test an ISO before burning: in Windows, double-click it to mount it, then play it with a player such as VLC (*Media → Open Disc*).

---

## Troubleshooting

| Problem | Fix |
|---|---|
| *"Missing helper programs: dvdauthor"* | Install [DVDStyler](https://www.dvdstyler.org/en/downloads) (free), or use **Helper tools → Browse…** to point at `dvdauthor.exe`. |
| *"Missing helper programs: tsMuxeR"* or *"ffmpeg"* | **Helper tools… → Download**. If your network blocks it, download it manually and use **Browse…**. |
| Comb lines / jagged edges on movement | Set **Source video** to **Interlaced**. |
| Picture looks squashed or stretched | Use **Picture fit → Keep the whole picture**, and check that **Aspect ratio** matches your video. |
| *"The video is too long for one … disc"* | Choose a bigger disc (DVD-9 / BD-50) or put fewer videos on each disc. |
| DVD plays on the PC but not on the TV's player | Make sure the **TV standard** matches your country, and use DVD-R / DVD+R (not RW) discs. |
| *"Insert a blank recordable disc"* | The disc is not blank or not supported by the drive. Try a new blank disc. |
| Anything else | The log at the bottom of the window shows the exact error; you can copy it from there. |

---

## Technical details

* **DVD**: MPEG-2 (Main profile), 720×480 / 720×576, VBR up to 9 Mbit/s, GOP 15 (NTSC) / 12 (PAL), interlaced TFF or progressive; AC-3 48 kHz (192 kbit/s stereo or 448 kbit/s 5.1); authored with dvdauthor (single title set, chapters); ISO 9660 + UDF 1.02 bridge image.
* **Blu-ray**: H.264 High profile level 4.1, x264 `--bluray-compat`, VBV 35 Mbit/s, 4 slices; 1080i (true TFF interlaced, or progressive frames in an interlaced stream via `--fake-interlaced` + `--pic-struct`) or 1080p23.976; AC-3 48 kHz (256 kbit/s stereo or 640 kbit/s 5.1); muxed to BDMV / ISO with tsMuxeR.
* **Processing chain**: bwdif deinterlace (field rate) → optional hqdn3d noise reduction → frame-rate conversion → square-pixel normalisation → Lanczos fit (pad / crop / stretch) to the 4:3 or 16:9 picture area → pillar-box into the HD frame → colour matrix (BT.601 for DVD, BT.709 for Blu-ray) → optional unsharp → re-interlace (TFF) → aspect flag.
* **Burning**: Windows IMAPI2 (`MsftDiscFormat2Data`), images built with IMAPI2FS.

## Building from source

Requirements: the .NET SDK 8 or newer (on Windows, Linux or macOS; the exe targets .NET Framework 4.8 through reference assemblies).

```bash
dotnet build src/VideoDiscMaker.csproj -c Release
```

The program is written to `src/bin/Release/net48/VideoDiscMaker.exe`.

* `src/Core`: the conversion engine (probing, filter graphs, encoding, authoring). It is platform-independent.
* `src/Windows`: the Windows Forms interface and the IMAPI2 burning code.
* `tools/CoreCli`: a cross-platform command-line front-end to the engine, used for testing and for the pictures in this README.
* `docs/scripts`: scripts that generate the sample clips and the comparison pictures.
* `.github/workflows/build.yml`: builds the exe on Windows, runs a real Blu-ray and DVD conversion, takes the screenshots in this README and publishes releases when a `v*` tag is pushed.

## Credits

Video Disc Maker runs these excellent free programs as external tools:
[FFmpeg](https://ffmpeg.org) (LGPL/GPL), [dvdauthor](https://github.com/ldo/dvdauthor) (GPL) and [tsMuxeR](https://github.com/justdan96/tsMuxer) (Apache 2.0).
