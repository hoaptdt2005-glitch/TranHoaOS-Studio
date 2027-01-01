using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace TranHoaOSStudio
{
    internal sealed class GamingModeResult
    {
        public int KilledBgCount { get; set; }
        public double FreedRamMb { get; set; }
        public string ActiveGameName { get; set; }
    }

    /// <summary>
    /// Esports-grade Gaming Mode engine:
    /// - Stops LiteWall & TranslucentTB + headless background bloat (without closing open apps)
    /// - Measures exact RAM freed
    /// - Enables Do Not Disturb (suppresses Windows toast popups during gameplay)
    /// - Locks Ultimate Performance CPU plan
    /// - Auto-detects built-in + user-added custom games (.exe)
    /// </summary>
    internal static class GamingModeEngine
    {
        private const string NotifyKey = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";
        private const string ToastVal = "NOC_GLOBAL_SETTING_TOASTS_ENABLED";

        private static readonly string[] HeadlessBloatNames =
        {
            "msedge",
            "OneDrive",
            "Widgets",
            "WidgetService"
        };

        private static readonly string[] BuiltInGames =
        {
            "Client-Win64-Shipping",  // Wuthering Waves / UE games
            "Wuthering Waves",
            "VALORANT-Win64-Shipping",
            "League of Legends",
            "cs2",
            "dota2",
            "GenshinImpact",
            "StarRail",
            "ZenlessZoneZero",
            "TslGame",                // PUBG
            "r5apex",                 // Apex Legends
            "Cyberpunk2077",
            "GTA5",
            "eldenring",
            "NarakaBladepoint",
            "SwordOfJustice",         // Nghich Thuy Han
            "nsh",
            "Justice"
        };

        private static string AppDataDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TranHoaOSStudio"); }
        }

        private static string AutoConfigPath { get { return Path.Combine(AppDataDir, "autogaming.ini"); } }
        private static string CustomGamesPath { get { return Path.Combine(AppDataDir, "custom_games.ini"); } }

        public static bool IsAutoGamingEnabled()
        {
            if (!File.Exists(AutoConfigPath)) return false;
            return File.ReadAllText(AutoConfigPath, Encoding.UTF8).Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        public static void SetAutoGamingEnabled(bool enabled)
        {
            Directory.CreateDirectory(AppDataDir);
            File.WriteAllText(AutoConfigPath, enabled ? "true" : "false", new UTF8Encoding(false));
        }

        private static DateTime _customGamesStamp = DateTime.MinValue;
        private static List<string> _customGamesCache = new List<string>();

        public static List<string> LoadCustomGames()
        {
            if (!File.Exists(CustomGamesPath))
            {
                _customGamesCache = new List<string>();
                _customGamesStamp = DateTime.MinValue;
                return new List<string>();
            }
            DateTime stamp = File.GetLastWriteTimeUtc(CustomGamesPath);
            if (stamp == _customGamesStamp) return new List<string>(_customGamesCache);
            _customGamesStamp = stamp;
            _customGamesCache = ReadCustomGamesFromDisk();
            return new List<string>(_customGamesCache);
        }

        private static List<string> ReadCustomGamesFromDisk()
        {
            var list = new List<string>();
            foreach (string raw in File.ReadAllLines(CustomGamesPath, Encoding.UTF8))
            {
                string s = raw.Trim();
                if (s.Length > 0 && !list.Contains(s, StringComparer.OrdinalIgnoreCase))
                    list.Add(s);
            }
            return list;
        }

        public static string AddCustomGameFromExe(string exePath)
        {
            string procName = Path.GetFileNameWithoutExtension(exePath);
            if (string.IsNullOrWhiteSpace(procName)) return null;

            var list = LoadCustomGames();
            if (!list.Contains(procName, StringComparer.OrdinalIgnoreCase))
            {
                list.Add(procName);
                Directory.CreateDirectory(AppDataDir);
                File.WriteAllLines(CustomGamesPath, list.ToArray(), new UTF8Encoding(false));
            }
            return procName;
        }

        public static int GetTrackedGameCount()
        {
            return BuiltInGames.Length + LoadCustomGames().Count;
        }

        public static string DetectRunningGame()
        {
            // One process enumeration answers all ~18+ game names (was N separate enumerations per tick).
            int ignored;
            HashSet<string> running = ProcessProbe.SnapshotNames(out ignored);
            foreach (string procName in BuiltInGames)
                if (running.Contains(procName)) return procName;
            foreach (string procName in LoadCustomGames())
                if (running.Contains(procName)) return procName;
            return null;
        }

        public static GamingModeResult EnterGamingMode()
        {
            long freedBytes = MeasureProcessBytes("LiteWall") + MeasureProcessBytes("TranslucentTB");
            SystemService.SetGamingMode(true); // Stops LiteWall + TranslucentTB + Ultimate Performance
            SetDoNotDisturb(true);

            int killed = 0;
            foreach (string name in HeadlessBloatNames)
            {
                try
                {
                    var procs = Process.GetProcessesByName(name);
                    bool anyVisible = false;
                    foreach (var p in procs)
                    {
                        if (p.MainWindowHandle != IntPtr.Zero) { anyVisible = true; break; }
                    }
                    if (!anyVisible)
                    {
                        foreach (var p in procs)
                        {
                            try { freedBytes += p.WorkingSet64; p.Kill(); killed++; } catch { }
                        }
                    }
                }
                catch { }
            }

            return new GamingModeResult
            {
                KilledBgCount = killed,
                FreedRamMb = Math.Round(freedBytes / (1024.0 * 1024.0), 0),
                ActiveGameName = DetectRunningGame()
            };
        }

        public static void ExitGamingMode()
        {
            SetDoNotDisturb(false);
            SystemService.SetGamingMode(false);
        }

        private static long MeasureProcessBytes(string name)
        {
            return ProcessProbe.SumWorkingSet(name);
        }

        private static void SetDoNotDisturb(bool enableDnd)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(NotifyKey))
                {
                    if (key != null)
                        key.SetValue(ToastVal, enableDnd ? 0 : 1, RegistryValueKind.DWord);
                }
            }
            catch { }
        }
    }
}
