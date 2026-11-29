using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace PictogramScreen
{
    public class ScreenPref
    {
        // null = use the default; "" for Hotkey = no hotkey.
        public string Hotkey { get; set; }
        public string Note { get; set; }
        public string Accent { get; set; }
    }

    // Saved as %APPDATA%\PictogramScreen\settings.json
    public class AppSettings
    {
        public string Name { get; set; }
        public string Role { get; set; }
        public string Theme { get; set; }
        public string Design { get; set; } // "pictogram" or "dotmatrix"
        public bool LockOnDismiss { get; set; }
        public Dictionary<string, ScreenPref> Screens { get; set; }

        public AppSettings()
        {
            Name = "[ชื่อ-นามสกุล]";
            Role = "[ตำแหน่ง · หน่วยงาน]";
            Theme = "dark";
            Design = "pictogram";
            LockOnDismiss = true;
            Screens = new Dictionary<string, ScreenPref>();
        }

        static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PictogramScreen", "settings.json");

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var s = new JavaScriptSerializer().Deserialize<AppSettings>(File.ReadAllText(FilePath));
                    if (s.Screens == null) s.Screens = new Dictionary<string, ScreenPref>();
                    return s;
                }
            }
            catch { }
            return new AppSettings();
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(FilePath, new JavaScriptSerializer().Serialize(this));
        }

        ScreenPref Pref(ScreenDef s)
        {
            ScreenPref p;
            return Screens.TryGetValue(s.Id, out p) ? p : null;
        }

        public string HotkeyFor(ScreenDef s)
        {
            var p = Pref(s);
            return p != null && p.Hotkey != null ? p.Hotkey : s.DefaultHotkey;
        }

        public string NoteFor(ScreenDef s)
        {
            var p = Pref(s);
            return p != null && p.Note != null ? p.Note : s.Note;
        }

        public string AccentFor(ScreenDef s)
        {
            var p = Pref(s);
            return p != null && p.Accent != null ? p.Accent : s.Accent;
        }

        // null = no override; the page then uses the design's default accent.
        public string AccentOverrideFor(ScreenDef s)
        {
            var p = Pref(s);
            return p != null ? p.Accent : null;
        }

        public bool DotMatrix { get { return Design == "dotmatrix"; } }

        // Start with Windows (per-user Run key)

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunValue = "PictogramScreen";

        public static bool StartWithWindows
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    return key != null && key.GetValue(RunValue) != null;
                }
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue(RunValue, "\"" + System.Windows.Forms.Application.ExecutablePath + "\"");
                    else key.DeleteValue(RunValue, false);
                }
            }
        }
    }
}
