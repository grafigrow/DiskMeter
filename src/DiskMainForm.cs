using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DiskMeter
{
    public class DiskMainForm : Form
    {
        private AppSettings settings;
        private Action onSettingsChanged;

        private Label lblSubtitle;
        private Button btnScanDownloads;
        private Button btnScanC;
        private Button btnBrowse;
        private Button btnCancel;
        private CheckBox chkTaskbarStrip;
        private CheckBox chkLowAlert;

        private Panel drivesPanel;
        private Panel tabBar;
        private Button tabSpace;
        private Button tabDupes;
        private Button tabLargest;

        private Panel panelSpace;
        private Panel panelDupes;
        private Panel panelLargest;

        private Panel chartPanel;
        private ListView lvFolders;
        private ListView lvDupes;
        private ListView lvLargest;

        private Label lblDupeBanner;
        private Button btnAutoSelectDupes;
        private Button btnRecycleDupes;
        private Button btnRecycleLargest;
        private Button btnOpenFolderSpace;
        private Button btnOpenFolderLargest;
        private Button btnExportCsv;
        private Label lblFooterStats;

        private DiskScanResult currentResult;
        private BackgroundWorker scanWorker;
        private volatile bool cancelRequested;
        private bool isPopulating = false;

        private static readonly Color BgDark = Color.FromArgb(14, 20, 27);
        private static readonly Color PanelDark = Color.FromArgb(24, 28, 36);
        private static readonly Color CardDark = Color.FromArgb(28, 34, 45);
        private static readonly Color BorderDark = Color.FromArgb(46, 54, 68);
        private static readonly Color Cyan = Color.FromArgb(0, 229, 255);
        private static readonly Color Emerald = Color.FromArgb(52, 211, 153);
        private static readonly Color Amber = Color.FromArgb(255, 145, 0);
        private static readonly Color Purple = Color.FromArgb(167, 139, 250);
        private static readonly Color Coral = Color.FromArgb(248, 113, 113);

        private float scale = 1.0f;

        public DiskMainForm(AppSettings appSettings, Action settingsChangedCallback)
        {
            settings = appSettings;
            onSettingsChanged = settingsChangedCallback;
            InitializeComponent();
            RefreshDrivesStrip();
        }

        private int S(float px)
        {
            return (int)Math.Round(px * scale);
        }

        private void InitializeComponent()
        {
            IntPtr unused = Handle;
            scale = Math.Max(1.0f, NativeMethods.GetWindowDpiScale(Handle));

            Text = "DiskMeter by GrafiGrow - Storage Analyzer & Duplicate Finder";
            Font = new Font("Segoe UI", 9.5f);
            Size = new Size(S(980), S(710));
            MinimumSize = new Size(S(860), S(620));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgDark;
            ForeColor = Color.FromArgb(238, 240, 246);
            Icon = DiskWidgetForm.LoadAppIcon();

            // ---- Top Header ----
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = S(74);
            header.BackColor = PanelDark;
            Controls.Add(header);

            Label lblTitle = new Label();
            lblTitle.Text = "DiskMeter Studio";
            lblTitle.Font = new Font("Segoe UI", 15f, FontStyle.Bold);
            lblTitle.ForeColor = Color.White;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(S(20), S(10));
            header.Controls.Add(lblTitle);

            lblSubtitle = new Label();
            lblSubtitle.Text = "Pick Downloads, a folder, or Drive C: to visualize space & find safe duplicates.";
            lblSubtitle.Font = new Font("Segoe UI", 9f);
            lblSubtitle.ForeColor = Cyan;
            lblSubtitle.AutoSize = false;
            lblSubtitle.AutoEllipsis = true;
            lblSubtitle.Location = new Point(S(20), S(42));
            lblSubtitle.Size = new Size(S(430), S(22));
            lblSubtitle.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            header.Controls.Add(lblSubtitle);

            int btnY = S(18);
            btnCancel = MakeButton("Cancel", S(860), btnY, S(90), S(34), Color.FromArgb(65, 32, 36), Color.White);
            btnCancel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnCancel.Enabled = false;
            btnCancel.Click += (s, e) => { cancelRequested = true; btnCancel.Enabled = false; lblSubtitle.Text = "Cancelling scan..."; };
            header.Controls.Add(btnCancel);

            btnBrowse = MakeButton("Choose Folder...", S(730), btnY, S(122), S(34), CardDark, Color.White);
            btnBrowse.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnBrowse.Click += (s, e) => BrowseAndScan();
            header.Controls.Add(btnBrowse);

            btnScanC = MakeButton("Scan C:\\ Drive", S(606), btnY, S(116), S(34), CardDark, Color.White);
            btnScanC.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnScanC.Click += (s, e) => StartScan(Path.GetPathRoot(Environment.SystemDirectory));
            header.Controls.Add(btnScanC);

            btnScanDownloads = MakeButton("Scan Downloads", S(464), btnY, S(134), S(34), Color.FromArgb(37, 99, 235), Color.White);
            btnScanDownloads.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnScanDownloads.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            btnScanDownloads.Click += (s, e) => StartScan(DiskScanner.GetDefaultScanFolder());
            header.Controls.Add(btnScanDownloads);

            // ---- Drives Summary Bar ----
            drivesPanel = new Panel();
            drivesPanel.Dock = DockStyle.Top;
            drivesPanel.Height = S(74);
            drivesPanel.BackColor = BgDark;
            drivesPanel.Paint += PaintDrivesPanel;
            Controls.Add(drivesPanel);

            // ---- Custom Tab Bar ----
            tabBar = new Panel();
            tabBar.Dock = DockStyle.Top;
            tabBar.Height = S(42);
            tabBar.BackColor = BgDark;
            Controls.Add(tabBar);

            tabSpace = MakeTabButton("Space Breakdown", S(20), true);
            tabDupes = MakeTabButton("Duplicate Finder (0)", S(182), false);
            tabLargest = MakeTabButton("Largest Files (0)", S(344), false);

            chkTaskbarStrip = new CheckBox();
            chkTaskbarStrip.Text = "Taskbar Free-Space Strip";
            chkTaskbarStrip.ForeColor = Color.FromArgb(199, 208, 216);
            chkTaskbarStrip.AutoSize = true;
            chkTaskbarStrip.Checked = settings.ShowTaskbarStrip;
            chkTaskbarStrip.Location = new Point(S(560), S(12));
            chkTaskbarStrip.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            chkTaskbarStrip.CheckedChanged += (s, e) =>
            {
                settings.ShowTaskbarStrip = chkTaskbarStrip.Checked;
                DataManager.SaveSettings(settings);
                if (onSettingsChanged != null) onSettingsChanged();
            };
            tabBar.Controls.Add(chkTaskbarStrip);

            chkLowAlert = new CheckBox();
            chkLowAlert.Text = "Alert < 10% free";
            chkLowAlert.ForeColor = Color.FromArgb(199, 208, 216);
            chkLowAlert.AutoSize = true;
            chkLowAlert.Checked = settings.ShowLowSpaceAlert;
            chkLowAlert.Location = new Point(S(785), S(12));
            chkLowAlert.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            chkLowAlert.CheckedChanged += (s, e) =>
            {
                settings.ShowLowSpaceAlert = chkLowAlert.Checked;
                DataManager.SaveSettings(settings);
                if (onSettingsChanged != null) onSettingsChanged();
            };
            tabBar.Controls.Add(chkLowAlert);

            tabSpace.Click += (s, e) => SwitchTab(0);
            tabDupes.Click += (s, e) => SwitchTab(1);
            tabLargest.Click += (s, e) => SwitchTab(2);
            tabBar.Controls.Add(tabSpace);
            tabBar.Controls.Add(tabDupes);
            tabBar.Controls.Add(tabLargest);

            // ---- Bottom Footer ----
            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = S(50);
            footer.BackColor = PanelDark;
            Controls.Add(footer);

            lblFooterStats = new Label();
            lblFooterStats.Text = "Ready — Recycle-Bin safe cleanup guarantees accidental deletions can always be restored.";
            lblFooterStats.ForeColor = Color.FromArgb(156, 163, 175);
            lblFooterStats.Font = new Font("Segoe UI", 8.5f);
            lblFooterStats.AutoSize = true;
            lblFooterStats.Location = new Point(S(20), S(17));
            footer.Controls.Add(lblFooterStats);

            btnExportCsv = MakeButton("Export CSV Report...", S(795), S(9), S(156), S(32), CardDark, Color.White);
            btnExportCsv.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnExportCsv.Enabled = false;
            btnExportCsv.Click += (s, e) => ExportCsv();
            footer.Controls.Add(btnExportCsv);

            // ---- Main Content Area (Fill) ----
            Panel host = new Panel();
            host.Dock = DockStyle.Fill;
            host.BackColor = BgDark;
            host.Padding = new Padding(S(20), S(6), S(20), S(10));
            Controls.Add(host);

            // Correct WinForms dock Z-order: Fill first (BringToFront), then inner top bars -> outer top header.
            host.BringToFront();
            Controls.SetChildIndex(tabBar, 1);
            Controls.SetChildIndex(drivesPanel, 2);
            Controls.SetChildIndex(header, 3);
            Controls.SetChildIndex(footer, 4);

            BuildSpacePanel(host);
            BuildDupesPanel(host);
            BuildLargestPanel(host);
            SwitchTab(0);
        }

        private void BuildSpacePanel(Panel host)
        {
            panelSpace = new Panel();
            panelSpace.Dock = DockStyle.Fill;
            panelSpace.BackColor = BgDark;
            host.Controls.Add(panelSpace);

            Label lblChart = new Label();
            lblChart.Text = "Top Folders by Size";
            lblChart.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            lblChart.ForeColor = Color.White;
            lblChart.AutoSize = true;
            lblChart.Location = new Point(0, S(4));
            panelSpace.Controls.Add(lblChart);

            chartPanel = new Panel();
            chartPanel.Location = new Point(0, S(30));
            chartPanel.Size = new Size(S(924), S(195));
            chartPanel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            chartPanel.BackColor = PanelDark;
            chartPanel.Paint += PaintFolderChart;
            panelSpace.Controls.Add(chartPanel);

            lvFolders = new ListView();
            lvFolders.View = View.Details;
            lvFolders.FullRowSelect = true;
            lvFolders.GridLines = true;
            lvFolders.BackColor = PanelDark;
            lvFolders.ForeColor = Color.FromArgb(235, 235, 240);
            lvFolders.Font = new Font("Segoe UI", 9.5f);
            lvFolders.Location = new Point(0, S(236));
            lvFolders.Size = new Size(S(924), S(178));
            lvFolders.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            lvFolders.Columns.Add("Folder", S(300));
            lvFolders.Columns.Add("Size", S(120));
            lvFolders.Columns.Add("Share %", S(95));
            lvFolders.Columns.Add("Files", S(95));
            lvFolders.Columns.Add("Path", S(290));
            lvFolders.DoubleClick += (s, e) => OpenSelectedFolderFromListView(lvFolders, 4);
            panelSpace.Controls.Add(lvFolders);
            IntPtr hFolders = lvFolders.Handle;

            btnOpenFolderSpace = MakeButton("Open Selected Folder", 0, S(422), S(175), S(32), CardDark, Color.White);
            btnOpenFolderSpace.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnOpenFolderSpace.Click += (s, e) => OpenSelectedFolderFromListView(lvFolders, 4);
            panelSpace.Controls.Add(btnOpenFolderSpace);
        }

        private void BuildDupesPanel(Panel host)
        {
            panelDupes = new Panel();
            panelDupes.Dock = DockStyle.Fill;
            panelDupes.BackColor = BgDark;
            host.Controls.Add(panelDupes);

            Panel banner = new Panel();
            banner.Location = new Point(0, S(4));
            banner.Size = new Size(S(924), S(46));
            banner.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            banner.BackColor = CardDark;
            panelDupes.Controls.Add(banner);

            lblDupeBanner = new Label();
            lblDupeBanner.Text = "Scan a folder to find exact SHA-256 duplicate files. Original copies stay safe; extras move only to Recycle Bin.";
            lblDupeBanner.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lblDupeBanner.ForeColor = Emerald;
            lblDupeBanner.AutoSize = true;
            lblDupeBanner.Location = new Point(S(14), S(14));
            banner.Controls.Add(lblDupeBanner);

            lvDupes = new ListView();
            lvDupes.View = View.Details;
            lvDupes.CheckBoxes = true;
            lvDupes.FullRowSelect = true;
            lvDupes.GridLines = true;
            lvDupes.BackColor = PanelDark;
            lvDupes.ForeColor = Color.FromArgb(235, 235, 240);
            lvDupes.Font = new Font("Segoe UI", 9f);
            lvDupes.Location = new Point(0, S(58));
            lvDupes.Size = new Size(S(924), S(356));
            lvDupes.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            lvDupes.Columns.Add("Status", S(150));
            lvDupes.Columns.Add("File Name", S(220));
            lvDupes.Columns.Add("Size", S(95));
            lvDupes.Columns.Add("Modified", S(130));
            lvDupes.Columns.Add("Location", S(305));
            lvDupes.ItemChecked += (s, e) => { if (!isPopulating) UpdateDupeButtonLabel(); };
            panelDupes.Controls.Add(lvDupes);
            IntPtr hDupes = lvDupes.Handle;

            btnAutoSelectDupes = MakeButton("Auto-Select Extra Copies (Keep Oldest)", 0, S(422), S(270), S(32), Color.FromArgb(37, 99, 235), Color.White);
            btnAutoSelectDupes.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnAutoSelectDupes.Click += (s, e) => AutoSelectExtraDuplicates();
            panelDupes.Controls.Add(btnAutoSelectDupes);

            btnRecycleDupes = MakeButton("Move Checked to Recycle Bin (0)", S(280), S(422), S(265), S(32), Color.FromArgb(185, 28, 28), Color.White);
            btnRecycleDupes.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnRecycleDupes.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            btnRecycleDupes.Click += (s, e) => RecycleCheckedItems(lvDupes, true);
            panelDupes.Controls.Add(btnRecycleDupes);
        }

        private void BuildLargestPanel(Panel host)
        {
            panelLargest = new Panel();
            panelLargest.Dock = DockStyle.Fill;
            panelLargest.BackColor = BgDark;
            host.Controls.Add(panelLargest);

            lvLargest = new ListView();
            lvLargest.View = View.Details;
            lvLargest.CheckBoxes = true;
            lvLargest.FullRowSelect = true;
            lvLargest.GridLines = true;
            lvLargest.BackColor = PanelDark;
            lvLargest.ForeColor = Color.FromArgb(235, 235, 240);
            lvLargest.Font = new Font("Segoe UI", 9.5f);
            lvLargest.Location = new Point(0, S(6));
            lvLargest.Size = new Size(S(924), S(408));
            lvLargest.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            lvLargest.Columns.Add("File Name", S(250));
            lvLargest.Columns.Add("Size", S(105));
            lvLargest.Columns.Add("Modified", S(135));
            lvLargest.Columns.Add("Folder", S(410));
            lvLargest.DoubleClick += (s, e) => OpenSelectedFolderFromListView(lvLargest, 3);
            panelLargest.Controls.Add(lvLargest);
            IntPtr hLargest = lvLargest.Handle;

            btnOpenFolderLargest = MakeButton("Open Containing Folder", 0, S(422), S(185), S(32), CardDark, Color.White);
            btnOpenFolderLargest.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnOpenFolderLargest.Click += (s, e) => OpenSelectedFolderFromListView(lvLargest, 3);
            panelLargest.Controls.Add(btnOpenFolderLargest);

            btnRecycleLargest = MakeButton("Move Checked to Recycle Bin", S(195), S(422), S(230), S(32), Color.FromArgb(185, 28, 28), Color.White);
            btnRecycleLargest.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnRecycleLargest.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            btnRecycleLargest.Click += (s, e) => RecycleCheckedItems(lvLargest, false);
            panelLargest.Controls.Add(btnRecycleLargest);
        }

        private Button MakeButton(string text, int x, int y, int w, int h, Color back, Color fore)
        {
            Button b = new Button();
            b.Text = text;
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = BorderDark;
            b.BackColor = back;
            b.ForeColor = fore;
            b.Cursor = Cursors.Hand;
            return b;
        }

        private Button MakeTabButton(string text, int x, bool active)
        {
            Button b = MakeButton(text, x, S(6), S(156), S(32), active ? PanelDark : BgDark, active ? Cyan : Color.FromArgb(160, 170, 185));
            b.Font = new Font("Segoe UI", 9.5f, active ? FontStyle.Bold : FontStyle.Regular);
            return b;
        }

        private void SwitchTab(int idx)
        {
            panelSpace.Visible = (idx == 0);
            panelDupes.Visible = (idx == 1);
            panelLargest.Visible = (idx == 2);

            StyleTab(tabSpace, idx == 0);
            StyleTab(tabDupes, idx == 1);
            StyleTab(tabLargest, idx == 2);
        }

        private void StyleTab(Button b, bool active)
        {
            b.BackColor = active ? PanelDark : BgDark;
            b.ForeColor = active ? Cyan : Color.FromArgb(160, 170, 185);
            b.Font = new Font("Segoe UI", 9.5f, active ? FontStyle.Bold : FontStyle.Regular);
        }

        public void RefreshDrivesStrip()
        {
            if (drivesPanel != null && !drivesPanel.IsDisposed)
            {
                drivesPanel.Invalidate();
            }
        }

        private void PaintDrivesPanel(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            List<DriveSummary> drives = DiskScanner.GetFixedDrives();
            if (drives.Count == 0) return;

            int padX = S(20);
            int gap = S(12);
            int maxCards = Math.Min(3, drives.Count);
            int availW = drivesPanel.ClientSize.Width - padX * 2 - gap * (maxCards - 1);
            int cardW = Math.Max(S(200), availW / maxCards);
            int cardH = S(58);
            int y = S(8);

            for (int i = 0; i < maxCards; i++)
            {
                DriveSummary d = drives[i];
                int x = padX + i * (cardW + gap);
                Rectangle rect = new Rectangle(x, y, cardW, cardH);

                using (SolidBrush bg = new SolidBrush(PanelDark))
                using (Pen border = new Pen(BorderDark, 1f))
                {
                    g.FillRectangle(bg, rect);
                    g.DrawRectangle(border, rect);
                }

                string title = string.Format("{0} ({1})", d.Name, d.VolumeLabel);
                string meta = string.Format("{0} free of {1} ({2:0}% used)",
                    DiskFormatter.FormatBytes(d.FreeBytes),
                    DiskFormatter.FormatBytes(d.TotalBytes),
                    d.UsedPercent);

                using (Font f1 = new Font("Segoe UI", 9.5f, FontStyle.Bold))
                using (Font f2 = new Font("Segoe UI", 8.5f))
                using (SolidBrush bWhite = new SolidBrush(Color.White))
                using (SolidBrush bMuted = new SolidBrush(Color.FromArgb(170, 180, 195)))
                {
                    g.DrawString(title, f1, bWhite, x + S(12), y + S(6));
                    g.DrawString(meta, f2, bMuted, x + S(12), y + S(24));
                }

                int barX = x + S(12);
                int barY = y + S(44);
                int barW = cardW - S(24);
                int barH = S(6);
                Color barColor = d.FreePercent < settings.LowSpaceThresholdPercent ? Coral : (d.UsedPercent > 80 ? Amber : Cyan);
                using (SolidBrush track = new SolidBrush(Color.FromArgb(40, 46, 58)))
                using (SolidBrush fill = new SolidBrush(barColor))
                {
                    g.FillRectangle(track, barX, barY, barW, barH);
                    int fillW = (int)Math.Max(2, barW * (d.UsedPercent / 100.0));
                    g.FillRectangle(fill, barX, barY, Math.Min(barW, fillW), barH);
                }
            }
        }

        private void PaintFolderChart(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (currentResult == null || currentResult.TopFolders.Count == 0)
            {
                using (Font f = new Font("Segoe UI", 10f))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(148, 163, 184)))
                {
                    g.DrawString("Click 'Scan Downloads', 'Scan C:\\ Drive', or 'Choose Folder...' above to inspect space usage.", f, b, S(18), S(82));
                }
                return;
            }

            int count = Math.Min(6, currentResult.TopFolders.Count);
            long maxBytes = currentResult.TopFolders[0].Bytes;
            if (maxBytes <= 0) maxBytes = 1;

            Color[] palette = new Color[] { Cyan, Emerald, Amber, Purple, Color.FromArgb(96, 165, 250), Coral };

            int rowH = S(28);
            int topPad = S(14);
            int labelW = S(210);
            int valueW = S(140);
            int barMaxW = Math.Max(S(100), chartPanel.ClientSize.Width - labelW - valueW - S(40));

            using (Font fName = new Font("Segoe UI", 9f, FontStyle.Bold))
            using (Font fVal = new Font("Segoe UI", 8.5f))
            using (SolidBrush bText = new SolidBrush(Color.White))
            using (SolidBrush bTrack = new SolidBrush(Color.FromArgb(35, 42, 54)))
            {
                for (int i = 0; i < count; i++)
                {
                    FolderUsageEntry entry = currentResult.TopFolders[i];
                    int y = topPad + i * rowH;

                    string shortName = DiskFormatter.ShortFolderName(entry.Name, 26);
                    g.DrawString(shortName, fName, bText, S(14), y + S(3));

                    int bx = labelW;
                    int by = y + S(5);
                    int bh = S(14);
                    g.FillRectangle(bTrack, bx, by, barMaxW, bh);

                    int bw = (int)Math.Round(barMaxW * ((double)entry.Bytes / (double)maxBytes));
                    if (bw < S(4) && entry.Bytes > 0) bw = S(4);
                    using (SolidBrush bFill = new SolidBrush(palette[i % palette.Length]))
                    {
                        g.FillRectangle(bFill, bx, by, Math.Min(barMaxW, bw), bh);
                    }

                    string valStr = string.Format("{0} ({1:0.0}%)", DiskFormatter.FormatBytes(entry.Bytes), entry.SharePercent);
                    g.DrawString(valStr, fVal, bText, bx + barMaxW + S(12), y + S(3));
                }
            }
        }

        private void BrowseAndScan()
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Select a folder or drive to scan with DiskMeter";
                if (!string.IsNullOrEmpty(settings.LastScanPath) && Directory.Exists(settings.LastScanPath))
                {
                    dlg.SelectedPath = settings.LastScanPath;
                }
                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                {
                    StartScan(dlg.SelectedPath);
                }
            }
        }

        public void StartScan(string path)
        {
            if (scanWorker != null && scanWorker.IsBusy) return;
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return;

            settings.LastScanPath = path;
            DataManager.SaveSettings(settings);

            cancelRequested = false;
            btnScanDownloads.Enabled = false;
            btnScanC.Enabled = false;
            btnBrowse.Enabled = false;
            btnCancel.Enabled = true;
            btnExportCsv.Enabled = false;
            lblSubtitle.Text = "Starting scan on " + path + " ...";

            scanWorker = new BackgroundWorker();
            scanWorker.WorkerReportsProgress = true;
            scanWorker.DoWork += (s, e) =>
            {
                e.Result = DiskScanner.ScanDirectory(
                    path,
                    () => cancelRequested,
                    msg => { try { scanWorker.ReportProgress(0, msg); } catch { } }
                );
            };
            scanWorker.ProgressChanged += (s, e) =>
            {
                string msg = e.UserState as string;
                if (!string.IsNullOrEmpty(msg) && !IsDisposed)
                {
                    lblSubtitle.Text = msg;
                }
            };
            scanWorker.RunWorkerCompleted += (s, e) =>
            {
                if (IsDisposed) return;
                btnScanDownloads.Enabled = true;
                btnScanC.Enabled = true;
                btnBrowse.Enabled = true;
                btnCancel.Enabled = false;

                if (e.Error != null)
                {
                    lblSubtitle.Text = "Scan error: " + e.Error.Message;
                    return;
                }

                currentResult = e.Result as DiskScanResult;
                PopulateResults();
            };
            scanWorker.RunWorkerAsync();
        }

        private void PopulateResults()
        {
            if (currentResult == null) return;

            lblSubtitle.Text = string.Format("Scanned {0} — {1:N0} files ({2}) in {3:N0} folders{4}",
                currentResult.RootPath,
                currentResult.TotalFiles,
                DiskFormatter.FormatBytes(currentResult.TotalBytes),
                currentResult.ScannedFolders,
                currentResult.WasCancelled ? " [Cancelled]" : "");

            // Populate Folder ListView
            lvFolders.BeginUpdate();
            lvFolders.Items.Clear();
            foreach (FolderUsageEntry f in currentResult.TopFolders)
            {
                ListViewItem item = new ListViewItem(f.Name);
                item.SubItems.Add(DiskFormatter.FormatBytes(f.Bytes));
                item.SubItems.Add(string.Format("{0:0.0}%", f.SharePercent));
                item.SubItems.Add(f.FileCount.ToString("N0"));
                item.SubItems.Add(f.FullPath);
                lvFolders.Items.Add(item);
            }
            lvFolders.EndUpdate();

            // Populate Duplicate Groups cleanly without lazy-handle ItemChecked races
            isPopulating = true;
            lvDupes.BeginUpdate();
            try
            {
                lvDupes.Items.Clear();
                int groupIndex = 0;
                foreach (DuplicateGroup g in currentResult.DuplicateGroups)
                {
                    groupIndex++;
                    for (int i = 0; i < g.Files.Count; i++)
                    {
                        FileUsageEntry fe = g.Files[i];
                        bool isOriginal = (i == 0);
                        string badge = isOriginal
                            ? string.Format("#{0} Original (Keep)", groupIndex)
                            : string.Format("#{0} Duplicate", groupIndex);
                        ListViewItem item = new ListViewItem(badge);
                        item.SubItems.Add(fe.Name);
                        item.SubItems.Add(DiskFormatter.FormatBytes(fe.Bytes));
                        item.SubItems.Add(fe.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
                        item.SubItems.Add(fe.FullPath);
                        item.Tag = fe;
                        item.ForeColor = isOriginal ? Emerald : Amber;
                        lvDupes.Items.Add(item);
                        item.Checked = !isOriginal;
                    }
                }
            }
            finally
            {
                lvDupes.EndUpdate();
                isPopulating = false;
            }

            // Populate Largest Files
            lvLargest.BeginUpdate();
            lvLargest.Items.Clear();
            foreach (FileUsageEntry f in currentResult.LargestFiles)
            {
                ListViewItem item = new ListViewItem(f.Name);
                item.SubItems.Add(DiskFormatter.FormatBytes(f.Bytes));
                item.SubItems.Add(f.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
                item.SubItems.Add(f.DirectoryName);
                item.Tag = f;
                lvLargest.Items.Add(item);
            }
            lvLargest.EndUpdate();

            tabDupes.Text = string.Format("Duplicate Finder ({0})", currentResult.DuplicateGroups.Count);
            tabLargest.Text = string.Format("Largest Files ({0})", currentResult.LargestFiles.Count);

            if (currentResult.DuplicateGroups.Count > 0)
            {
                lblDupeBanner.Text = string.Format("Found {0} exact SHA-256 duplicate set(s) — {1} safely recoverable via Recycle Bin.",
                    currentResult.DuplicateGroups.Count,
                    DiskFormatter.FormatBytes(currentResult.TotalRecoverableDuplicateBytes));
                lblDupeBanner.ForeColor = Amber;
            }
            else
            {
                lblDupeBanner.Text = "No exact duplicate files found in this folder.";
                lblDupeBanner.ForeColor = Emerald;
            }

            lblFooterStats.Text = string.Format("Last scan: {0:HH:mm:ss} · Skipped protected folders: {1} · Recycle Bin safe delete enabled",
                currentResult.ScannedAt, currentResult.SkippedFolders);

            btnExportCsv.Enabled = true;
            chartPanel.Invalidate();
            RefreshDrivesStrip();
            UpdateDupeButtonLabel();
        }

        private void AutoSelectExtraDuplicates()
        {
            isPopulating = true;
            try
            {
                foreach (ListViewItem item in lvDupes.Items)
                {
                    if (item == null) continue;
                    item.Checked = item.Text.IndexOf("Duplicate", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            finally
            {
                isPopulating = false;
            }
            UpdateDupeButtonLabel();
        }

        private void UpdateDupeButtonLabel()
        {
            if (btnRecycleDupes == null || lvDupes == null) return;
            int count = 0;
            long bytes = 0;
            foreach (ListViewItem item in lvDupes.Items)
            {
                if (item != null && item.Checked)
                {
                    count++;
                    FileUsageEntry f = item.Tag as FileUsageEntry;
                    if (f != null) bytes += f.Bytes;
                }
            }
            btnRecycleDupes.Text = string.Format("Move Checked to Recycle Bin ({0} · {1})", count, DiskFormatter.FormatBytes(bytes));
        }

        private void RecycleCheckedItems(ListView lv, bool warnOriginal)
        {
            List<string> paths = new List<string>();
            long totalBytes = 0;
            bool includesOriginal = false;

            foreach (ListViewItem item in lv.Items)
            {
                if (item == null || !item.Checked) continue;
                FileUsageEntry f = item.Tag as FileUsageEntry;
                if (f != null && File.Exists(f.FullPath))
                {
                    paths.Add(f.FullPath);
                    totalBytes += f.Bytes;
                    if (warnOriginal && item.Text.IndexOf("Original", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        includesOriginal = true;
                    }
                }
            }

            if (paths.Count == 0)
            {
                MessageBox.Show(this, "Check at least one file first.", "DiskMeter", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string extraWarn = includesOriginal
                ? "\r\n\r\nNotice: One or more checked items are marked as Original (Keep). Make sure you still want them recycled."
                : "";

            DialogResult confirm = MessageBox.Show(
                this,
                string.Format("Move {0} file(s) ({1}) to the Windows Recycle Bin?\r\n\r\nNothing is permanently deleted — you can restore them from Recycle Bin anytime.{2}",
                    paths.Count, DiskFormatter.FormatBytes(totalBytes), extraWarn),
                "Confirm Safe Cleanup",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            string err;
            if (!NativeMethods.MoveFilesToRecycleBin(paths, Handle, out err))
            {
                MessageBox.Show(this, "Could not move files to Recycle Bin: " + err, "DiskMeter", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            RefreshDrivesStrip();
            if (!string.IsNullOrEmpty(currentResult != null ? currentResult.RootPath : ""))
            {
                StartScan(currentResult.RootPath);
            }
        }

        private void OpenSelectedFolderFromListView(ListView lv, int pathColIdx)
        {
            if (lv.SelectedItems.Count == 0) return;
            string p = lv.SelectedItems[0].SubItems[pathColIdx].Text;
            if (File.Exists(p))
            {
                p = Path.GetDirectoryName(p);
            }
            if (!string.IsNullOrEmpty(p) && Directory.Exists(p))
            {
                try { Process.Start("explorer.exe", "\"" + p + "\""); } catch { }
            }
        }

        private void ExportCsv()
        {
            if (currentResult == null) return;
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Filter = "CSV Files (*.csv)|*.csv";
                dlg.FileName = string.Format("DiskMeter-Report-{0:yyyyMMdd-HHmm}.csv", DateTime.Now);
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("Section,Name,SizeBytes,SizeFormatted,Details");
                    foreach (FolderUsageEntry f in currentResult.TopFolders)
                    {
                        sb.AppendLine(string.Format("Folder,\"{0}\",{1},\"{2}\",\"{3}\"",
                            f.Name.Replace("\"", "\"\""), f.Bytes, DiskFormatter.FormatBytes(f.Bytes), f.FullPath.Replace("\"", "\"\"")));
                    }
                    foreach (DuplicateGroup g in currentResult.DuplicateGroups)
                    {
                        foreach (FileUsageEntry fe in g.Files)
                        {
                            sb.AppendLine(string.Format("Duplicate,\"{0}\",{1},\"{2}\",\"{3}\"",
                                fe.Name.Replace("\"", "\"\""), fe.Bytes, DiskFormatter.FormatBytes(fe.Bytes), fe.FullPath.Replace("\"", "\"\"")));
                        }
                    }
                    File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
                    MessageBox.Show(this, "Exported CSV report to:\r\n" + dlg.FileName, "DiskMeter", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }
    }
}
