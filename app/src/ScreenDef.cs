using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace PictogramScreen
{
    // One lock screen, read from web/screens.js so the page and the tray share one list.
    public class ScreenDef
    {
        public string Id;
        public string Key;
        public string Th;
        public string En;
        public string Note;
        public string Accent;

        public string Label { get { return Th + " · " + En; } }
        public string DefaultHotkey { get { return "Ctrl+Alt+Shift+" + Key; } }

        static readonly Regex Entry = new Regex(
            "id: \"(.*?)\",\\s*key: \"(.*?)\",\\s*th: \"(.*?)\",\\s*en: \"(.*?)\",\\s*note: \"(.*?)\",\\s*accent: \"(.*?)\"");

        public static List<ScreenDef> Load(string screensJs)
        {
            var list = new List<ScreenDef>();
            foreach (Match m in Entry.Matches(File.ReadAllText(screensJs)))
            {
                list.Add(new ScreenDef
                {
                    Id = m.Groups[1].Value,
                    Key = m.Groups[2].Value,
                    Th = m.Groups[3].Value,
                    En = m.Groups[4].Value,
                    Note = m.Groups[5].Value,
                    Accent = m.Groups[6].Value,
                });
            }
            return list;
        }
    }
}
