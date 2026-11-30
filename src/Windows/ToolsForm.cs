using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using VideoDiscMaker.Core;

namespace VideoDiscMaker.Windows
{
    /// <summary>Shows / downloads / locates the free helper programs.</summary>
    public class ToolsForm : Form
    {
        readonly Tools tools;
        readonly TableLayoutPanel grid;
        readonly ProgressBar bar;
        readonly Label status;
        bool busy;

        public ToolsForm(Tools tools, bool autoDownloadFfmpeg)
        {
            this.tools = tools;
            Text = "Helper tools";
            Font = new Font("Segoe UI", 9F);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(820, 330);
            MinimizeBox = MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), RowCount = 4 };
            root.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(790, 0),
                Text = "Video Disc Maker uses these free programs. They are stored in " + Tools.ToolsDir +
                       " (or you can put them next to VideoDiscMaker.exe).\n" +
                       "• FFmpeg – decoding, upscaling and encoding (required)\n" +
                       "• dvdauthor – builds the DVD-Video VIDEO_TS structure (DVD only). It is included with the free " +
                       "program DVDStyler: install DVDStyler and it is found automatically, or browse to dvdauthor.exe.\n" +
                       "• tsMuxeR – builds the Blu-ray BDMV structure / ISO (Blu-ray only)"
            });
            grid = new TableLayoutPanel { AutoSize = true, ColumnCount = 4, Dock = DockStyle.Top, Margin = new Padding(0, 12, 0, 0) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 450));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            root.Controls.Add(grid);
            bar = new ProgressBar { Dock = DockStyle.Top, Height = 20 };
            status = new Label { AutoSize = true, MaximumSize = new Size(790, 0) };
            root.Controls.Add(bar);
            root.Controls.Add(status);
            Controls.Add(root);
            Fill();

            FormClosing += (s, e) => { if (busy) e.Cancel = true; };
            if (autoDownloadFfmpeg) Shown += (s, e) => Download("ffmpeg");
        }

        void Fill()
        {
            grid.SuspendLayout();
            grid.Controls.Clear();
            AddRow("FFmpeg", tools.FFmpeg, "ffmpeg", "Download", () => Download("ffmpeg"));
            AddRow("FFprobe", tools.FFprobe, "ffprobe", null, null);
            AddRow("dvdauthor", tools.DvdAuthor, "dvdauthor", "Get DVDStyler",
                   () => Process.Start("https://www.dvdstyler.org/en/downloads"));
            AddRow("tsMuxeR", tools.TsMuxer, "tsmuxer", "Download", () => Download("tsmuxer"));
            grid.ResumeLayout();
        }

        void AddRow(string name, string path, string key, string actionText, Action action)
        {
            grid.Controls.Add(new Label { Text = name + ":", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 8, 3, 3) });
            grid.Controls.Add(new Label
            {
                Text = path ?? "not found", AutoSize = true, MaximumSize = new Size(450, 0), Margin = new Padding(3, 8, 3, 3),
                ForeColor = path == null ? Color.Firebrick : Color.DarkGreen
            });
            var browse = new Button { Text = "Browse...", AutoSize = true };
            browse.Click += (s, e) =>
            {
                using (var d = new OpenFileDialog { Filter = name + "|" + (key == "tsmuxer" ? "tsMuxeR.exe" : key + ".exe") + "|Programs|*.exe", Title = "Locate " + name })
                    if (d.ShowDialog(this) == DialogResult.OK) { tools.SetManual(key, d.FileName); Fill(); }
            };
            grid.Controls.Add(browse);
            if (actionText != null)
            {
                var b = new Button { Text = actionText, AutoSize = true };
                b.Click += (s, e) => action();
                grid.Controls.Add(b);
            }
            else grid.Controls.Add(new Label());
        }

        void Download(string which)
        {
            if (busy) return;
            busy = true;
            UseWaitCursor = true;
            var th = new Thread(() =>
            {
                Exception err = null;
                try
                {
                    Action<string> log = m => BeginInvoke((Action)(() => status.Text = m));
                    Action<int> prog = p => BeginInvoke((Action)(() => bar.Value = Math.Max(0, Math.Min(100, p))));
                    if (which == "ffmpeg") tools.DownloadFFmpeg(log, prog);
                    else tools.DownloadTsMuxer(log, prog);
                }
                catch (Exception ex) { err = ex; }
                BeginInvoke((Action)(() =>
                {
                    busy = false;
                    UseWaitCursor = false;
                    bar.Value = err == null ? 100 : 0;
                    status.Text = err == null ? "Done." : "Download failed: " + err.Message;
                    Fill();
                }));
            }) { IsBackground = true };
            th.Start();
        }
    }
}
