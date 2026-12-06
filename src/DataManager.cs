using System;
using System.IO;
using System.Web.Script.Serialization;

namespace DiskMeter
{
    public static class DataManager
    {
        private static readonly object SyncLock = new object();

        public static string GetDataDirectory()
        {
            string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appDir = Path.Combine(baseDir, "DiskMeter");
            if (!Directory.Exists(appDir))
            {
                Directory.CreateDirectory(appDir);
            }
            return appDir;
        }

        public static string GetSettingsPath()
        {
            return Path.Combine(GetDataDirectory(), "settings.json");
        }

        public static AppSettings LoadSettings()
        {
            lock (SyncLock)
            {
                try
                {
                    string path = GetSettingsPath();
                    if (File.Exists(path))
                    {
                        string json = File.ReadAllText(path);
                        JavaScriptSerializer ser = new JavaScriptSerializer();
                        AppSettings s = ser.Deserialize<AppSettings>(json);
                        if (s != null)
                        {
                            s.Normalize();
                            return s;
                        }
                    }
                }
                catch { }
                AppSettings def = new AppSettings();
                def.Normalize();
                return def;
            }
        }

        public static void SaveSettings(AppSettings settings)
        {
            if (settings == null) return;
            lock (SyncLock)
            {
                try
                {
                    settings.Normalize();
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    string json = ser.Serialize(settings);
                    File.WriteAllText(GetSettingsPath(), json);
                }
                catch { }
            }
        }
    }
}
