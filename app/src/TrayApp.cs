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
        PopupForm flyout, toast;
        bool fallbackMenu;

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
            tray.MouseUp += OnTrayClick;

            hotkeys = new Hotkeys();
            hotkeys.Pressed += OnHotkey;

            var failed = RegisterHotkeys();
            if (failed.Count > 0) WarnHotkeys(failed);
            else Notify("info", "ทำงานอยู่เบื้องหลัง · Running in the background",
                "กด " + settings.HotkeyFor(screens[0]) + " เพื่อแสดง \"" + screens[0].Th + "\" หรือคลิกไอคอนในถาดระบบ\n" +
                "Press it to show \"" + screens[0].En + "\", or click the tray icon.", false);
            EnsureFlyout(false);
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
                RefreshFlyout();
            }
            return messages;
        }

        void WarnHotkeys(List<string> messages)
        {
            Notify("warning", "คีย์ลัดบางตัวถูกโปรแกรมอื่นใช้อยู่ · Some hotkeys are taken", string.Join("\n", messages), true);
        }

        void OnHotkey(string id)
        {
            var s = screens.FirstOrDefault(x => x.Id == id);
            if (s != null) ShowScreen(s);
        }

        // Tray flyout and notifications

        // Either button opens the flyout, like the Windows tray icons.
        void OnTrayClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left && e.Button != MouseButtons.Right) return;
            if (settingsOpen || fallbackMenu) return;
            // Clicking the icon while the flyout is open hides it first (it lost focus); leave it closed.
            if (flyout != null && (flyout.Visible || (DateTime.Now - flyout.HiddenAt).TotalMilliseconds < 400))
            {
                flyout.HidePopup();
                return;
            }
            ShowFlyout(Cursor.Position);
        }

        async void ShowFlyout(Point anchor)
        {
            if (!await EnsureFlyout(true)) return;
            if (settingsOpen || activeId != null) return;
            flyout.Send(FlyoutState());
            flyout.ShowNear(anchor);
        }

        // Also called at startup, so the page is loaded before the first click.
        async Task<bool> EnsureFlyout(bool reportErrors)
        {
            try
            {
                var env = await Env();
                if (flyout == null)
                {
                    flyout = new PopupForm(env, "flyout.html", 400, true);
                    flyout.Message += OnFlyoutMessage;
                    flyout.Send(FlyoutState());
                }
                return true;
            }
            catch (Exception ex)
            {
                if (reportErrors) WebViewMissing(ex);
                else envTask = null;
                return false;
            }
        }

        // Nothing else works without WebView2 either; this menu still lets the user quit.
        void WebViewMissing(Exception ex)
        {
            envTask = null;
            if (!fallbackMenu)
            {
                fallbackMenu = true;
                var menu = new ContextMenuStrip();
                menu.Items.Add("ออก · Exit", null, delegate { ExitThread(); });
                tray.ContextMenuStrip = menu;
            }
            MessageBox.Show("ไม่พบ Microsoft Edge WebView2 Runtime\nWebView2 Runtime is required: https://go.microsoft.com/fwlink/p/?LinkId=2124703\n\n" + ex.Message,
                Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        // Message for web/flyout.js.
        Dictionary<string, object> FlyoutState()
        {
            var screenState = new Dictionary<string, object>();
            foreach (var s in screens)
            {
                screenState[s.Id] = new Dictionary<string, object>
                {
                    { "hotkey", settings.HotkeyFor(s) },
                    { "accent", settings.AccentOverrideFor(s) },
                };
            }
            return new Dictionary<string, object>
            {
                { "type", "state" },
                { "name", settings.Name },
                { "role", settings.Role },
                { "design", settings.DotMatrix ? "dotmatrix" : "pictogram" },
                { "theme", settings.Theme == "light" ? "light" : "dark" },
                { "lockOnDismiss", settings.LockOnDismiss },
                { "startWithWindows", AppSettings.StartWithWindows },
                { "screens", screenState },
            };
        }

        void RefreshFlyout()
        {
            if (flyout != null) flyout.Send(FlyoutState());
        }

        void OnFlyoutMessage(Dictionary<string, object> msg)
        {
            switch ((string)msg["type"])
            {
                case "show":
                    flyout.HidePopup();
                    var s = screens.FirstOrDefault(x => x.Id == (string)msg["id"]);
                    if (s != null) ShowScreen(s);
                    break;
                case "set":
                    SetFromFlyout((string)msg["key"], msg["value"]);
                    break;
                case "settings":
                    flyout.HidePopup();
                    // Later, so the page's message handler returns before the dialog runs.
                    flyout.BeginInvoke(new Action(OpenSettings));
                    break;
                case "exit":
                    ExitThread();
                    break;
                case "close":
                    flyout.HidePopup();
                    break;
            }
        }

        void SetFromFlyout(string key, object value)
        {
            switch (key)
            {
                case "design": settings.Design = (string)value == "dotmatrix" ? "dotmatrix" : "pictogram"; break;
                case "theme": settings.Theme = (string)value == "light" ? "light" : "dark"; break;
                case "lockOnDismiss": settings.LockOnDismiss = (bool)value; break;
                case "startWithWindows":
                    try
                    {
                        AppSettings.StartWithWindows = (bool)value;
                    }
                    catch (Exception ex)
                    {
                        Notify("warning", "เปลี่ยนการเริ่มพร้อม Windows ไม่ได้ · Could not change Start with Windows", ex.Message, false);
                    }
                    RefreshFlyout();
                    return;
                default: return;
            }
            settings.Save();
        }

        // A notification above the tray in the app's own style, in place of a Windows balloon tip.
        // openSettings adds a button that opens Settings.
        async void Notify(string kind, string title, string body, bool openSettings)
        {
            var msg = new Dictionary<string, object>
            {
                { "type", "toast" },
                { "kind", kind },
                { "title", title },
                { "body", body },
                { "action", openSettings ? "เปิดตั้งค่า · Open Settings" : null },
                { "duration", kind == "warning" ? 12000 : 6000 },
            };
            try
            {
                var env = await Env();
                if (toast == null)
                {
                    toast = new PopupForm(env, "toast.html", 380, false);
                    toast.Message += OnToastMessage;
                }
            }
            catch
            {
                envTask = null;
                tray.ShowBalloonTip(kind == "warning" ? 10000 : 4000, title, body, kind == "warning" ? ToolTipIcon.Warning : ToolTipIcon.Info);
                return;
            }
            toast.Send(msg);
            var area = Screen.PrimaryScreen.WorkingArea;
            toast.ShowNear(new Point(area.Right - 1, area.Bottom - 1));
        }

        void OnToastMessage(Dictionary<string, object> msg)
        {
            var type = (string)msg["type"];
            if (type == "close") toast.HidePopup();
            else if (type == "action")
            {
                toast.HidePopup();
                toast.BeginInvoke(new Action(OpenSettings));
            }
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
                RefreshFlyout();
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
            if (flyout != null) flyout.Dispose();
            if (toast != null) toast.Dispose();
            hotkeys.Dispose();
            tray.Visible = false;
            tray.Dispose();
            base.ExitThreadCore();
        }
    }
}
