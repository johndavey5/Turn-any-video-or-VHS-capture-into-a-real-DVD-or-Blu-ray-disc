using System;
using System.Diagnostics;
using System.Text;
using System.Threading;

namespace VideoDiscMaker.Core
{
    public static class ProcessRunner
    {
        /// <summary>Quote one argument for the Windows command line (also fine on Linux/Mono).</summary>
        public static string Q(string a)
        {
            if (string.IsNullOrEmpty(a)) return "\"\"";
            if (a.IndexOfAny(new[] { ' ', '\t', '"', ';', '&', '(', ')', ',' }) < 0) return a;
            var sb = new StringBuilder("\"");
            int bs = 0;
            foreach (char c in a)
            {
                if (c == '\\') { bs++; continue; }
                if (c == '"') { sb.Append('\\', bs * 2 + 1); sb.Append('"'); bs = 0; continue; }
                sb.Append('\\', bs); bs = 0; sb.Append(c);
            }
            sb.Append('\\', bs * 2);
            sb.Append('"');
            return sb.ToString();
        }

        /// <summary>Run a process, streaming stdout/stderr lines to callbacks. Returns the exit code.</summary>
        public static int Run(string exe, string args, Action<string> onStdout, Action<string> onStderr,
                              CancellationToken ct, string workDir = null)
        {
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            if (workDir != null) psi.WorkingDirectory = workDir;

            using (var p = new Process { StartInfo = psi, EnableRaisingEvents = true })
            {
                var outDone = new ManualResetEvent(false);
                var errDone = new ManualResetEvent(false);
                p.OutputDataReceived += (s, e) => { if (e.Data == null) outDone.Set(); else onStdout?.Invoke(e.Data); };
                p.ErrorDataReceived += (s, e) => { if (e.Data == null) errDone.Set(); else onStderr?.Invoke(e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();

                using (ct.Register(() => { try { if (!p.HasExited) p.Kill(); } catch { } }))
                {
                    p.WaitForExit();
                    outDone.WaitOne(5000);
                    errDone.WaitOne(5000);
                }
                ct.ThrowIfCancellationRequested();
                return p.ExitCode;
            }
        }

        public static string Capture(string exe, string args, CancellationToken ct)
        {
            var sb = new StringBuilder();
            var err = new StringBuilder();
            int code = Run(exe, args, l => sb.AppendLine(l), l => err.AppendLine(l), ct);
            if (code != 0) throw new Exception($"{System.IO.Path.GetFileName(exe)} failed ({code}): {err}");
            return sb.ToString();
        }
    }
}
