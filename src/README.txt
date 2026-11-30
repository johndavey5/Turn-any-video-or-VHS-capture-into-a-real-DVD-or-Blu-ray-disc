VIDEO DISC MAKER 1.0  -  upscale & burn videos to DVD or Blu-ray (NTSC / PAL)
==============================================================================

WHAT IT DOES
  * Takes MP4, MKV, AVI, MOV, WMV, MPG, VOB, TS/M2TS, DV, FLV, WebM ... (anything FFmpeg reads)
  * Converts / upscales to a real, player-compatible disc:
      DVD-Video  NTSC 720x480 29.97 fps   |  PAL 720x576 25 fps     (MPEG-2 + Dolby Digital AC-3)
      Blu-ray    NTSC 1920x1080 29.97i or 23.976p  |  PAL 1920x1080 25i  (H.264 + AC-3)
  * Keeps the aspect ratio:
      4:3  (VHS tapes)  -> DVD flagged 4:3; on Blu-ray the picture is upscaled to 1440x1080
                           and centred in the HD frame with black side bars (never stretched)
      16:9 (HD)         -> DVD flagged 16:9 widescreen; Blu-ray full 1920x1080
    Videos with a different shape get black bars (or can be cropped / stretched if you prefer).
  * Correct frame-rate conversion between PAL/NTSC/film/phone rates. Interlaced VHS / camcorder
    video is deinterlaced to full motion, upscaled, and re-interlaced, so movement stays smooth.
  * Optional VHS noise reduction and sharpening.
  * Automatic bitrate so everything fits the disc (DVD-5, DVD-9, BD-25, BD-50), chapters.
  * Creates a VIDEO_TS folder / ISO (DVD) or ISO (Blu-ray) and burns it with Windows' built-in
    burning engine. "Burn an existing ISO..." burns any image you already have.

REQUIREMENTS
  * Windows 10 or 11 (Windows 7/8.1 with .NET Framework 4.8 also works). Nothing to install.
  * Free helper programs (the app helps you get them - click "Helper tools..."):
      - FFmpeg     : downloaded automatically on first start (about 200 MB, once).
      - tsMuxeR    : for Blu-ray. Click "Download" in Helper tools.
      - dvdauthor  : for DVD. Install the free DVDStyler (https://www.dvdstyler.org) - it contains
                     dvdauthor.exe and Video Disc Maker finds it automatically. Or put dvdauthor.exe
                     next to VideoDiscMaker.exe, or use "Browse..." in Helper tools.

HOW TO USE
  1. Run VideoDiscMaker.exe. (Windows SmartScreen may warn because the program is not signed:
     click "More info" -> "Run anyway".)
  2. Drag your videos into the list (they play one after another on the disc).
  3. Choose DVD or Blu-ray, NTSC or PAL, and 4:3 (VHS) or 16:9 (HD).
     VHS tips: 4:3, Source video = Interlaced, tick "VHS noise reduction".
  4. Pick the disc size, output folder and disc name.
  5. Tick "Burn to disc when finished" and choose your burner, or leave it off to just make the ISO.
  6. Click "Convert & create disc". Encoding takes a while (roughly real time for DVD, longer for
     Blu-ray at "Slow" quality).

OUTPUT FILES (in the output folder)
  DVD:      <NAME>_DVD\VIDEO_TS\...   and   <NAME>_DVD.iso
  Blu-ray:  <NAME>_BD.iso   (or <NAME>_BD\BDMV\... folder if "Create ISO" is unticked)

LICENSES
  Video Disc Maker is free. FFmpeg (GPL), dvdauthor (GPL) and tsMuxeR (Apache 2.0) are separate
  programs by their respective authors and are only run as external tools.
