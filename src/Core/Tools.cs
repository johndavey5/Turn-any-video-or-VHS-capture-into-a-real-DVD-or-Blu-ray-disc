using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace VideoDiscMaker.Core
{
    /// <summary>Locates (and where possible downloads) the external helper programs.</summary>
    public class Tools
    {
        public string FFmpeg, FFprobe, DvdAuthor, TsMuxer;

        static bool IsWindows => Environment.OSVersion.Platform == PlatformID.Win32NT;
        static string Exe(string name) => IsWindows ? name + ".exe" : name;

        public static string AppDir => AppDomain.CurrentDomain.BaseDirectory;

        public static string ToolsDir
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                        "VideoDiscMaker", "tools");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        public string ConfigFile => Path.Combine(Path.GetDirectoryName(ToolsDir), "tools.cfg");

        public void Locate()
        {
            var cfg = LoadConfig();
            FFmpeg = Pick(cfg, "ffmpeg", Find("ffmpeg"));
            FFprobe = Pick(cfg, "ffprobe", Find("ffprobe"));
            DvdAuthor = Pick(cfg, "dvdauthor", Find("dvdauthor", new[]
            {
                @"C:\Program Files\DVDStyler\bin", @"C:\Program Files (x86)\DVDStyler\bin",
            }));
            TsMuxer = Pick(cfg, "tsmuxer", Find("tsMuxeR", new[]
            {
                @"C:\Program Files\tsMuxeR", @"C:\Program Files (x86)\tsMuxeR",
            }) ?? Find("tsmuxer"));
        }

        string Pick(Dictionary<string, string> cfg, string key, string found)
        {
            if (cfg.TryGetValue(key, out var p) && File.Exists(p)) return p;
            return found;
        }

        Dictionary<string, string> LoadConfig()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(ConfigFile))
                    foreach (var line in File.ReadAllLines(ConfigFile))
                    {
                        int i = line.IndexOf('=');
                        if (i > 0) d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                    }
            }
            catch { }
            return d;
        }

        public void SetManual(string key, string path)
        {
            var d = LoadConfig();
            d[key] = path;
            File.WriteAllLines(ConfigFile, d.Select(kv => kv.Key + "=" + kv.Value));
            Locate();
        }

        static string Find(string name, IEnumerable<string> extraDirs = null)
        {
            string file = Exe(name);
            var dirs = new List<string> { AppDir, Path.Combine(AppDir, "tools"), ToolsDir };
            if (extraDirs != null) dirs.AddRange(extraDirs);
            foreach (var d in dirs)
            {
                try
                {
                    if (!Directory.Exists(d)) continue;
                    var direct = Path.Combine(d, file);
                    if (File.Exists(direct)) return direct;
                    // only search sub-folders of our own tools folders (not e.g. the whole Downloads folder)
                    if (d == AppDir) continue;
                    var hit = Directory.EnumerateFiles(d, file, SearchOption.AllDirectories).FirstOrDefault();
                    if (hit != null) return hit;
                }
                catch { }
            }
            foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                try
                {
                    var p = Path.Combine(d.Trim('"'), file);
                    if (File.Exists(p)) return p;
                }
                catch { }
            }
            return null;
        }

        // ------------------------------------------------------------------ downloads

        public const string FFmpegUrl =
            "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip";
        public const string TsMuxerReleasesApi = "https://api.github.com/repos/justdan96/tsMuxer/releases?per_page=20";

        static WebClient NewClient()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var wc = new WebClient();
            wc.Headers[HttpRequestHeader.UserAgent] = "VideoDiscMaker/1.0";
            return wc;
        }

        public static void Download(string url, string dest, Action<int> progress)
        {
            using (var wc = NewClient())
            {
                var done = new System.Threading.ManualResetEvent(false);
                Exception err = null;
                wc.DownloadProgressChanged += (s, e) => progress?.Invoke(e.ProgressPercentage);
                wc.DownloadFileCompleted += (s, e) => { err = e.Error; done.Set(); };
                wc.DownloadFileAsync(new Uri(url), dest);
                done.WaitOne();
                if (err != null) throw err;
            }
        }

        /// <summary>Extract the named exe files (searching all sub-folders of the zip) into ToolsDir.</summary>
        static void ExtractExes(string zip, string destDir, params string[] exeNames)
        {
            using (var z = ZipFile.OpenRead(zip))
            {
                foreach (var name in exeNames)
                {
                    var entries = z.Entries.Where(e => e.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
                    // prefer a 64-bit Windows build if the archive holds several platforms
                    var entry = entries.FirstOrDefault(e => e.FullName.IndexOf("w64", StringComparison.OrdinalIgnoreCase) >= 0)
                                ?? entries.FirstOrDefault();
                    if (entry == null) throw new Exception($"{name} not found inside {Path.GetFileName(zip)}");
                    entry.ExtractToFile(Path.Combine(destDir, name), true);
                }
            }
        }

        public void DownloadFFmpeg(Action<string> log, Action<int> progress)
        {
            string zip = Path.Combine(Path.GetTempPath(), "vdm_ffmpeg.zip");
            log("Downloading FFmpeg (about 200 MB) from " + FFmpegUrl);
            Download(FFmpegUrl, zip, progress);
            log("Extracting ffmpeg.exe / ffprobe.exe ...");
            ExtractExes(zip, ToolsDir, "ffmpeg.exe", "ffprobe.exe");
            File.Delete(zip);
            Locate();
        }

        public void DownloadTsMuxer(Action<string> log, Action<int> progress)
        {
            log("Looking up the latest tsMuxeR release on GitHub ...");
            string json;
            using (var wc = NewClient()) json = wc.DownloadString(TsMuxerReleasesApi);
            // pick the first zip asset that looks like a Windows build (or a multi-platform zip)
            var urls = Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+\\.zip)\"")
                            .Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            string url = urls.FirstOrDefault(u => Regex.IsMatch(u, "w64|win64|windows", RegexOptions.IgnoreCase))
                         ?? urls.FirstOrDefault();
            if (url == null) throw new Exception("Could not find a tsMuxeR download. Please download it manually from https://github.com/justdan96/tsMuxer/releases");
            string zip = Path.Combine(Path.GetTempPath(), "vdm_tsmuxer.zip");
            log("Downloading " + url);
            Download(url, zip, progress);
            ExtractExes(zip, ToolsDir, "tsMuxeR.exe");
            File.Delete(zip);
            Locate();
        }

        public List<string> Missing(DiscType disc)
        {
            var m = new List<string>();
            if (FFmpeg == null) m.Add("ffmpeg");
            if (FFprobe == null) m.Add("ffprobe");
            if (disc == DiscType.DVD && DvdAuthor == null) m.Add("dvdauthor");
            if (disc == DiscType.BluRay && TsMuxer == null) m.Add("tsMuxeR");
            return m;
        }
    }
}
