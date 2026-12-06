using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace DiskMeter
{
    public static class NativeMethods
    {
        public const int WM_NCLBUTTONDOWN = 0x00A1;
        public const int HT_CAPTION = 0x2;
        public const int WM_DPICHANGED = 0x02E0;

        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOREDRAW = 0x0008;
        public const uint SWP_NOACTIVATE = 0x0010;

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int GWL_STYLE = -16;
        public const int WS_CAPTION = 0x00C00000;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public int Width { get { return Right - Left; } }
            public int Height { get { return Bottom - Top; } }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct APPBARDATA
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public int lParam;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }

        public const uint FO_DELETE = 0x0003;
        public const ushort FOF_SILENT = 0x0004;
        public const ushort FOF_NOCONFIRMATION = 0x0010;
        public const ushort FOF_ALLOWUNDO = 0x0040;
        public const ushort FOF_NOERRORUI = 0x0400;

        public const uint ABM_GETTASKBARPOS = 0x00000005;
        public const uint ABE_LEFT = 0;
        public const uint ABE_TOP = 1;
        public const uint ABE_RIGHT = 2;
        public const uint ABE_BOTTOM = 3;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);

        [DllImport("shell32.dll")]
        public static extern IntPtr SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern IntPtr GetDesktopWindow();

        [DllImport("user32.dll")]
        public static extern IntPtr GetShellWindow();

        [DllImport("user32.dll")]
        public static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
        public static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        public static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        public static int GetWindowLong(IntPtr hWnd, int nIndex)
        {
            if (IntPtr.Size == 8)
                return (int)GetWindowLongPtr64(hWnd, nIndex).ToInt64();
            else
                return GetWindowLong32(hWnd, nIndex);
        }

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("shcore.dll")]
        public static extern int SetProcessDpiAwareness(int awareness);

        public static void EnableHighDpi()
        {
            try { SetProcessDpiAwareness(2); }
            catch
            {
                try { SetProcessDPIAware(); } catch { }
            }
        }

        public static float GetWindowDpiScale(IntPtr hwnd)
        {
            try
            {
                if (hwnd != IntPtr.Zero)
                {
                    uint dpi = GetDpiForWindow(hwnd);
                    if (dpi >= 96) return dpi / 96f;
                }
            }
            catch { }

            try
            {
                using (Graphics g = Graphics.FromHwnd(hwnd))
                {
                    if (g.DpiX >= 96f) return g.DpiX / 96f;
                }
            }
            catch { }

            return 1.0f;
        }

        public static bool GetTaskbarPosition(out RECT rect, out uint edge)
        {
            APPBARDATA abd = new APPBARDATA();
            abd.cbSize = (uint)Marshal.SizeOf(typeof(APPBARDATA));
            IntPtr ret = SHAppBarMessage(ABM_GETTASKBARPOS, ref abd);
            if (ret != IntPtr.Zero && abd.rc.Width > 0 && abd.rc.Height > 0)
            {
                rect = abd.rc;
                edge = abd.uEdge;
                return true;
            }

            IntPtr tray = FindWindow("Shell_TrayWnd", null);
            if (tray != IntPtr.Zero && GetWindowRect(tray, out rect))
            {
                edge = ABE_BOTTOM;
                return true;
            }

            rect = new RECT();
            edge = ABE_BOTTOM;
            return false;
        }

        public static bool IsForegroundWindowFullscreen()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == GetDesktopWindow() || fg == GetShellWindow()) return false;

                StringBuilder sb = new StringBuilder(256);
                GetClassName(fg, sb, 256);
                string cls = sb.ToString();
                if (cls == "Shell_TrayWnd" || cls == "Progman" || cls == "WorkerW") return false;

                int style = GetWindowLong(fg, GWL_STYLE);
                if ((style & WS_CAPTION) == WS_CAPTION) return false;

                RECT fgRect;
                if (!GetWindowRect(fg, out fgRect)) return false;

                Screen screen = Screen.FromHandle(fg);
                Rectangle sBounds = screen.Bounds;
                if (!(fgRect.Left <= sBounds.Left && fgRect.Top <= sBounds.Top &&
                      fgRect.Right >= sBounds.Right && fgRect.Bottom >= sBounds.Bottom))
                {
                    return false;
                }

                IntPtr tray = FindWindow("Shell_TrayWnd", null);
                if (tray != IntPtr.Zero && IsWindowVisible(tray))
                {
                    RECT trayRect;
                    if (GetWindowRect(tray, out trayRect))
                    {
                        int trayMidX = (trayRect.Left + trayRect.Right) / 2;
                        int trayMidY = (trayRect.Top + trayRect.Bottom) / 2;
                        if (trayMidX >= fgRect.Left && trayMidX <= fgRect.Right &&
                            trayMidY >= fgRect.Top && trayMidY <= fgRect.Bottom)
                        {
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Safely moves one or more files to the Windows Recycle Bin (FOF_ALLOWUNDO).
        /// Never silently falls back to permanent deletion.
        /// </summary>
        public static bool MoveFilesToRecycleBin(IEnumerable<string> paths, IntPtr ownerHwnd, out string errorMessage)
        {
            errorMessage = "";
            List<string> list = new List<string>();
            if (paths != null)
            {
                foreach (string p in paths)
                {
                    if (!string.IsNullOrEmpty(p))
                    {
                        list.Add(p);
                    }
                }
            }
            if (list.Count == 0) return true;

            try
            {
                SHFILEOPSTRUCT op = new SHFILEOPSTRUCT();
                op.hwnd = ownerHwnd;
                op.wFunc = FO_DELETE;
                op.pFrom = string.Join("\0", list.ToArray()) + "\0\0";
                op.pTo = null;
                op.fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI);
                int result = SHFileOperation(ref op);
                if (result != 0 || op.fAnyOperationsAborted)
                {
                    errorMessage = op.fAnyOperationsAborted
                        ? "Operation aborted."
                        : "Windows Recycle Bin returned error code " + result + ".";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }
    }
}
