using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace DiskMeter
{
    static class Program
    {
        private const string MutexName = "Local\\DiskMeter_SingleInstance_Mutex_648219";

        [STAThread]
        static void Main(string[] args)
        {
            try
            {
                bool resetPos = false;
                bool startTray = false;
                bool selfTest = false;
                string initialScanPath = null;

                if (args != null)
                {
                    for (int i = 0; i < args.Length; i++)
                    {
                        string arg = args[i];
                        if (string.Equals(arg, "--reset", StringComparison.OrdinalIgnoreCase)) resetPos = true;
                        else if (string.Equals(arg, "--tray", StringComparison.OrdinalIgnoreCase)) startTray = true;
                        else if (string.Equals(arg, "--selftest", StringComparison.OrdinalIgnoreCase)) selfTest = true;
                        else if (string.Equals(arg, "--scan", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                        {
                            initialScanPath = args[++i];
                        }
                    }
                }

                if (selfTest)
                {
                    Environment.Exit(RunSelfTest());
                    return;
                }

                NativeMethods.EnableHighDpi();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                bool createdNew = false;
                Mutex mutex = null;
                try { mutex = new Mutex(true, MutexName, out createdNew); }
                catch { createdNew = true; }

                if (!createdNew && mutex != null)
                {
                    return;
                }

                AppSettings settings = DataManager.LoadSettings();
                if (resetPos)
                {
                    settings.WidgetX = -1;
                    settings.WidgetY = -1;
                    settings.ShowTaskbarStrip = true;
                    DataManager.SaveSettings(settings);
                }

                if (settings.StartWithWindows)
                {
                    StartupHelper.EnsureStartupSynced(Application.ExecutablePath);
                }

                DiskWidgetForm widget = new DiskWidgetForm(settings, startTray, initialScanPath);
                if (settings.ShowTaskbarStrip)
                {
                    widget.Show();
                }

                Application.Run();

                if (mutex != null)
                {
                    try { mutex.ReleaseMutex(); } catch { }
                    mutex.Dispose();
                }
            }
            catch { }
        }

        private static int RunSelfTest()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "DiskMeter_SelfTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(tempDir, "Photos"));
                Directory.CreateDirectory(Path.Combine(tempDir, "Backups"));

                // Synthetic proof: two identical 12 KB files + one 12 KB near-duplicate differing at byte 6000
                byte[] payloadA = new byte[12288];
                for (int i = 0; i < payloadA.Length; i++) payloadA[i] = (byte)((i * 31) & 0xFF);
                byte[] payloadB = (byte[])payloadA.Clone();
                payloadB[6000] ^= 0xFF;

                string f1 = Path.Combine(tempDir, "Photos", "holiday.bin");
                string f2 = Path.Combine(tempDir, "Backups", "holiday_copy.bin");
                string f3 = Path.Combine(tempDir, "Backups", "holiday_edited.bin");
                File.WriteAllBytes(f1, payloadA);
                File.WriteAllBytes(f2, payloadA);
                File.WriteAllBytes(f3, payloadB);

                List<DriveSummary> drives = DiskScanner.GetFixedDrives();
                Console.WriteLine("SELFTEST drives_count=" + drives.Count);

                DiskScanResult res = DiskScanner.ScanDirectory(tempDir, () => false, null);
                Console.WriteLine("SELFTEST files=" + res.TotalFiles);
                Console.WriteLine("SELFTEST total_bytes=" + res.TotalBytes);
                Console.WriteLine("SELFTEST dupe_groups=" + res.DuplicateGroups.Count);
                Console.WriteLine("SELFTEST recoverable_bytes=" + res.TotalRecoverableDuplicateBytes);

                bool ok = drives.Count >= 1
                    && res.TotalFiles == 3
                    && res.TotalBytes == 36864
                    && res.DuplicateGroups.Count == 1
                    && res.TotalRecoverableDuplicateBytes == 12288;

                Console.WriteLine("SELFTEST verdict=" + (ok ? "PASS" : "FAIL"));
                return ok ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("SELFTEST error=" + ex.Message);
                return 1;
            }
            finally
            {
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
            }
        }
    }
}
