using System;

namespace DiskMeter
{
    [Serializable]
    public class AppSettings
    {
        public bool ShowTaskbarStrip { get; set; }
        public int WidgetX { get; set; }
        public int WidgetY { get; set; }
        public double WidgetOpacity { get; set; }
        public bool LockPosition { get; set; }
        public bool StartWithWindows { get; set; }
        public bool AutoHideFullscreen { get; set; }
        public bool ShowLowSpaceAlert { get; set; }
        public int LowSpaceThresholdPercent { get; set; }
        public string LastScanPath { get; set; }

        public AppSettings()
        {
            ShowTaskbarStrip = true;
            WidgetX = -1;
            WidgetY = -1;
            WidgetOpacity = 0.95;
            LockPosition = false;
            StartWithWindows = false;
            AutoHideFullscreen = true;
            ShowLowSpaceAlert = true;
            LowSpaceThresholdPercent = 10;
            LastScanPath = "";
        }

        public void Normalize()
        {
            if (double.IsNaN(WidgetOpacity) || WidgetOpacity < 0.25 || WidgetOpacity > 1.0)
            {
                WidgetOpacity = 0.95;
            }
            if (LowSpaceThresholdPercent < 3 || LowSpaceThresholdPercent > 50)
            {
                LowSpaceThresholdPercent = 10;
            }
            if (LastScanPath == null)
            {
                LastScanPath = "";
            }
        }
    }
}
