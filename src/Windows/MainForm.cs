using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using VideoDiscMaker.Core;

namespace VideoDiscMaker.Windows
{
    public class MainForm : Form
    {
        readonly Tools tools = new Tools();
        readonly ImapiBackend backend = new ImapiBackend();
        CancellationTokenSource cts;

        // ---- used by the --screenshots automation mode (docs / CI)
        internal bool Automated;
        internal event Action<string, Exception> JobFinished;
        internal Tools ToolsRef => tools;
        internal ListView FileList => lvFiles;
        internal ProgressBar Progress => progress;

        // inputs
        ListView lvFiles;
        // format
        RadioButton rbDvd, rbBd, rbNtsc, rbPal, rb43, rb169;
        ComboBox cbRate, cbFit, cbInterlace, cbSize, cbSpeed;
        CheckBox chkDenoise, chkSharpen, chkInterlacedOut;
        NumericUpDown numChapters;
        Label lblSummary;
        // output
        TextBox txtOut, txtLabel;
        CheckBox chkIso, chkBurn, chkKeep;
        ComboBox cbDrive;
        // run
        Button btnStart, btnCancel, btnBurnIso, btnTools;
        ProgressBar progress;
        Label lblStatus;
        TextBox txtLog;

        static readonly string[] VideoExt =
        {
            ".mp4", ".m4v", ".mkv", ".avi", ".mov", ".wmv", ".mpg", ".mpeg", ".vob", ".ts", ".m2ts", ".mts",
            ".flv", ".webm", ".3gp", ".dv", ".divx", ".ogv", ".asf", ".rm", ".rmvb", ".mxf", ".y4m",
        };

        public MainForm()
        {
            Text = "Video Disc Maker - upscale & burn to DVD / Blu-ray";
            Font = new Font("Segoe UI", 9F);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1000, 900);
            MinimumSize = new Size(900, 780);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            AllowDrop = true;
            DragEnter += (s, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            DragDrop += (s, e) => AddFiles((string[])e.Data.GetData(DataFormats.FileDrop));

            BuildUi();
            Shown += (s, e) => { tools.Locate(); RefreshDrives(); CheckToolsOnStartup(); };
        }

        // ================================================================= UI

        static GroupBox Group(string title) =>
            new GroupBox { Text = title, Dock = DockStyle.Fill, Padding = new Padding(8), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };

        static Label L(string t) => new Label { Text = t, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 7, 3, 3) };

        static ComboBox Combo(params string[] items)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 330, Anchor = AnchorStyles.Left };
            c.Items.AddRange(items);
            c.SelectedIndex = 0;
            return c;
        }

        void BuildUi()
        {
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(8) };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 50));   // files
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // settings
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // buttons + progress
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 50));   // log
            Controls.Add(root);

            // ---------- 1. files
            var gFiles = Group("1. Videos to put on the disc (drag && drop files here - they play one after another)");
            gFiles.AutoSize = false;
            var filesLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            filesLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            filesLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            lvFiles = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, AllowDrop = true };
            lvFiles.Columns.Add("File", 300);
            lvFiles.Columns.Add("Details", 520);
            lvFiles.DragEnter += (s, e) => e.Effect = DragDropEffects.Copy;
            lvFiles.DragDrop += (s, e) => AddFiles((string[])e.Data.GetData(DataFormats.FileDrop));
            var fileBtns = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
            fileBtns.Controls.Add(Btn("Add videos...", (s, e) => BrowseFiles()));
            fileBtns.Controls.Add(Btn("Remove", (s, e) => { foreach (ListViewItem i in lvFiles.SelectedItems) lvFiles.Items.Remove(i); }));
            fileBtns.Controls.Add(Btn("Move up", (s, e) => MoveSel(-1)));
            fileBtns.Controls.Add(Btn("Move down", (s, e) => MoveSel(+1)));
            fileBtns.Controls.Add(Btn("Clear", (s, e) => lvFiles.Items.Clear()));
            filesLayout.Controls.Add(lvFiles, 0, 0);
            filesLayout.Controls.Add(fileBtns, 0, 1);
            gFiles.Controls.Add(filesLayout);
            root.Controls.Add(gFiles, 0, 0);
            root.SetColumnSpan(gFiles, 2);

            // ---------- 2. format
            var gFmt = Group("2. Disc format");
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            rbDvd = new RadioButton { Text = "DVD (MPEG-2, 720x480 / 720x576)", AutoSize = true, Checked = true };
            rbBd = new RadioButton { Text = "Blu-ray (H.264, upscaled to 1920x1080 HD)", AutoSize = true };
            t.Controls.Add(L("Disc type:")); t.Controls.Add(Radios(rbDvd, rbBd));

            rbNtsc = new RadioButton { Text = "NTSC (USA, Canada, Japan) 29.97 fps", AutoSize = true, Checked = true };
            rbPal = new RadioButton { Text = "PAL (UK, Europe, Australia) 25 fps", AutoSize = true };
            t.Controls.Add(L("TV standard:")); t.Controls.Add(Radios(rbNtsc, rbPal));

            rb43 = new RadioButton { Text = "4:3 (VHS tapes / old TV)", AutoSize = true, Checked = true };
            rb169 = new RadioButton { Text = "16:9 (widescreen / HD)", AutoSize = true };
            t.Controls.Add(L("Aspect ratio:")); t.Controls.Add(Radios(rb43, rb169));

            cbFit = Combo("Keep the whole picture (add black bars)", "Fill the screen (crop edges)", "Stretch (distorts picture)");
            t.Controls.Add(L("Picture fit:")); t.Controls.Add(cbFit);

            cbRate = Combo("Standard TV rate (NTSC 29.97 / PAL 25)", "Film 23.976p (Blu-ray NTSC only)");
            t.Controls.Add(L("Frame rate:")); t.Controls.Add(cbRate);

            cbInterlace = Combo("Auto-detect", "Interlaced (VHS, camcorder, TV capture)", "Progressive (phone, PC, film)");
            t.Controls.Add(L("Source video:")); t.Controls.Add(cbInterlace);

            cbSize = Combo("DVD-5  single layer 4.7 GB", "DVD-9  dual layer 8.5 GB", "BD-25  single layer 25 GB", "BD-50  dual layer 50 GB");
            t.Controls.Add(L("Disc size:")); t.Controls.Add(cbSize);

            cbSpeed = Combo("Slow (best quality)", "Medium", "Fast", "Very slow (highest quality)");
            t.Controls.Add(L("Blu-ray encoder:")); t.Controls.Add(cbSpeed);

            var opts = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            chkDenoise = new CheckBox { Text = "VHS noise reduction", AutoSize = true };
            chkSharpen = new CheckBox { Text = "Sharpen after upscaling", AutoSize = true };
            chkInterlacedOut = new CheckBox { Text = "Interlaced output (best for VHS on TVs)", AutoSize = true, Checked = true };
            opts.Controls.AddRange(new Control[] { chkDenoise, chkSharpen, chkInterlacedOut });
            t.Controls.Add(L("Enhance:")); t.Controls.Add(opts);

            lblSummary = new Label { AutoSize = true, MaximumSize = new Size(330, 0), ForeColor = Color.DarkGreen, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 8, 3, 3) };
            t.Controls.Add(L("Result:")); t.Controls.Add(lblSummary);
            gFmt.Controls.Add(t);
            root.Controls.Add(gFmt, 0, 1);

            // ---------- 3. output
            var gOut = Group("3. Output && burning");
            var o = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, AutoSize = true };
            o.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            o.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            o.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            txtOut = new TextBox { Dock = DockStyle.Fill, Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "VideoDiscMaker") };
            o.Controls.Add(L("Output folder:")); o.Controls.Add(txtOut); o.Controls.Add(Btn("Browse...", (s, e) => BrowseOut()));

            txtLabel = new TextBox { Dock = DockStyle.Fill, Text = "MY_VIDEOS", MaxLength = 15, CharacterCasing = CharacterCasing.Upper };
            o.Controls.Add(L("Disc name:")); o.Controls.Add(txtLabel); o.Controls.Add(new Label());

            numChapters = new NumericUpDown { Minimum = 0, Maximum = 60, Value = 5, Width = 60, Anchor = AnchorStyles.Left };
            o.Controls.Add(L("Chapter every:")); o.Controls.Add(Row(numChapters, L("minutes (0 = only at the start of each video)"))); o.Controls.Add(new Label());

            chkIso = new CheckBox { Text = "Create ISO image (needed for burning)", AutoSize = true, Checked = true };
            o.Controls.Add(new Label()); o.Controls.Add(chkIso); o.Controls.Add(new Label());

            chkBurn = new CheckBox { Text = "Burn to disc when finished", AutoSize = true };
            o.Controls.Add(new Label()); o.Controls.Add(chkBurn); o.Controls.Add(new Label());

            cbDrive = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            o.Controls.Add(L("Burner drive:")); o.Controls.Add(cbDrive); o.Controls.Add(Btn("Refresh", (s, e) => RefreshDrives()));

            chkKeep = new CheckBox { Text = "Keep intermediate encoded files", AutoSize = true };
            o.Controls.Add(new Label()); o.Controls.Add(chkKeep); o.Controls.Add(new Label());

            var help = new Label
            {
                AutoSize = true, MaximumSize = new Size(440, 0), ForeColor = Color.DimGray, Margin = new Padding(3, 10, 3, 3),
                Text = "Tip: for VHS tapes choose 4:3 + Interlaced + noise reduction. On Blu-ray, 4:3 videos are " +
                       "upscaled to 1440x1080 and centred in the 16:9 HD frame, so the picture is never stretched."
            };
            o.Controls.Add(new Label()); o.Controls.Add(help); o.Controls.Add(new Label());
            gOut.Controls.Add(o);
            root.Controls.Add(gOut, 1, 1);

            // ---------- buttons + progress
            var run = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, AutoSize = true };
            run.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            run.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            run.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            run.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            run.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            btnStart = Btn("▶  Convert && create disc", (s, e) => Start());
            btnStart.Font = new Font(Font.FontFamily, 10.5F, FontStyle.Bold);
            btnStart.Height = 36; btnStart.Width = 230;
            btnCancel = Btn("Cancel", (s, e) => cts?.Cancel()); btnCancel.Enabled = false; btnCancel.Height = 36;
            btnBurnIso = Btn("Burn an existing ISO...", (s, e) => BurnExistingIso()); btnBurnIso.Height = 36; btnBurnIso.Width = 170;
            btnTools = Btn("Helper tools...", (s, e) => ShowTools()); btnTools.Height = 36; btnTools.Width = 130;
            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoSize = true };
            progress = new ProgressBar { Dock = DockStyle.Top, Height = 22, Maximum = 1000 };
            lblStatus = new Label { AutoSize = true, Text = "Ready." };
            right.Controls.Add(progress); right.Controls.Add(lblStatus);
            run.Controls.Add(btnStart); run.Controls.Add(btnCancel); run.Controls.Add(btnBurnIso); run.Controls.Add(btnTools);
            run.Controls.Add(right);
            run.SetColumnSpan(right, 2);
            root.Controls.Add(run, 0, 2);
            root.SetColumnSpan(run, 2);

            // ---------- log
            txtLog = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill,
                Font = new Font("Consolas", 8.5F), BackColor = Color.FromArgb(250, 250, 250)
            };
            root.Controls.Add(txtLog, 0, 3);
            root.SetColumnSpan(txtLog, 2);

            // live summary
            EventHandler upd = (s, e) => UpdateSummary();
            foreach (var rb in new[] { rbDvd, rbBd, rbNtsc, rbPal, rb43, rb169 }) rb.CheckedChanged += upd;
            foreach (var cb in new[] { cbRate, cbSize, cbFit }) cb.SelectedIndexChanged += upd;
            chkInterlacedOut.CheckedChanged += upd;
            rbDvd.CheckedChanged += (s, e) => { if (rbDvd.Checked && cbSize.SelectedIndex > 1) cbSize.SelectedIndex = 0; };
            rbBd.CheckedChanged += (s, e) => { if (rbBd.Checked && cbSize.SelectedIndex < 2) cbSize.SelectedIndex = 2; };
            chkBurn.CheckedChanged += (s, e) => { if (chkBurn.Checked) chkIso.Checked = true; };
            chkIso.CheckedChanged += (s, e) => { if (!chkIso.Checked) chkBurn.Checked = false; };
            UpdateSummary();
        }

        static Button Btn(string text, EventHandler click)
        {
            var b = new Button { Text = text, AutoSize = true, MinimumSize = new Size(100, 28) };
            b.Click += click;
            return b;
        }

        static FlowLayoutPanel Radios(params RadioButton[] rbs)
        {
            var p = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
            p.Controls.AddRange(rbs);
            return p;
        }

        static FlowLayoutPanel Row(params Control[] c)
        {
            var p = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
            p.Controls.AddRange(c);
            return p;
        }

        // ================================================================= settings

        /// <summary>Set the visible options (used by the screenshot automation).</summary>
        internal void ApplyPreset(DiscType disc, TvStandard std, AspectMode aspect, InterlaceMode src, DiscSize size,
                                  bool denoise, bool sharpen, string label, string outDir, int fit = 0)
        {
            rbDvd.Checked = disc == DiscType.DVD; rbBd.Checked = disc == DiscType.BluRay;
            rbNtsc.Checked = std == TvStandard.NTSC; rbPal.Checked = std == TvStandard.PAL;
            rb43.Checked = aspect == AspectMode.Aspect4x3; rb169.Checked = aspect == AspectMode.Aspect16x9;
            cbInterlace.SelectedIndex = (int)src;
            cbSize.SelectedIndex = (int)size;
            cbFit.SelectedIndex = fit;
            chkDenoise.Checked = denoise; chkSharpen.Checked = sharpen;
            txtLabel.Text = label;
            if (outDir != null) txtOut.Text = outDir;
            UpdateSummary();
        }

        JobSettings ReadSettings()
        {
            var s = new JobSettings
            {
                OutputFolder = txtOut.Text.Trim(),
                DiscLabel = string.IsNullOrWhiteSpace(txtLabel.Text) ? "VIDEO" : txtLabel.Text.Trim(),
                Disc = rbBd.Checked ? DiscType.BluRay : DiscType.DVD,
                Standard = rbPal.Checked ? TvStandard.PAL : TvStandard.NTSC,
                Aspect = rb169.Checked ? AspectMode.Aspect16x9 : AspectMode.Aspect4x3,
                Fit = (FitMode)cbFit.SelectedIndex,
                Rate = cbRate.SelectedIndex == 1 ? RateMode.Film23976 : RateMode.Auto,
                SourceInterlace = (InterlaceMode)cbInterlace.SelectedIndex,
                Size = (DiscSize)cbSize.SelectedIndex,
                Denoise = chkDenoise.Checked,
                Sharpen = chkSharpen.Checked,
                InterlacedOutput = chkInterlacedOut.Checked,
                ChapterMinutes = (int)numChapters.Value,
                X264Preset = new[] { "slow", "medium", "fast", "veryslow" }[cbSpeed.SelectedIndex],
                MakeIso = chkIso.Checked,
                BurnWhenDone = chkBurn.Checked,
                BurnRecorderId = (cbDrive.SelectedItem as ImapiBackend.Recorder)?.Id,
                KeepTempFiles = chkKeep.Checked,
            };
            foreach (ListViewItem i in lvFiles.Items) s.InputFiles.Add((string)i.Tag);
            return s;
        }

        void UpdateSummary()
        {
            var s = ReadSettings();
            cbRate.Enabled = s.Disc == DiscType.BluRay && s.Standard == TvStandard.NTSC;
            if (!cbRate.Enabled) cbRate.SelectedIndex = 0;
            cbSpeed.Enabled = s.Disc == DiscType.BluRay;
            bool bdSizes = s.Disc == DiscType.BluRay;
            if (bdSizes != (s.Size == DiscSize.BD25 || s.Size == DiscSize.BD50))
                cbSize.SelectedIndex = bdSizes ? 2 : 0;
            lblSummary.Text = OutputFormat.From(ReadSettings()).Description;
        }

        // ================================================================= files

        void BrowseFiles()
        {
            using (var d = new OpenFileDialog
            {
                Multiselect = true, Title = "Choose video files",
                Filter = "Video files|" + string.Join(";", VideoExt.Select(x => "*" + x)) + "|All files|*.*"
            })
                if (d.ShowDialog(this) == DialogResult.OK) AddFiles(d.FileNames);
        }

        internal void AddFiles(IEnumerable<string> paths)
        {
            var files = new List<string>();
            foreach (var p in paths)
            {
                if (Directory.Exists(p))
                    files.AddRange(Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories)
                        .Where(f => VideoExt.Contains(Path.GetExtension(f).ToLowerInvariant())).OrderBy(f => f));
                else if (File.Exists(p)) files.Add(p);
            }
            foreach (var f in files)
            {
                var item = new ListViewItem(Path.GetFileName(f)) { Tag = f, ToolTipText = f };
                item.SubItems.Add("analysing...");
                lvFiles.Items.Add(item);
                ProbeAsync(item, f);
            }
        }

        void ProbeAsync(ListViewItem item, string file)
        {
            if (tools.FFprobe == null) { item.SubItems[1].Text = "(install FFmpeg via 'Helper tools' to see details)"; return; }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string text;
                try
                {
                    var p = Probe.Run(tools, file, CancellationToken.None);
                    text = $"{p.Width}x{p.Height}, DAR {p.DisplayAspect:0.00}:1, {p.Fps:0.###} fps, " +
                           $"{(p.LooksInterlaced ? "interlaced" : "progressive")}, {TimeSpan.FromSeconds(p.Duration):hh\\:mm\\:ss}" +
                           (p.HasAudio ? $", audio {p.AudioChannels}ch" : ", no audio");
                }
                catch (Exception ex) { text = "Cannot read: " + ex.Message.Split('\n')[0]; }
                BeginInvoke((Action)(() => { if (item.ListView != null) item.SubItems[1].Text = text; }));
            });
        }

        void MoveSel(int dir)
        {
            if (lvFiles.SelectedItems.Count != 1) return;
            var it = lvFiles.SelectedItems[0];
            int i = it.Index, j = i + dir;
            if (j < 0 || j >= lvFiles.Items.Count) return;
            lvFiles.Items.RemoveAt(i);
            lvFiles.Items.Insert(j, it);
            it.Selected = true;
        }

        void BrowseOut()
        {
            using (var d = new FolderBrowserDialog { Description = "Folder for the DVD / Blu-ray files and ISO image", SelectedPath = txtOut.Text })
                if (d.ShowDialog(this) == DialogResult.OK) txtOut.Text = d.SelectedPath;
        }

        void RefreshDrives()
        {
            cbDrive.Items.Clear();
            try
            {
                foreach (var r in ImapiBackend.ListRecorders()) cbDrive.Items.Add(r);
            }
            catch (Exception ex) { Log("Could not list disc burners: " + ex.Message); }
            if (cbDrive.Items.Count > 0) cbDrive.SelectedIndex = 0;
            else cbDrive.Items.Add("(no disc burner found)");
        }

        // ================================================================= tools

        void CheckToolsOnStartup()
        {
            Log("Video Disc Maker ready. Helper tools:");
            Log("  ffmpeg    : " + (tools.FFmpeg ?? "NOT FOUND"));
            Log("  ffprobe   : " + (tools.FFprobe ?? "NOT FOUND"));
            Log("  dvdauthor : " + (tools.DvdAuthor ?? "NOT FOUND (needed for DVD)"));
            Log("  tsMuxeR   : " + (tools.TsMuxer ?? "NOT FOUND (needed for Blu-ray)"));
            if (!Automated && (tools.FFmpeg == null || tools.FFprobe == null))
            {
                if (MessageBox.Show(this,
                        "FFmpeg (the free video encoder this program uses) was not found.\n\nDownload it now? (about 200 MB, one time only)",
                        "Download FFmpeg", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    ShowTools(autoDownloadFfmpeg: true);
            }
        }

        void ShowTools(bool autoDownloadFfmpeg = false)
        {
            using (var f = new ToolsForm(tools, autoDownloadFfmpeg)) f.ShowDialog(this);
            foreach (ListViewItem it in lvFiles.Items)
                if (it.SubItems[1].Text.StartsWith("(install")) ProbeAsync(it, (string)it.Tag);
        }

        // ================================================================= run

        void Log(string line)
        {
            if (InvokeRequired) { BeginInvoke((Action<string>)Log, line); return; }
            if (txtLog.TextLength > 2_000_000) txtLog.Clear();
            txtLog.AppendText(line + Environment.NewLine);
        }

        void SetProgress(double f, string status)
        {
            if (InvokeRequired) { BeginInvoke((Action<double, string>)SetProgress, f, status); return; }
            if (f < 0) progress.Style = ProgressBarStyle.Marquee;
            else
            {
                progress.Style = ProgressBarStyle.Continuous;
                progress.Value = (int)Math.Max(0, Math.Min(1000, f * 1000));
            }
            lblStatus.Text = status;
        }

        void SetBusy(bool busy)
        {
            btnStart.Enabled = btnBurnIso.Enabled = btnTools.Enabled = !busy;
            btnCancel.Enabled = busy;
            UseWaitCursor = false;
        }

        internal void Start()
        {
            var s = ReadSettings();
            if (s.InputFiles.Count == 0) { MessageBox.Show(this, "Add at least one video first.", Text); return; }
            var missing = tools.Missing(s.Disc);
            if (missing.Count > 0)
            {
                MessageBox.Show(this, "These helper programs are missing: " + string.Join(", ", missing) +
                                      "\n\nOpen 'Helper tools...' to download or locate them.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                ShowTools();
                return;
            }
            if (s.BurnWhenDone && string.IsNullOrEmpty(s.BurnRecorderId))
            {
                MessageBox.Show(this, "No disc burner was found. Untick 'Burn to disc' to just create the files.", Text);
                return;
            }
            try { Directory.CreateDirectory(s.OutputFolder); }
            catch (Exception ex) { MessageBox.Show(this, "Cannot use the output folder: " + ex.Message, Text); return; }

            cts = new CancellationTokenSource();
            SetBusy(true);
            txtLog.Clear();
            var pipeline = new Pipeline(tools, s, backend) { Log = Log, Progress = SetProgress };
            var ct = cts.Token;
            var th = new Thread(() =>
            {
                string result = null; Exception error = null;
                try { result = pipeline.Run(ct); }
                catch (Exception ex) { error = ex; }
                BeginInvoke((Action)(() => Finished(result, error, s)));
            }) { IsBackground = true };
            th.SetApartmentState(ApartmentState.STA); // IMAPI2 COM objects
            th.Start();
        }

        void Finished(string result, Exception error, JobSettings s)
        {
            SetBusy(false);
            if (Automated)
            {
                progress.Style = ProgressBarStyle.Continuous;
                if (error != null) { SetProgress(0, "Failed - see log."); Log("ERROR: " + error.Message); }
                else SetProgress(1, "Done!  " + result);
                JobFinished?.Invoke(result, error);
                return;
            }
            progress.Style = ProgressBarStyle.Continuous;
            if (error is OperationCanceledException)
            {
                SetProgress(0, "Cancelled.");
                Log("Cancelled by user.");
                return;
            }
            if (error != null)
            {
                SetProgress(0, "Failed - see log.");
                Log("ERROR: " + error.Message);
                MessageBox.Show(this, error.Message, "Something went wrong", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            SetProgress(1, "Done!  " + result);
            string msg = (s.BurnWhenDone ? "The disc has been burned.\n\n" : "") + "Created:\n" + result + "\n\nOpen the output folder?";
            if (MessageBox.Show(this, msg, "Finished", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                Process.Start("explorer.exe", "/select,\"" + result + "\"");
        }

        void BurnExistingIso()
        {
            string iso;
            using (var d = new OpenFileDialog { Filter = "Disc images (*.iso)|*.iso", Title = "Choose a DVD / Blu-ray ISO image to burn" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                iso = d.FileName;
            }
            var rec = cbDrive.SelectedItem as ImapiBackend.Recorder;
            if (rec == null)
            {
                // fall back to Windows' own "Burn disc image" tool
                Process.Start(Path.Combine(Environment.SystemDirectory, "isoburn.exe"), "\"" + iso + "\"");
                return;
            }
            if (MessageBox.Show(this, $"Burn\n{iso}\n\nto the disc in {rec.Name}?", "Burn ISO",
                                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            cts = new CancellationTokenSource();
            SetBusy(true);
            var th = new Thread(() =>
            {
                Exception error = null;
                try { backend.Burn(iso, rec.Id, Log, f => SetProgress(f, f < 0 ? "Burning disc..." : "Burn complete"), cts.Token); }
                catch (Exception ex) { error = ex; }
                BeginInvoke((Action)(() => Finished(iso, error, new JobSettings { BurnWhenDone = true })));
            }) { IsBackground = true };
            th.SetApartmentState(ApartmentState.STA);
            th.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (btnCancel.Enabled &&
                MessageBox.Show(this, "A job is running. Stop it and exit?", Text, MessageBoxButtons.YesNo) != DialogResult.Yes)
            {
                e.Cancel = true; return;
            }
            cts?.Cancel();
            base.OnFormClosing(e);
        }
    }
}
