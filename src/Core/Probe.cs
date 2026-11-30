using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace VideoDiscMaker.Core
{
    public static class Probe
    {
        static double Ratio(string r, double def)
        {
            if (string.IsNullOrEmpty(r) || r == "N/A") return def;
            var parts = r.Split(':', '/');
            if (parts.Length == 2 &&
                double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var a) &&
                double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var b) && a > 0 && b > 0)
                return a / b;
            return double.TryParse(r, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;
        }

        static Dictionary<string, string> KV(string text)
        {
            var d = new Dictionary<string, string>();
            foreach (var line in text.Split('\n'))
            {
                int i = line.IndexOf('=');
                if (i > 0)
                {
                    var k = line.Substring(0, i).Trim();
                    if (!d.ContainsKey(k)) d[k] = line.Substring(i + 1).Trim();
                }
            }
            return d;
        }

        public static ProbeInfo Run(Tools tools, string file, CancellationToken ct)
        {
            var q = (Func<string, string>)ProcessRunner.Q;
            var v = KV(ProcessRunner.Capture(tools.FFprobe,
                "-v error -select_streams v:0 -show_entries stream=width,height,sample_aspect_ratio,r_frame_rate,avg_frame_rate,field_order:format=duration " +
                "-of default=nw=1 " + q(file), ct));
            var a = KV(ProcessRunner.Capture(tools.FFprobe,
                "-v error -select_streams a:0 -show_entries stream=channels -of default=nw=1 " + q(file), ct));

            if (!v.ContainsKey("width")) throw new Exception("No video stream found in " + file);

            var info = new ProbeInfo { File = file };
            int.TryParse(v["width"], out info.Width);
            int.TryParse(v["height"], out info.Height);
            info.Sar = Ratio(v.TryGetValue("sample_aspect_ratio", out var sar) ? sar : null, 1.0);
            if (info.Sar <= 0.1 || info.Sar > 10) info.Sar = 1.0;

            string fr = v.TryGetValue("avg_frame_rate", out var avg) && Ratio(avg, 0) > 0 ? avg
                      : (v.TryGetValue("r_frame_rate", out var rfr) ? rfr : "25/1");
            info.FpsRational = fr;
            info.Fps = Ratio(fr, 25);
            info.FieldOrder = v.TryGetValue("field_order", out var fo) ? fo : "unknown";
            info.Duration = Ratio(v.TryGetValue("duration", out var du) ? du : null, 0);
            info.HasAudio = a.ContainsKey("channels");
            if (info.HasAudio) int.TryParse(a["channels"], out info.AudioChannels);
            return info;
        }
    }
}
