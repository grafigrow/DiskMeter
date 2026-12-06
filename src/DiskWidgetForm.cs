using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace DiskMeter
{
    public class DiskWidgetForm : Form
    {
        private AppSettings settings;
        private NotifyIcon notifyIcon;
        private ContextMenuStrip contextMenu;
        private DiskMainForm mainForm;

        private Timer pollTimer;
        private Timer fullscreenCheckTimer;
        private uint taskbarCreatedMessage;
        private bool hiddenByFullscreen = false;
        private bool isSnapping = false;
        private bool alertedLowSpace = false;
        private string pendingScanPath = null;

        private DriveSummary primaryDrive;

        private static readonly Color BgColor = Color.FromArgb(24, 24, 28);
        private static readonly Color BorderColor = Color.FromArgb(58, 58, 70);
        private static readonly Color CyanColor = Color.FromArgb(0, 229, 255);
        private static readonly Color GreenColor = Color.FromArgb(52, 211, 153);
        private static readonly Color AmberColor = Color.FromArgb(255, 145, 0);
        private static readonly Color RedColor = Color.FromArgb(248, 113, 113);

        public DiskWidgetForm(AppSettings appSettings, bool startMinimizedToTray, string initialScanPath)
        {
            settings = appSettings;
            pendingScanPath = initialScanPath;
            taskbarCreatedMessage = NativeMethods.RegisterWindowMessage("TaskbarCreated");

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = BgColor;
            Opacity = settings.WidgetOpacity;

            InitTrayIcon();
            BuildContextMenu();
            UpdateDriveStats();
            UpdateWidgetSize();
            ApplyPosition();

            MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left && !settings.LockPosition)
                {
                    NativeMethods.ReleaseCapture();
                    NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, NativeMethods.HT_CAPTION, 0);
                }
            };
            MouseDoubleClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left) OpenMainWindow();
            };
            MouseEnter += (s, e) => EnsureTopmostZOrder();
            Move += (s, e) =>
            {
                if (!isSnapping && Visible && !hiddenByFullscreen)
                {
                    settings.WidgetX = Location.X;
                    settings.WidgetY = Location.Y;
                    DataManager.SaveSettings(settings);
                }
            };

            pollTimer = new Timer();
            pollTimer.Interval = 5000;
            pollTimer.Tick += (s, e) => UpdateDriveStats();
            pollTimer.Start();

            fullscreenCheckTimer = new Timer();
            fullscreenCheckTimer.Interval = 1500;
            fullscreenCheckTimer.Tick += (s, e) => CheckFullscreenAutoHide();
            fullscreenCheckTimer.Start();

            if (!startMinimizedToTray)
            {
                BeginInvoke(new Action(OpenMainWindow));
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == taskbarCreatedMessage && taskbarCreatedMessage != 0)
            {
                if (settings.ShowTaskbarStrip && !hiddenByFullscreen)
                {
                    if (!Visible) Show();
                    if (settings.WidgetX < 0 || settings.WidgetY < 0)
                    {
                        SnapToTaskbar();
                    }
                    EnsureTopmostZOrder();
                }
            }
            base.WndProc(ref m);
        }

        public static Icon LoadAppIcon()
        {
            try
            {
                Icon exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (exeIcon != null) return exeIcon;
            }
            catch { }

            try
            {
                string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.ico");
                if (File.Exists(icoPath)) return new Icon(icoPath);
            }
            catch { }

            return SystemIcons.Application;
        }

        private void InitTrayIcon()
        {
            notifyIcon = new NotifyIcon();
            notifyIcon.Icon = LoadAppIcon();
            notifyIcon.Text = "DiskMeter - Storage Analyzer";
            notifyIcon.Visible = true;
            notifyIcon.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left) OpenMainWindow();
            };
        }

        private void BuildContextMenu()
        {
            contextMenu = new ContextMenuStrip();
            contextMenu.BackColor = Color.FromArgb(30, 30, 36);
            contextMenu.ForeColor = Color.White;

            ToolStripMenuItem openItem = new ToolStripMenuItem("Open DiskMeter Studio...", null, (s, e) => OpenMainWindow());
            openItem.Font = new Font(contextMenu.Font, FontStyle.Bold);
            contextMenu.Items.Add(openItem);
            contextMenu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem stripItem = new ToolStripMenuItem("Show Taskbar Free-Space Strip");
            stripItem.Checked = settings.ShowTaskbarStrip;
            stripItem.Click += (s, e) =>
            {
                settings.ShowTaskbarStrip = !settings.ShowTaskbarStrip;
                DataManager.SaveSettings(settings);
                SyncVisibility();
                BuildContextMenu();
            };
            contextMenu.Items.Add(stripItem);

            ToolStripMenuItem snapItem = new ToolStripMenuItem("Snap to Taskbar", null, (s, e) => SnapToTaskbar());
            contextMenu.Items.Add(snapItem);

            ToolStripMenuItem lockItem = new ToolStripMenuItem("Lock Widget Position");
            lockItem.Checked = settings.LockPosition;
            lockItem.Click += (s, e) =>
            {
                settings.LockPosition = !settings.LockPosition;
                DataManager.SaveSettings(settings);
                BuildContextMenu();
            };
            contextMenu.Items.Add(lockItem);

            ToolStripMenuItem startupItem = new ToolStripMenuItem("Start with Windows");
            startupItem.Checked = settings.StartWithWindows;
            startupItem.Click += (s, e) =>
            {
                settings.StartWithWindows = !settings.StartWithWindows;
                StartupHelper.SetStartup(settings.StartWithWindows, Application.ExecutablePath);
                DataManager.SaveSettings(settings);
                BuildContextMenu();
            };
            contextMenu.Items.Add(startupItem);

            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add(new ToolStripMenuItem("Exit DiskMeter", null, (s, e) => ExitApp()));

            ContextMenuStrip = contextMenu;
            notifyIcon.ContextMenuStrip = contextMenu;
        }

        public void SyncVisibility()
        {
            if (settings.ShowTaskbarStrip && !hiddenByFullscreen)
            {
                if (!Visible) Show();
                EnsureTopmostZOrder();
            }
            else
            {
                if (Visible) Hide();
            }
            BuildContextMenu();
        }

        public void OpenMainWindow()
        {
            if (mainForm == null || mainForm.IsDisposed)
            {
                mainForm = new DiskMainForm(settings, () => SyncVisibility());
            }
            if (!mainForm.Visible) mainForm.Show();
            if (mainForm.WindowState == FormWindowState.Minimized)
            {
                mainForm.WindowState = FormWindowState.Normal;
            }
            mainForm.BringToFront();
            mainForm.Activate();
            if (!string.IsNullOrEmpty(pendingScanPath) && Directory.Exists(pendingScanPath))
            {
                string scanTarget = pendingScanPath;
                pendingScanPath = null;
                mainForm.StartScan(scanTarget);
            }
        }

        private void UpdateDriveStats()
        {
            List<DriveSummary> drives = DiskScanner.GetFixedDrives();
            primaryDrive = drives.Count > 0 ? drives[0] : null;
            if (primaryDrive != null)
            {
                string tip = string.Format("DiskMeter · {0} {1} free ({2:0}% used)",
                    primaryDrive.Name, DiskFormatter.FormatBytes(primaryDrive.FreeBytes), primaryDrive.UsedPercent);
                if (tip.Length > 63) tip = tip.Substring(0, 63);
                try { notifyIcon.Text = tip; } catch { }

                if (settings.ShowLowSpaceAlert && !alertedLowSpace && primaryDrive.FreePercent < settings.LowSpaceThresholdPercent)
                {
                    alertedLowSpace = true;
                    try
                    {
                        notifyIcon.ShowBalloonTip(8000, "DiskMeter — Low Disk Space",
                            string.Format("Drive {0} only has {1} ({2:0.0}%) free space left. Click to inspect & free space.",
                                primaryDrive.Name, DiskFormatter.FormatBytes(primaryDrive.FreeBytes), primaryDrive.FreePercent),
                            ToolTipIcon.Warning);
                    }
                    catch { }
                }
            }
            Invalidate();
        }

        private void UpdateWidgetSize()
        {
            float scale = Math.Max(1.0f, NativeMethods.GetWindowDpiScale(Handle));
            Size = new Size((int)Math.Round(132 * scale), (int)Math.Round(34 * scale));
        }

        private void ApplyPosition()
        {
            if (settings.WidgetX >= 0 && settings.WidgetY >= 0)
            {
                Location = new Point(settings.WidgetX, settings.WidgetY);
            }
            else
            {
                SnapToTaskbar();
            }
        }

        private void SnapToTaskbar()
        {
            isSnapping = true;
            try
            {
                NativeMethods.RECT tbRect;
                uint edge;
                if (NativeMethods.GetTaskbarPosition(out tbRect, out edge))
                {
                    int x = tbRect.Right - Width - 260;
                    if (x < tbRect.Left + 8) x = tbRect.Left + 8;
                    int y = tbRect.Top + Math.Max(2, (tbRect.Height - Height) / 2);
                    Location = new Point(x, y);
                }
                else
                {
                    Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                    Location = new Point(wa.Right - Width - 12, wa.Bottom - Height - 8);
                }
                settings.WidgetX = Location.X;
                settings.WidgetY = Location.Y;
                DataManager.SaveSettings(settings);
            }
            finally
            {
                isSnapping = false;
            }
        }

        private void EnsureTopmostZOrder()
        {
            if (!Visible || hiddenByFullscreen) return;
            NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        }

        private void CheckFullscreenAutoHide()
        {
            if (!settings.AutoHideFullscreen) return;
            bool isFs = NativeMethods.IsForegroundWindowFullscreen();
            if (isFs && !hiddenByFullscreen)
            {
                hiddenByFullscreen = true;
                if (Visible) Hide();
            }
            else if (!isFs && hiddenByFullscreen)
            {
                hiddenByFullscreen = false;
                if (settings.ShowTaskbarStrip)
                {
                    Show();
                    EnsureTopmostZOrder();
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            float scale = Math.Max(1.0f, NativeMethods.GetWindowDpiScale(Handle));
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (SolidBrush bg = new SolidBrush(BgColor))
            using (Pen border = new Pen(BorderColor, 1f))
            {
                g.FillRectangle(bg, rect);
                g.DrawRectangle(border, rect);
            }

            string text = primaryDrive != null
                ? string.Format("{0} {1} free", primaryDrive.Name, DiskFormatter.FormatBytes(primaryDrive.FreeBytes))
                : "DiskMeter";
            Color c = primaryDrive == null ? CyanColor : (primaryDrive.FreePercent < settings.LowSpaceThresholdPercent ? RedColor : (primaryDrive.UsedPercent > 80 ? AmberColor : GreenColor));

            using (Font f = new Font("Segoe UI", 9f, FontStyle.Bold))
            using (SolidBrush br = new SolidBrush(c))
            {
                SizeF sz = g.MeasureString(text, f);
                float tx = Math.Max(4, (Width - sz.Width) / 2f);
                float ty = Math.Max(2, (Height - sz.Height) / 2f);
                g.DrawString(text, f, br, tx, ty);
            }
        }

        private void ExitApp()
        {
            try
            {
                if (notifyIcon != null)
                {
                    notifyIcon.Visible = false;
                    notifyIcon.Dispose();
                }
            }
            catch { }
            Application.Exit();
        }
    }
}
