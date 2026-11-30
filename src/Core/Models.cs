using System;
using System.Collections.Generic;

namespace VideoDiscMaker.Core
{
    public enum DiscType { DVD, BluRay }
    public enum TvStandard { NTSC, PAL }
    public enum AspectMode { Aspect4x3, Aspect16x9 }
    public enum FitMode { Pad, Crop, Stretch }
    public enum InterlaceMode { Auto, Interlaced, Progressive }

    /// <summary>Frame-rate choice. Auto = the standard's native video rate (29.97 / 25).</summary>
    public enum RateMode { Auto, Film23976 }

    public enum DiscSize { DVD5, DVD9, BD25, BD50 }

    public class JobSettings
    {
        public List<string> InputFiles = new List<string>();
        public string OutputFolder = "";
        public string DiscLabel = "MY_VIDEO";

        public DiscType Disc = DiscType.DVD;
        public TvStandard Standard = TvStandard.NTSC;
        public AspectMode Aspect = AspectMode.Aspect4x3;
        public FitMode Fit = FitMode.Pad;
        public InterlaceMode SourceInterlace = InterlaceMode.Auto;
        public RateMode Rate = RateMode.Auto;
        public DiscSize Size = DiscSize.DVD5;

        public bool Denoise;          // VHS clean-up (hqdn3d)
        public bool Sharpen;          // mild unsharp after upscale
        public bool InterlacedOutput = true; // keep/produce interlaced video for TV standards
        public int ChapterMinutes = 5;
        public string X264Preset = "slow";

        public bool MakeIso = true;
        public bool BurnWhenDone;
        public string BurnRecorderId; // IMAPI2 unique recorder id
        public bool KeepTempFiles;
    }

    public class ProbeInfo
    {
        public string File;
        public int Width, Height;
        public double Sar = 1.0;       // sample (pixel) aspect ratio
        public double Fps = 25;
        public string FpsRational = "25/1";
        public string FieldOrder = "unknown";
        public double Duration;        // seconds
        public bool HasAudio;
        public int AudioChannels;

        public bool LooksInterlaced =>
            FieldOrder == "tt" || FieldOrder == "bb" || FieldOrder == "tb" || FieldOrder == "bt";

        public double DisplayAspect => Height == 0 ? 0 : Width * Sar / Height;

        public override string ToString() =>
            $"{System.IO.Path.GetFileName(File)}: {Width}x{Height} SAR {Sar:0.###} (DAR {DisplayAspect:0.###}), " +
            $"{Fps:0.###} fps, field order {FieldOrder}, {TimeSpan.FromSeconds(Duration):hh\\:mm\\:ss}, " +
            (HasAudio ? $"audio {AudioChannels}ch" : "no audio");
    }

    /// <summary>Everything that follows from Disc + Standard + Aspect + Rate.</summary>
    public class OutputFormat
    {
        public int StorageW, StorageH;     // pixels in the encoded stream
        public int FrameW, FrameH;         // square-pixel canvas of the full frame
        public int ContentW, ContentH;     // square-pixel area the picture is fitted into
        public string Dar;                 // flagged display aspect ("4/3" / "16/9")
        public string FrameRate;           // e.g. "30000/1001"
        public string FieldRate;           // e.g. "60000/1001"
        public int Gop;                    // max keyframe interval
        public bool Interlaced;            // encode as interlaced (TFF)
        public string Description;

        public static OutputFormat From(JobSettings s)
        {
            var f = new OutputFormat();
            bool ntsc = s.Standard == TvStandard.NTSC;
            bool wide = s.Aspect == AspectMode.Aspect16x9;
            // 23.976p is only offered for Blu-ray (DVD would need soft-pulldown flags).
            bool film = ntsc && s.Rate == RateMode.Film23976 && s.Disc == DiscType.BluRay;

            if (s.Disc == DiscType.DVD)
            {
                f.StorageW = 720;
                f.StorageH = ntsc ? 480 : 576;
                f.FrameH = f.StorageH;
                f.FrameW = wide ? (ntsc ? 854 : 1024) : (ntsc ? 640 : 768);
                f.ContentW = f.FrameW; f.ContentH = f.FrameH;
                f.Dar = wide ? "16/9" : "4/3";
            }
            else
            {
                // Blu-ray: always upscale to full HD 1920x1080 (16:9 frame).
                // 4:3 material is kept 4:3 by pillar-boxing it into 1440x1080.
                f.StorageW = 1920; f.StorageH = 1080;
                f.FrameW = 1920; f.FrameH = 1080;
                f.ContentW = wide ? 1920 : 1440; f.ContentH = 1080;
                f.Dar = "16/9";
            }

            if (film)
            {
                f.FrameRate = "24000/1001"; f.FieldRate = "48000/1001"; f.Gop = 24;
                f.Interlaced = false;
            }
            else if (ntsc)
            {
                f.FrameRate = "30000/1001"; f.FieldRate = "60000/1001"; f.Gop = s.Disc == DiscType.DVD ? 15 : 30;
                f.Interlaced = s.InterlacedOutput || s.Disc == DiscType.BluRay; // BD has no 1080p29.97
            }
            else
            {
                f.FrameRate = "25/1"; f.FieldRate = "50/1"; f.Gop = s.Disc == DiscType.DVD ? 12 : 25;
                f.Interlaced = s.InterlacedOutput || s.Disc == DiscType.BluRay; // BD has no 1080p25
            }

            string rateTxt = film ? "23.976p" : (ntsc ? (f.Interlaced ? "29.97i (59.94 fields)" : "29.97p")
                                                    : (f.Interlaced ? "25i (50 fields)" : "25p"));
            string aspTxt = s.Disc == DiscType.BluRay && !wide ? "4:3 picture pillar-boxed in 16:9" : (wide ? "16:9" : "4:3");
            f.Description = $"{(s.Disc == DiscType.DVD ? "DVD-Video" : "Blu-ray")} {s.Standard} {f.StorageW}x{f.StorageH} {rateTxt}, {aspTxt}";
            return f;
        }
    }

    public static class DiscSizes
    {
        /// <summary>Usable bytes we allow ourselves to fill (with safety margin).</summary>
        public static long UsableBytes(DiscSize d)
        {
            switch (d)
            {
                case DiscSize.DVD5: return 4_480_000_000L;   // nominal 4,700,372,992
                case DiscSize.DVD9: return 8_100_000_000L;   // nominal 8,543,666,176
                case DiscSize.BD25: return 23_500_000_000L;  // nominal 25,025,314,816
                case DiscSize.BD50: return 47_500_000_000L;  // nominal 50,050,629,632
            }
            return 4_480_000_000L;
        }
    }
}
