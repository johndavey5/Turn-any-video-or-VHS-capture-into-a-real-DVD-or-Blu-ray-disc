using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace VideoDiscMaker.Core
{
    /// <summary>Platform-specific pieces (ISO writing + burning) are injected by the GUI.</summary>
    public interface IDiscBackend
    {
        /// <summary>Build an ISO/UDF image from a folder (DVD: ISO9660+UDF 1.02, BD: UDF 2.50).</summary>
        void MakeIso(string folder, string isoPath, string label, bool bluRay, Action<double> progress, CancellationToken ct);
        void Burn(string isoPath, string recorderId, Action<string> log, Action<double> progress, CancellationToken ct);
    }

    public class Pipeline
    {
        readonly Tools tools;
        readonly JobSettings s;
        readonly IDiscBackend backend;
        public Action<string> Log = _ => { };
        public Action<double, string> Progress = (_, __) => { };   // 0..1, status text

        public Pipeline(Tools tools, JobSettings settings, IDiscBackend backend)
        {
            this.tools = tools; s = settings; this.backend = backend;
        }

        static string Inv(double d) => d.ToString("0.###", CultureInfo.InvariantCulture);
        static string Q(string a) => ProcessRunner.Q(a);

        // ------------------------------------------------------------------ filter graph

        /// <summary>
        /// Builds the ffmpeg -vf chain: deinterlace → clean-up → frame-rate conversion →
        /// square-pixel normalisation → fit into the 4:3 / 16:9 picture area (pad/crop) →
        /// pad to full frame (pillar-box on Blu-ray) → scale to storage resolution → re-interlace.
        /// </summary>
        public static string BuildVideoFilter(ProbeInfo src, JobSettings s, OutputFormat f)
        {
            var chain = new List<string>();
            bool srcInterlaced = s.SourceInterlace == InterlaceMode.Interlaced ||
                                 (s.SourceInterlace == InterlaceMode.Auto && src.LooksInterlaced);

            // 1. Deinterlace to full field rate (keeps the smooth motion of VHS / camcorder video).
            if (srcInterlaced) chain.Add("bwdif=mode=send_field:parity=auto:deint=all");

            // 2. VHS noise reduction.
            if (s.Denoise) chain.Add("hqdn3d=4:3:6:4.5");

            // 3. Frame rate. If we will re-interlace, convert to the *field* rate first.
            bool reinterlace = f.Interlaced && srcInterlaced;
            chain.Add("fps=" + (reinterlace ? f.FieldRate : f.FrameRate));

            // 4. Square pixels (handles anamorphic DVD / DV sources correctly).
            if (Math.Abs(src.Sar - 1.0) > 0.01)
                chain.Add("scale=trunc(iw*sar/2)*2:ih:flags=lanczos,setsar=1");

            // 5. Fit picture into the content area while keeping its aspect ratio.
            int cw = f.ContentW, ch = f.ContentH;
            switch (s.Fit)
            {
                case FitMode.Pad:
                    chain.Add($"scale={cw}:{ch}:force_original_aspect_ratio=decrease:force_divisible_by=2:flags=lanczos");
                    chain.Add($"pad={cw}:{ch}:(ow-iw)/2:(oh-ih)/2:black");
                    break;
                case FitMode.Crop:
                    chain.Add($"scale={cw}:{ch}:force_original_aspect_ratio=increase:flags=lanczos");
                    chain.Add($"crop={cw}:{ch}");
                    break;
                default:
                    chain.Add($"scale={cw}:{ch}:flags=lanczos");
                    break;
            }

            // 6. Pillar-box 4:3 content inside a 16:9 HD frame (Blu-ray).
            if (cw != f.FrameW || ch != f.FrameH)
                chain.Add($"pad={f.FrameW}:{f.FrameH}:(ow-iw)/2:(oh-ih)/2:black");

            // 7. Storage resolution + colour matrix (BT.601 for SD discs, BT.709 for HD).
            string matrix = s.Disc == DiscType.BluRay ? "bt709" : "bt601";
            chain.Add($"scale={f.StorageW}:{f.StorageH}:flags=lanczos:out_color_matrix={matrix}:out_range=tv");

            if (s.Sharpen) chain.Add("unsharp=5:5:0.6:5:5:0.0");

            // 8. Re-interlace (two progressive field-rate frames → one top-field-first frame).
            if (reinterlace) chain.Add("interlace=scan=tff:lowpass=complex,setfield=tff");

            chain.Add("setdar=" + f.Dar);
            chain.Add("format=yuv420p");
            return string.Join(",", chain);
        }

        // ------------------------------------------------------------------ bitrates

        public class Plan
        {
            public List<ProbeInfo> Inputs = new List<ProbeInfo>();
            public OutputFormat Format;
            public double TotalSeconds;
            public int VideoKbps, AudioKbps, AudioChannels;
            public List<string> Warnings = new List<string>();
        }

        public Plan MakePlan(CancellationToken ct)
        {
            var p = new Plan { Format = OutputFormat.From(s) };
            foreach (var file in s.InputFiles)
            {
                var info = Probe.Run(tools, file, ct);
                if (info.Duration <= 0) throw new Exception("Could not read the duration of " + file);
                Log(info.ToString());
                p.Inputs.Add(info);
            }
            p.TotalSeconds = p.Inputs.Sum(i => i.Duration);

            bool dvd = s.Disc == DiscType.DVD;
            p.AudioChannels = p.Inputs.Any(i => i.AudioChannels >= 6) ? 6 : 2;
            p.AudioKbps = dvd ? (p.AudioChannels == 6 ? 448 : 192) : (p.AudioChannels == 6 ? 640 : 256);

            double totalKbps = DiscSizes.UsableBytes(s.Size) * 8.0 / 1000.0 / p.TotalSeconds;
            double video = totalKbps * 0.97 - p.AudioKbps;    // ~3% mux overhead
            int max = dvd ? 8000 : 30000;
            p.VideoKbps = (int)Math.Min(max, Math.Floor(video));

            int min = dvd ? 2500 : 8000;
            if (p.VideoKbps < 800)
                throw new Exception($"The video is too long for one {s.Size} disc " +
                                    $"({TimeSpan.FromSeconds(p.TotalSeconds):hh\\:mm\\:ss}). Pick a bigger disc or fewer files.");
            if (p.VideoKbps < min)
                p.Warnings.Add($"Total length {TimeSpan.FromSeconds(p.TotalSeconds):hh\\:mm\\:ss} only allows {p.VideoKbps} kbps video on {s.Size}; " +
                               "quality will be reduced. Consider a larger disc.");
            return p;
        }

        // ------------------------------------------------------------------ main

        public string WorkDir => Path.Combine(s.OutputFolder, SafeLabel + "_work");
        string SafeLabel => new string(s.DiscLabel.Select(c => char.IsLetterOrDigit(c) || c == '_' ? char.ToUpperInvariant(c) : '_').ToArray());

        public string Run(CancellationToken ct)
        {
            if (s.InputFiles.Count == 0) throw new Exception("Add at least one video file.");
            if (string.IsNullOrWhiteSpace(s.OutputFolder)) throw new Exception("Choose an output folder.");
            var missing = tools.Missing(s.Disc);
            if (missing.Count > 0) throw new Exception("Missing helper programs: " + string.Join(", ", missing) + ". Use the Tools tab.");

            Directory.CreateDirectory(WorkDir);
            Progress(0, "Analysing input files...");
            var plan = MakePlan(ct);
            Log("Output: " + plan.Format.Description);
            Log($"Total length {TimeSpan.FromSeconds(plan.TotalSeconds):hh\\:mm\\:ss}, video {plan.VideoKbps} kbps, " +
                $"audio AC-3 {plan.AudioChannels}ch {plan.AudioKbps} kbps");
            foreach (var w in plan.Warnings) Log("WARNING: " + w);

            // ---- encode (0..85%)
            var encoded = new List<string>();
            double done = 0;
            for (int i = 0; i < plan.Inputs.Count; i++)
            {
                var src = plan.Inputs[i];
                string ext = s.Disc == DiscType.DVD ? ".mpg" : ".mkv";
                string outFile = Path.Combine(WorkDir, $"title_{i + 1:00}{ext}");
                double startDone = done;
                Encode(src, outFile, plan, ct, frac =>
                    Progress(0.85 * (startDone + frac * src.Duration) / plan.TotalSeconds,
                             $"Encoding {i + 1}/{plan.Inputs.Count}: {Path.GetFileName(src.File)}  {frac:P0}"));
                done += src.Duration;
                encoded.Add(outFile);
            }

            // ---- author (85..95%)
            string result;
            if (s.Disc == DiscType.DVD) result = AuthorDvd(plan, encoded, ct);
            else result = AuthorBluRay(plan, encoded, ct);

            if (!s.KeepTempFiles)
            {
                try { Directory.Delete(WorkDir, true); } catch { }
            }

            // ---- burn
            if (s.BurnWhenDone)
            {
                if (!result.EndsWith(".iso", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Burning needs an ISO image; enable 'Create ISO image'.");
                Progress(0.95, "Burning disc...");
                backend.Burn(result, s.BurnRecorderId, Log,
                    f => Progress(f < 0 ? -1 : 0.95 + 0.05 * f, "Burning disc... (this can take a while, do not open the drive)"), ct);
            }
            Progress(1, "Finished");
            Log("Finished: " + result);
            return result;
        }

        // ------------------------------------------------------------------ encode

        bool SourceInterlaced(ProbeInfo src) =>
            s.SourceInterlace == InterlaceMode.Interlaced ||
            (s.SourceInterlace == InterlaceMode.Auto && src.LooksInterlaced);

        void Encode(ProbeInfo src, string outFile, Plan plan, CancellationToken ct, Action<double> frac)
        {
            var f = plan.Format;
            bool dvd = s.Disc == DiscType.DVD;
            var a = new StringBuilder("-y -hide_banner -nostats -progress pipe:1 ");
            a.Append("-i ").Append(Q(src.File)).Append(' ');
            if (!src.HasAudio) a.Append("-f lavfi -i anullsrc=r=48000:cl=stereo ");
            a.Append("-map 0:v:0 ").Append(src.HasAudio ? "-map 0:a:0 " : "-map 1:a:0 -shortest ");
            a.Append("-vf ").Append(Q(BuildVideoFilter(src, s, f))).Append(' ');

            if (dvd)
            {
                a.Append(s.Standard == TvStandard.NTSC ? "-target ntsc-dvd " : "-target pal-dvd ");
                a.Append($"-b:v {plan.VideoKbps}k -maxrate 9000k -bufsize 1835k -g {f.Gop} -bf 2 ");
                a.Append("-mbd rd -trellis 1 -cmp 2 -subcmp 2 ");
                if (f.Interlaced && SourceInterlaced(src)) a.Append("-flags +ilme+ildct -alternate_scan 1 ");   // field order comes from setfield=tff
            }
            else
            {
                var x = new List<string>
                {
                    "bluray-compat=1", "keyint=" + f.Gop, "min-keyint=1", "slices=4", "nal-hrd=vbr", "aud=1",
                    "b-pyramid=strict", "colorprim=bt709", "transfer=bt709", "colormatrix=bt709",
                    "vbv-maxrate=35000", "vbv-bufsize=30000",
                };
                if (f.Interlaced && SourceInterlaced(src)) x.Add("tff=1");                     // real 1080i
                else if (f.Interlaced) { x.Add("fake-interlaced=1"); x.Add("pic-struct=1"); } // progressive in 1080i container
                a.Append($"-c:v libx264 -preset {s.X264Preset} -profile:v high -level:v 4.1 -pix_fmt yuv420p ");
                a.Append($"-b:v {plan.VideoKbps}k -maxrate 35000k -bufsize 30000k -r {f.FrameRate} ");
                a.Append("-color_primaries bt709 -color_trc bt709 -colorspace bt709 ");
                a.Append("-x264-params ").Append(Q(string.Join(":", x))).Append(' ');
            }
            a.Append($"-aspect {f.Dar.Replace('/', ':')} ");
            a.Append($"-c:a ac3 -b:a {plan.AudioKbps}k -ar 48000 -ac {plan.AudioChannels} ");
            if (!dvd) a.Append("-f matroska ");
            a.Append(Q(outFile));

            Log("ffmpeg " + a);
            var tail = new Queue<string>();
            int code = ProcessRunner.Run(tools.FFmpeg, a.ToString(),
                line =>
                {
                    if (line.StartsWith("out_time_us=") || line.StartsWith("out_time_ms="))
                    {
                        if (long.TryParse(line.Substring(12), out var us) && src.Duration > 0)
                            frac(Math.Max(0, Math.Min(1, us / 1e6 / src.Duration)));
                    }
                },
                line => { lock (tail) { tail.Enqueue(line); if (tail.Count > 30) tail.Dequeue(); } },
                ct);
            if (code != 0)
                throw new Exception("ffmpeg failed while encoding " + Path.GetFileName(src.File) + ":\n" + string.Join("\n", tail));
            frac(1);
        }

        // ------------------------------------------------------------------ DVD

        static string Hms(double sec)
        {
            var t = TimeSpan.FromSeconds(sec);
            return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
        }

        string AuthorDvd(Plan plan, List<string> mpgs, CancellationToken ct)
        {
            Progress(0.86, "Authoring DVD (dvdauthor)...");
            string dvdDir = Path.Combine(s.OutputFolder, SafeLabel + "_DVD");
            if (Directory.Exists(dvdDir)) Directory.Delete(dvdDir, true);

            var f = plan.Format;
            var xml = new StringBuilder();
            xml.AppendLine("<dvdauthor dest=\"" + System.Security.SecurityElement.Escape(dvdDir) + "\" jumppad=\"0\">");
            xml.AppendLine("  <vmgm />");
            xml.AppendLine("  <titleset>");
            xml.AppendLine("    <titles>");
            xml.AppendLine($"      <video format=\"{(s.Standard == TvStandard.NTSC ? "ntsc" : "pal")}\" aspect=\"{f.Dar.Replace('/', ':')}\"" +
                           (f.Dar == "16/9" ? " widescreen=\"nopanscan\"" : "") + " />");
            xml.AppendLine("      <audio format=\"ac3\" />");
            xml.AppendLine("      <pgc>");
            for (int i = 0; i < mpgs.Count; i++)
            {
                var ch = new List<string> { "0" };
                if (s.ChapterMinutes > 0)
                    for (double t = s.ChapterMinutes * 60; t < plan.Inputs[i].Duration - 10; t += s.ChapterMinutes * 60)
                        ch.Add(Hms(t));
                xml.AppendLine($"        <vob file=\"{System.Security.SecurityElement.Escape(mpgs[i])}\" chapters=\"{string.Join(",", ch)}\" />");
            }
            xml.AppendLine("      </pgc>");
            xml.AppendLine("    </titles>");
            xml.AppendLine("  </titleset>");
            xml.AppendLine("</dvdauthor>");
            string xmlPath = Path.Combine(WorkDir, "dvdauthor.xml");
            File.WriteAllText(xmlPath, xml.ToString(), new UTF8Encoding(false));
            Log("dvdauthor project:\n" + xml);

            var env = s.Standard == TvStandard.NTSC ? "ntsc" : "pal";
            Environment.SetEnvironmentVariable("VIDEO_FORMAT", env.ToUpperInvariant());
            int code = ProcessRunner.Run(tools.DvdAuthor, "-x " + Q(xmlPath), Log, Log, ct, WorkDir);
            if (code != 0) throw new Exception("dvdauthor failed (exit code " + code + "). See the log.");
            Directory.CreateDirectory(Path.Combine(dvdDir, "AUDIO_TS"));
            Log("DVD folder created: " + dvdDir);

            if (!s.MakeIso) return dvdDir;
            string iso = Path.Combine(s.OutputFolder, SafeLabel + "_DVD.iso");
            Progress(0.90, "Creating DVD ISO image...");
            backend.MakeIso(dvdDir, iso, SafeLabel, false, p => Progress(0.90 + 0.05 * p, $"Creating DVD ISO image... {p:P0}"), ct);
            Log("ISO created: " + iso);
            return iso;
        }

        // ------------------------------------------------------------------ Blu-ray

        static string Ts(double sec)
        {
            var t = TimeSpan.FromSeconds(sec);
            return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}.{t.Milliseconds:000}";
        }

        string AuthorBluRay(Plan plan, List<string> mkvs, CancellationToken ct)
        {
            Progress(0.86, "Authoring Blu-ray (tsMuxeR)...");
            var chapters = new List<string>();
            double offset = 0;
            for (int i = 0; i < mkvs.Count; i++)
            {
                chapters.Add(Ts(offset));
                if (s.ChapterMinutes > 0)
                    for (double t = s.ChapterMinutes * 60; t < plan.Inputs[i].Duration - 10; t += s.ChapterMinutes * 60)
                        chapters.Add(Ts(offset + t));
                offset += plan.Inputs[i].Duration;
            }
            string joined = string.Join("+", mkvs.Select(m => "\"" + m + "\""));
            var meta = new StringBuilder();
            meta.AppendLine($"MUXOPT --no-pcr-on-video-pid --new-audio-pes --blu-ray --vbr --auto-chapters=0 " +
                            $"--custom-chapters={string.Join(";", chapters)} --vbv-len=500 --label=\"{SafeLabel}\"");
            meta.AppendLine($"V_MPEG4/ISO/AVC, {joined}, insertSEI, contSPS, track=1");
            meta.AppendLine($"A_AC3, {joined}, track=2");
            string metaPath = Path.Combine(WorkDir, "bluray.meta");
            File.WriteAllText(metaPath, meta.ToString(), new UTF8Encoding(false));
            Log("tsMuxeR project:\n" + meta);

            string target = s.MakeIso ? Path.Combine(s.OutputFolder, SafeLabel + "_BD.iso")
                                      : Path.Combine(s.OutputFolder, SafeLabel + "_BD");
            if (File.Exists(target)) File.Delete(target);
            if (Directory.Exists(target)) Directory.Delete(target, true);

            int code = ProcessRunner.Run(tools.TsMuxer, Q(metaPath) + " " + Q(target),
                l => { Log(l); TryTsProgress(l); }, Log, ct, WorkDir);
            if (code != 0) throw new Exception("tsMuxeR failed (exit code " + code + "). See the log.");
            Log("Blu-ray created: " + target);
            return target;
        }

        void TryTsProgress(string line)
        {
            // tsMuxeR prints e.g. "12.3% complete"
            int i = line.IndexOf("% complete", StringComparison.Ordinal);
            if (i > 0 && double.TryParse(line.Substring(0, i).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var pct))
                Progress(0.86 + 0.09 * pct / 100, $"Authoring Blu-ray (tsMuxeR)... {pct:0}%");
        }
    }
}
