using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace PictogramScreen
{
    // Hosts web/settings.html; the page does the UI, this class loads and saves AppSettings.
    class SettingsForm : Form
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hWnd);
        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

        readonly List<ScreenDef> screens;
        readonly AppSettings current;
        readonly HashSet<string> unavailable;
        readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill };
        readonly bool dark = SystemUsesDarkTheme();

        public AppSettings Result { get; private set; }

        public SettingsForm(List<ScreenDef> screens, AppSettings current, HashSet<string> unavailable, Task<CoreWebView2Environment> env)
        {
            this.screens = screens;
            this.current = current;
            this.unavailable = new HashSet<string>(unavailable);
            Text = "ตั้งค่า · Settings — " + Program.AppName;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1240, 820);
            MinimumSize = new Size(900, 600);

            // Same color as the page background, so nothing flashes white while it loads.
            BackColor = dark ? Color.FromArgb(0x19, 0x19, 0x19) : Color.FromArgb(0xFA, 0xFA, 0xFA);
            web.DefaultBackgroundColor = BackColor;
            Controls.Add(web);
            Init(env);
        }

        static bool SystemUsesDarkTheme()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            {
                var v = key != null ? key.GetValue("AppsUseLightTheme") : null;
                return v is int && (int)v == 0;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = dark ? 1 : 0; // dark title bar to match the page
            DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int));
        }

        // Opened from the tray, so Windows may keep it behind the active app. Raise it once,
        // then let it stack like any other window.
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            TopMost = true;
            TopMost = false;
            Activate();
            SetForegroundWindow(Handle);
        }

        async void Init(Task<CoreWebView2Environment> envTask)
        {
            try
            {
                await web.EnsureCoreWebView2Async(await envTask);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "ไม่พบ Microsoft Edge WebView2 Runtime\nWebView2 Runtime is required: https://go.microsoft.com/fwlink/p/?LinkId=2124703\n\n" + ex.Message,
                    Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
                return;
            }
            if (IsDisposed) return;
            var core = web.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false; // key combinations go to the hotkey recorder
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsPinchZoomEnabled = false;
            core.SetVirtualHostNameToFolderMapping(OverlayForm.Host, Program.WebDir, CoreWebView2HostResourceAccessKind.Deny);
            core.WebMessageReceived += OnMessage;
            core.Navigate("https://" + OverlayForm.Host + "/settings.html");
        }

        void Post(Dictionary<string, object> msg)
        {
            web.CoreWebView2.PostWebMessageAsJson(new JavaScriptSerializer().Serialize(msg));
        }

        void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            Dictionary<string, object> msg;
            try { msg = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(e.WebMessageAsJson); }
            catch { return; }
            if (msg == null || !msg.ContainsKey("type")) return;

            switch ((string)msg["type"])
            {
                case "ready": Post(InitMessage()); break;
                case "probe": Probe(msg); break;
                case "saveImage": SaveImage(msg); break;
                case "save": Save((Dictionary<string, object>)msg["settings"]); break;
                case "cancel": DialogResult = DialogResult.Cancel; Close(); break;
            }
        }

        Dictionary<string, object> InitMessage()
        {
            var screenState = new Dictionary<string, object>();
            foreach (var s in screens)
            {
                screenState[s.Id] = new Dictionary<string, object>
                {
                    { "hotkey", current.HotkeyFor(s) },
                    { "note", current.NoteFor(s) },
                    { "accent", current.AccentOverrideFor(s) },
                };
            }
            var defaults = new AppSettings();
            return new Dictionary<string, object>
            {
                { "type", "init" },
                { "defaults", new Dictionary<string, object> { { "name", defaults.Name }, { "role", defaults.Role } } },
                { "unavailable", unavailable.ToList() },
                { "settings", new Dictionary<string, object>
                    {
                        { "name", current.Name },
                        { "role", current.Role },
                        { "theme", current.Theme == "light" ? "light" : "dark" },
                        { "design", current.DotMatrix ? "dotmatrix" : "pictogram" },
                        { "lockOnDismiss", current.LockOnDismiss },
                        { "startWithWindows", AppSettings.StartWithWindows },
                        { "screens", screenState },
                    }
                },
            };
        }

        // Turns a key press from the page into "Ctrl+Alt+Shift+M" and checks it now,
        // so a combination taken by another program shows red before saving.
        void Probe(Dictionary<string, object> msg)
        {
            var keys = (Keys)Convert.ToInt32(msg["keyCode"]);
            if ((bool)msg["ctrl"]) keys |= Keys.Control;
            if ((bool)msg["alt"]) keys |= Keys.Alt;
            if ((bool)msg["shift"]) keys |= Keys.Shift;

            string text = null;
            bool taken = false;
            if (Hotkeys.IsValid(keys))
            {
                text = Hotkeys.Format(keys);
                using (var probe = new Hotkeys())
                {
                    taken = !probe.Register(text, "probe");
                }
                if (taken) unavailable.Add(text);
                else unavailable.Remove(text);
            }
            Post(new Dictionary<string, object> { { "type", "hotkey" }, { "id", msg["id"] }, { "text", text }, { "taken", taken } });
        }

        async void SaveImage(Dictionary<string, object> msg)
        {
            int width = Convert.ToInt32(msg["width"]), height = Convert.ToInt32(msg["height"]);
            string path;
            using (var dlg = new SaveFileDialog { Filter = "PNG (*.png)|*.png", FileName = (string)msg["fileName"] })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                path = dlg.FileName;
            }
            var core = web.CoreWebView2;
            string json = null;
            Exception error = null;
            try
            {
                // The page sizes the preview to the image's aspect ratio and returns its rectangle;
                // the clip's scale makes Chromium render it at full resolution.
                var clip = await core.ExecuteScriptAsync("beginCapture(" + width + "," + height + ")");
                json = await core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot",
                    "{\"format\":\"png\",\"captureBeyondViewport\":false,\"clip\":" + clip + "}");
            }
            catch (Exception ex)
            {
                error = ex; // C# 5 cannot await in finally, so the preview is restored first and the error reported below
            }
            await core.ExecuteScriptAsync("endCapture()");
            try
            {
                if (error != null) throw error;
                var result = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, string>>(json);
                File.WriteAllBytes(path, Convert.FromBase64String(result["data"]));
                Post(new Dictionary<string, object> { { "type", "imageSaved" }, { "path", path } });
            }
            catch (Exception ex)
            {
                Post(new Dictionary<string, object> { { "type", "error" }, { "message", "บันทึกรูปไม่สำเร็จ · Could not save the image: " + ex.Message } });
            }
        }

        void Save(Dictionary<string, object> s)
        {
            var result = new AppSettings
            {
                Name = ((string)s["name"] ?? "").Trim(),
                Role = ((string)s["role"] ?? "").Trim(),
                Theme = (string)s["theme"] == "light" ? "light" : "dark",
                Design = (string)s["design"] == "dotmatrix" ? "dotmatrix" : "pictogram",
                LockOnDismiss = (bool)s["lockOnDismiss"],
            };

            var screenState = (Dictionary<string, object>)s["screens"];
            var used = new Dictionary<string, string>();
            foreach (var def in screens)
            {
                var p = (Dictionary<string, object>)screenState[def.Id];
                var hk = (string)p["hotkey"] ?? "";
                if (hk.Length > 0)
                {
                    string other;
                    if (used.TryGetValue(hk, out other))
                    {
                        Post(new Dictionary<string, object> { { "type", "error" }, { "message", "คีย์ลัด " + hk + " ซ้ำกัน · Duplicate hotkey: " + other + ", " + def.Label } });
                        return;
                    }
                    used[hk] = def.Label;
                }
                var note = (string)p["note"] ?? "";
                var pref = new ScreenPref
                {
                    Hotkey = hk == def.DefaultHotkey ? null : hk,
                    Note = note == def.Note ? null : note,
                    Accent = (string)p["accent"],
                };
                if (pref.Hotkey != null || pref.Note != null || pref.Accent != null) result.Screens[def.Id] = pref;
            }

            try
            {
                AppSettings.StartWithWindows = (bool)s["startWithWindows"];
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            Result = result;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
