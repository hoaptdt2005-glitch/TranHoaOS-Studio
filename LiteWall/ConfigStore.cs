using System;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace LiteWall
{
    internal sealed class LiteWallConfig
    {
        public string MediaPath { get; set; }
        public bool AutoPauseOnFullscreen { get; set; }
        public bool Muted { get; set; }
        public double Volume { get; set; }

        public LiteWallConfig()
        {
            MediaPath = string.Empty;
            AutoPauseOnFullscreen = true;
            Muted = true;
            Volume = 0.35;
        }
    }

    internal static class ConfigStore
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "LiteWall";

        public static string ConfigDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiteWall"); }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(ConfigDir, "config.ini"); }
        }

        public static LiteWallConfig Load(string fallbackMediaPath)
        {
            var cfg = new LiteWallConfig { MediaPath = fallbackMediaPath };
            if (!File.Exists(ConfigPath))
                return cfg;

            foreach (string rawLine in File.ReadAllLines(ConfigPath, Encoding.UTF8))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;

                string key = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1).Trim();

                if (key.Equals("MediaPath", StringComparison.OrdinalIgnoreCase) && File.Exists(val))
                    cfg.MediaPath = val;
                else if (key.Equals("AutoPauseOnFullscreen", StringComparison.OrdinalIgnoreCase))
                    cfg.AutoPauseOnFullscreen = val.Equals("true", StringComparison.OrdinalIgnoreCase);
                else if (key.Equals("Muted", StringComparison.OrdinalIgnoreCase))
                    cfg.Muted = val.Equals("true", StringComparison.OrdinalIgnoreCase);
                else if (key.Equals("Volume", StringComparison.OrdinalIgnoreCase))
                {
                    double v;
                    if (double.TryParse(val, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out v))
                        cfg.Volume = Math.Max(0.0, Math.Min(1.0, v));
                }
            }
            return cfg;
        }

        public static void Save(LiteWallConfig cfg)
        {
            Directory.CreateDirectory(ConfigDir);
            var sb = new StringBuilder();
            sb.AppendLine("# LiteWall Configuration");
            sb.AppendLine("MediaPath=" + cfg.MediaPath);
            sb.AppendLine("AutoPauseOnFullscreen=" + (cfg.AutoPauseOnFullscreen ? "true" : "false"));
            sb.AppendLine("Muted=" + (cfg.Muted ? "true" : "false"));
            sb.AppendLine("Volume=" + cfg.Volume.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            File.WriteAllText(ConfigPath, sb.ToString(), new UTF8Encoding(false));
        }

        public static bool IsStartupEnabled()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
            {
                return key != null && key.GetValue(RunValueName) != null;
            }
        }

        public static void SetStartupEnabled(bool enable, string exePath)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
            {
                if (key == null) return;
                if (enable)
                    key.SetValue(RunValueName, "\"" + exePath + "\"", RegistryValueKind.String);
                else if (key.GetValue(RunValueName) != null)
                    key.DeleteValue(RunValueName, false);
            }
        }
    }
}
