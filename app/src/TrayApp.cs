using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace PictogramScreen
{
    // Background process: tray icon + global hotkeys; shows the lock screen on every monitor.
    class TrayApp : ApplicationContext
    {
        [DllImport("user32.dll")]
        static extern bool LockWorkStation();

        static readonly Color DarkBg = Color.FromArgb(0x0F, 0x14, 0x19);
        static readonly Color LightBg = Color.FromArgb(0xF6, 0xF7, 0xF8);
        static readonly Color DotDarkBg = Color.FromArgb(0x00, 0x00, 0x00);
        static readonly Color DotLightBg = Color.FromArgb(0xF2, 0xF2, 0xF2);

        readonly List<ScreenDef> screens;
        AppSettings settings;
        readonly NotifyIcon tray;
        readonly Hotkeys hotkeys;
        readonly List<OverlayForm> overlays = new List<OverlayForm>();
        Task<CoreWebView2Environment> envTask;
        string activeId;
        bool settingsOpen;

        public TrayApp()
        {
            CoreWebView2Environment.SetLoaderDllFolderPath(Program.BinDir);
            screens = ScreenDef.Load(Path.Combine(Program.WebDir, "screens.js"));
            settings = AppSettings.Load();

            tray = new NotifyIcon
            {
                Icon = LoadIcon(),
                Text = Program.AppName,
                Visible = true,
            };
            tray.DoubleClick += delegate { OpenSettings(); };

            hotkeys = new Hotkeys();
            hotkeys.Pressed += OnHotkey;

            BuildMenu();
            var failed = RegisterHotkeys();
            if (failed.Count > 0) WarnHotkeys(failed);
            else tray.ShowBalloonTip(4000, Program.AppName,
                "ทำงานอยู่เบื้องหลัง กด Ctrl+Alt+Shift+M เพื่อแสดง \"ติดประชุม\"\nRunning in the background.", ToolTipIcon.Info);
        }

        static Icon LoadIcon()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
            {
                return new Icon(s, SystemInformation.SmallIconSize);
            }
        }

        // Hotkeys

        // Hotkeys that could not be registered, shown in red in Settings.
        readonly HashSet<string> unavailable = new HashSet<string>();

        // Tried in order when a default hotkey is already taken by another program.
        static IEnumerable<string> FallbackHotkeys()
        {
            foreach (var d in "1234567890") yield return "Ctrl+Alt+Shift+" + d;
            for (int f = 1; f <= 12; f++) yield return "Ctrl+Alt+Shift+F" + f;
        }

        // Returns one line per problem: a default moved to a free key, or a hotkey left unregistered.
        List<string> RegisterHotkeys()
        {
            hotkeys.UnregisterAll();
            unavailable.Clear();
            var messages = new List<string>();
            var used = new HashSet<string>(screens.Select(x => settings.HotkeyFor(x)));
            bool changed = false;

            foreach (var s in screens)
            {
                var hk = settings.HotkeyFor(s);
                if (hk.Length == 0 || hotkeys.Register(hk, s.Id)) continue;
                unavailable.Add(hk);

                // Only defaults move automatically; a hotkey the user picked is left for them to change.
                if (hk != s.DefaultHotkey)
                {
                    messages.Add(hk + " ใช้ไม่ได้ · unavailable — " + s.Label);
                    continue;
                }
                var alt = FallbackHotkeys().FirstOrDefault(c => !used.Contains(c) && hotkeys.Register(c, s.Id));
                if (alt == null)
                {
                    messages.Add(hk + " ใช้ไม่ได้ · unavailable — " + s.Label);
                    continue;
                }
                used.Add(alt);
                ScreenPref pref;
                if (!settings.Screens.TryGetValue(s.Id, out pref)) settings.Screens[s.Id] = pref = new ScreenPref();
                pref.Hotkey = alt;
                changed = true;
                messages.Add(s.Label + ": " + hk + " → " + alt);
            }

            if (changed)
            {
                settings.Save();
                BuildMenu();
            }
            return messages;
        }

        void WarnHotkeys(List<string> messages)
        {
            tray.ShowBalloonTip(10000, "คีย์ลัดบางตัวถูกโปรแกรมอื่นใช้อยู่ · Some hotkeys are taken",
                string.Join("\n", messages) + "\nเปลี่ยนได้ในตั้งค่า · Change them in Settings", ToolTipIcon.Warning);
        }

        void OnHotkey(string id)
        {
            var s = screens.FirstOrDefault(x => x.Id == id);
            if (s != null) ShowScreen(s);
        }

        // Tray menu

        void BuildMenu()
        {
            var old = tray.ContextMenuStrip;
            var menu = new ContextMenuStrip { Font = new Font("Leelawadee UI", 9.5f) };

            var title = new ToolStripMenuItem(Program.AppName) { Enabled = false };
            menu.Items.Add(title);
            menu.Items.Add(new ToolStripSeparator());

            foreach (var s in screens)
            {
                var screen = s;
                var item = new ToolStripMenuItem(s.Label);
                item.ShortcutKeyDisplayString = settings.HotkeyFor(s);
                item.Click += delegate { ShowScreen(screen); };
                menu.Items.Add(item);
            }

            menu.Items.Add(new ToolStripSeparator());
            var designItem = new ToolStripMenuItem("ดีไซน์ · Design");
            foreach (var d in new[] { new[] { "pictogram", "Pictogram" }, new[] { "dotmatrix", "Dot Matrix" } })
            {
                var id = d[0];
                var option = new ToolStripMenuItem(d[1]) { Checked = (settings.DotMatrix ? "dotmatrix" : "pictogram") == id };
                option.Click += delegate
                {
                    settings.Design = id;
                    settings.Save();
                    BuildMenu();
                };
                designItem.DropDownItems.Add(option);
            }
            menu.Items.Add(designItem);

            var settingsItem = new ToolStripMenuItem("ตั้งค่า… · Settings…");
            settingsItem.Font = new Font(menu.Font, FontStyle.Bold);
            settingsItem.Click += delegate { OpenSettings(); };
            menu.Items.Add(settingsItem);

            var lockItem = new ToolStripMenuItem("ล็อก Windows เมื่อปิดหน้าจอพัก · Lock Windows on dismiss")
            {
                Checked = settings.LockOnDismiss,
            };
            lockItem.Click += delegate
            {
                settings.LockOnDismiss = !settings.LockOnDismiss;
                lockItem.Checked = settings.LockOnDismiss;
                settings.Save();
            };
            menu.Items.Add(lockItem);

            var startItem = new ToolStripMenuItem("เริ่มพร้อม Windows · Start with Windows")
            {
                Checked = AppSettings.StartWithWindows,
            };
            startItem.Click += delegate
            {
                AppSettings.StartWithWindows = !startItem.Checked;
                startItem.Checked = AppSettings.StartWithWindows;
            };
            menu.Items.Add(startItem);

            menu.Items.Add(new ToolStripSeparator());
            var exitItem = new ToolStripMenuItem("ออก · Exit");
            exitItem.Click += delegate { ExitThread(); };
            menu.Items.Add(exitItem);

            tray.ContextMenuStrip = menu;
            if (old != null) old.Dispose();
        }

        void OpenSettings()
        {
            if (settingsOpen) return;
            settingsOpen = true;
            DismissAll(false);
            hotkeys.UnregisterAll(); // so the dialog can capture the key combinations
            try
            {
                using (var dlg = new SettingsForm(screens, settings, unavailable, Env()))
                {
                    dlg.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        settings = dlg.Result;
                        settings.Save();
                    }
                }
            }
            finally
            {
                settingsOpen = false;
                BuildMenu();
                var failed = RegisterHotkeys();
                if (failed.Count > 0) WarnHotkeys(failed);
            }
        }

        // Lock screen overlays

        // Created once and shared by the overlays and the preview in Settings.
        Task<CoreWebView2Environment> Env()
        {
            if (envTask == null)
            {
                var profile = Path.Combine(Program.LocalDir, "WebView2");
                envTask = CoreWebView2Environment.CreateAsync(null, profile);
            }
            return envTask;
        }

        // Message for web/overlay.js. A null accent means the design's default.
        public static string Payload(string id, string name, string role, bool light, bool dotMatrix, string note, string accent)
        {
            return new JavaScriptSerializer().Serialize(new Dictionary<string, object>
            {
                { "type", "show" },
                { "id", id },
                { "name", name },
                { "role", role },
                { "theme", light ? "light" : "dark" },
                { "design", dotMatrix ? "dotmatrix" : "pictogram" },
                { "note", note },
                { "accent", accent },
            });
        }

        public static Color Background(bool light, bool dotMatrix)
        {
            return dotMatrix ? (light ? DotLightBg : DotDarkBg) : (light ? LightBg : DarkBg);
        }

        async void ShowScreen(ScreenDef s)
        {
            if (settingsOpen) return;
            activeId = s.Id;

            CoreWebView2Environment env;
            try
            {
                env = await Env();
            }
            catch (Exception ex)
            {
                envTask = null;
                activeId = null;
                MessageBox.Show("ไม่พบ Microsoft Edge WebView2 Runtime\nWebView2 Runtime is required: https://go.microsoft.com/fwlink/p/?LinkId=2124703\n\n" + ex.Message,
                    Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (activeId != s.Id) return; // another hotkey or a dismiss arrived meanwhile

            EnsureOverlays(env);
            var light = settings.Theme == "light";
            var payload = Payload(s.Id, settings.Name, settings.Role, light, settings.DotMatrix, settings.NoteFor(s), settings.AccentOverrideFor(s));
            var bg = Background(light, settings.DotMatrix);
            foreach (var o in overlays) o.ShowScreen(payload, bg);

            var primary = overlays.FirstOrDefault(o => o.Bounds == Screen.PrimaryScreen.Bounds) ?? overlays[0];
            primary.FocusPage(true);
        }

        void EnsureOverlays(CoreWebView2Environment env)
        {
            var bounds = Screen.AllScreens.Select(x => x.Bounds).ToList();
            if (overlays.Count == bounds.Count && overlays.Select(o => o.Bounds).SequenceEqual(bounds)) return;

            CloseOverlays();
            foreach (var b in bounds)
            {
                var o = new OverlayForm(env, b);
                o.Dismissed += delegate { DismissAll(settings.LockOnDismiss); };
                overlays.Add(o);
            }
        }

        void DismissAll(bool lockWindows)
        {
            if (activeId == null) return;
            activeId = null;
            foreach (var o in overlays) o.Hide();
            if (lockWindows) LockWorkStation();
        }

        void CloseOverlays()
        {
            foreach (var o in overlays)
            {
                o.AllowClose = true;
                o.Close();
                o.Dispose();
            }
            overlays.Clear();
        }

        protected override void ExitThreadCore()
        {
            CloseOverlays();
            hotkeys.Dispose();
            tray.Visible = false;
            tray.Dispose();
            base.ExitThreadCore();
        }
    }
}
