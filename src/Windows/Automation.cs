using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using VideoDiscMaker.Core;

namespace VideoDiscMaker.Windows
{
    /// <summary>
    /// Hidden documentation mode:  VideoDiscMaker.exe --screenshots OUTDIR --vhs FILE --hd FILE --work DIR
    /// Drives the real UI, runs a real conversion and saves PNG screenshots of the window.
    /// Used by the GitHub Actions workflow to produce the pictures in README.md.
    /// </summary>
    static class Automation
    {
        static string Arg(string[] a, string name)
        {
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        public static bool TryRun(string[] args)
        {
            string outDir = Arg(args, "--screenshots");
            if (outDir == null) return false;
            Directory.CreateDirectory(outDir);
            string vhs = Arg(args, "--vhs"), hd = Arg(args, "--hd");
            string work = Arg(args, "--work") ?? Path.Combine(Path.GetTempPath(), "vdm_demo");
            Directory.CreateDirectory(work);
            string run = (Arg(args, "--run") ?? "bluray").ToLowerInvariant();   // dvd | bluray
            string prefix = Arg(args, "--prefix") ?? "";
            bool skipUi = Array.IndexOf(args, "--skip-ui") >= 0;

            string logFile = Path.Combine(outDir, "automation.log");
            void Note(string m) { try { File.AppendAllText(logFile, DateTime.Now.ToString("HH:mm:ss ") + m + Environment.NewLine); } catch { } }
            Note("start");

            var form = new MainForm { Automated = true, StartPosition = FormStartPosition.Manual, Location = new Point(0, 0) };
            var steps = new Queue<Func<bool>>();   // each step returns true when it is finished
            int exitCode = 0;

            void Shot(Form f, string name)
            {
                f.Refresh();
                Application.DoEvents();
                using (var bmp = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(bmp, new Rectangle(Point.Empty, f.Size));
                    bmp.Save(Path.Combine(outDir, name), ImageFormat.Png);
                }
                Note("screenshot " + name);
            }

            bool ProbesDone() => form.FileList.Items.Cast<ListViewItem>().All(i => i.SubItems[1].Text != "analysing...");

            DateTime waitUntil = DateTime.MinValue;
            Func<bool> Wait(int ms) => () =>
            {
                if (waitUntil == DateTime.MinValue) waitUntil = DateTime.Now.AddMilliseconds(ms);
                if (DateTime.Now < waitUntil) return false;
                waitUntil = DateTime.MinValue;
                return true;
            };
            void Do(Action a) => steps.Enqueue(() => { a(); return true; });

            steps.Enqueue(Wait(1500));
            if (!skipUi) {
            // 1. empty main window
            Do(() => Shot(form, "01-main-window.png"));

            // 2. VHS tape -> PAL DVD
            Do(() =>
            {
                form.AddFiles(new[] { vhs });
                form.ApplyPreset(DiscType.DVD, TvStandard.PAL, AspectMode.Aspect4x3, InterlaceMode.Interlaced, DiscSize.DVD5,
                                 true, false, "HOLIDAY_1994", work);
            });
            steps.Enqueue(ProbesDone);
            steps.Enqueue(Wait(500));
            Do(() => Shot(form, "02-vhs-to-dvd-settings.png"));

            // 3. HD video -> NTSC Blu-ray
            Do(() =>
            {
                form.FileList.Items.Clear();
                form.AddFiles(new[] { hd });
                form.ApplyPreset(DiscType.BluRay, TvStandard.NTSC, AspectMode.Aspect16x9, InterlaceMode.Auto, DiscSize.BD25,
                                 false, false, "BEACH_TRIP", work);
            });
            steps.Enqueue(ProbesDone);
            steps.Enqueue(Wait(500));
            Do(() => Shot(form, "03-hd-to-bluray-settings.png"));

            // 4. Helper tools dialog
            ToolsForm tf = null;
            Do(() => { tf = new ToolsForm(form.ToolsRef, false) { StartPosition = FormStartPosition.Manual, Location = new Point(40, 40) }; tf.Show(form); });
            steps.Enqueue(Wait(800));
            Do(() => { Shot(tf, "04-helper-tools.png"); tf.Hide(); tf.Dispose(); });
            }

            // 5. a real conversion: both clips onto one disc
            bool finished = false; Exception jobError = null; bool midShot = false;
            form.JobFinished += (r, e) => { finished = true; jobError = e; };
            Do(() =>
            {
                form.FileList.Items.Clear();
                form.AddFiles(new[] { vhs, hd });
                bool dvd = run == "dvd";
                Note("demo run: " + run);
                if (dvd)
                    form.ApplyPreset(DiscType.DVD, TvStandard.PAL, AspectMode.Aspect4x3, InterlaceMode.Auto, DiscSize.DVD5,
                                     true, false, "FAMILY_VIDEOS", work);
                else
                    form.ApplyPreset(DiscType.BluRay, TvStandard.PAL, AspectMode.Aspect4x3, InterlaceMode.Auto, DiscSize.BD25,
                                     true, true, "FAMILY_VIDEOS", work);
            });
            steps.Enqueue(ProbesDone);
            Do(() => form.Start());
            steps.Enqueue(() =>
            {
                if (!midShot && form.Progress.Value >= 300) { Shot(form, prefix + "05-converting.png"); midShot = true; }
                return finished;
            });
            steps.Enqueue(Wait(700));
            Do(() =>
            {
                if (!midShot) Shot(form, prefix + "05-converting.png");
                Shot(form, prefix + "06-finished.png");
                if (jobError != null) { Note("JOB ERROR: " + jobError.Message); exitCode = 2; }
                form.Close();
            });

            var timer = new Timer { Interval = 200 };
            var deadline = DateTime.Now.AddMinutes(25);
            timer.Tick += (s, e) =>
            {
                try
                {
                    if (DateTime.Now > deadline) { Note("timeout"); exitCode = 3; timer.Stop(); form.Close(); return; }
                    if (steps.Count == 0) { timer.Stop(); return; }
                    if (steps.Peek()()) steps.Dequeue();
                }
                catch (Exception ex) { Note("automation error: " + ex); exitCode = 4; timer.Stop(); form.Close(); }
            };
            form.Shown += (s, e) => timer.Start();
            Application.Run(form);
            Environment.ExitCode = exitCode;
            return true;
        }
    }
}
