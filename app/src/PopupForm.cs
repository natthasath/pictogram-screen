using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace PictogramScreen
{
    // Small borderless window near the tray showing a page (web/flyout.html or web/toast.html).
    // Windows 11 rounds its corners and draws the border and shadow, like its own flyouts.
    // The page reports its height in CSS pixels; the window keeps a fixed CSS width.
    class PopupForm : Form
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromPoint(Point pt, uint flags);
        [DllImport("shcore.dll")]
        static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hwnd);

        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        const int DWMWCP_ROUND = 2;
        const int WS_EX_TOOLWINDOW = 0x80;
        const int WS_EX_NOACTIVATE = 0x08000000;
        const int EdgeGap = 12; // gap to the taskbar and the screen edge, in CSS pixels

        readonly string page;
        readonly int cssWidth;
        readonly bool activates;
        readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill };
        bool ready;
        Dictionary<string, object> pending;
        int cssHeight;
        Point anchor;
        bool showWhenSized;

        public event Action<Dictionary<string, object>> Message;
        public DateTime HiddenAt { get; private set; }

        // activates: the flyout takes focus and hides when it loses it; a notification never takes focus.
        public PopupForm(CoreWebView2Environment env, string page, int cssWidth, bool activates)
        {
            this.page = page;
            this.cssWidth = cssWidth;
            this.activates = activates;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None; // Place() sizes it in physical pixels
            TopMost = true;
            Text = Program.AppName;
            Controls.Add(web);
            ApplyTheme();
            // The page loads while hidden, so it can measure itself before the first show;
            // WebView2 waits for its own window handle, which a never-shown form does not create.
            CreateHandle();
            IntPtr forced = web.Handle;
            Init(env);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW; // not in Alt+Tab
                if (!activates) cp.ExStyle |= WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return !activates; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int round = DWMWCP_ROUND;
            DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        }

        static bool SystemUsesDarkTheme()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            {
                var v = key != null ? key.GetValue("AppsUseLightTheme") : null;
                return v is int && (int)v == 0;
            }
        }

        // Windows may have switched between light and dark since the last time; the page follows by itself.
        void ApplyTheme()
        {
            bool dark = SystemUsesDarkTheme();
            BackColor = dark ? Color.FromArgb(0x24, 0x24, 0x24) : Color.White; // --surface
            web.DefaultBackgroundColor = BackColor;
            if (!IsHandleCreated) return;
            int on = dark ? 1 : 0; // dark border to match
            DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int));
        }

        async void Init(CoreWebView2Environment env)
        {
            await web.EnsureCoreWebView2Async(env);
            if (IsDisposed) return;
            var core = web.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsPinchZoomEnabled = false;
            core.SetVirtualHostNameToFolderMapping(OverlayForm.Host, Program.WebDir, CoreWebView2HostResourceAccessKind.Deny);
            core.WebMessageReceived += OnMessage;
            core.Navigate("https://" + OverlayForm.Host + "/" + page);
        }

        void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            Dictionary<string, object> msg;
            try
            {
                var json = e.WebMessageAsJson;
                var parsed = new JavaScriptSerializer().DeserializeObject(json);
                msg = parsed as Dictionary<string, object> ?? new Dictionary<string, object> { { "type", parsed as string } };
            }
            catch { return; }

            var type = msg.ContainsKey("type") ? msg["type"] as string : null;
            if (type == "ready")
            {
                ready = true;
                if (pending != null) Send(pending);
            }
            else if (type == "size")
            {
                cssHeight = Convert.ToInt32(msg["height"]);
                if (showWhenSized || Visible) Place();
            }
            else if (Message != null)
            {
                Message(msg);
            }
        }

        // The latest state is kept and sent again if the page is not loaded yet.
        public void Send(Dictionary<string, object> msg)
        {
            pending = msg;
            if (ready) web.CoreWebView2.PostWebMessageAsJson(new JavaScriptSerializer().Serialize(msg));
        }

        // Shows the window by the tray, on the monitor that contains anchor (in screen pixels).
        public void ShowNear(Point anchor)
        {
            this.anchor = anchor;
            ApplyTheme();
            if (cssHeight == 0)
            {
                showWhenSized = true; // shown once the page has measured itself
                return;
            }
            Place();
        }

        void Place()
        {
            var area = Screen.FromPoint(anchor).WorkingArea;
            var bounds = Screen.FromPoint(anchor).Bounds;
            double scale = ScaleAt(anchor);
            int m = (int)Math.Round(EdgeGap * scale);
            int w = (int)Math.Round(cssWidth * scale);
            int h = Math.Min((int)Math.Round(cssHeight * scale), area.Height - 2 * m);

            // Next to the taskbar, wherever it is docked; centered on the click and kept on screen.
            int x = Math.Max(area.Left + m, Math.Min(anchor.X - w / 2, area.Right - w - m));
            int y = Math.Max(area.Top + m, Math.Min(anchor.Y - h / 2, area.Bottom - h - m));
            if (area.Bottom < bounds.Bottom) y = area.Bottom - h - m;
            else if (area.Top > bounds.Top) y = area.Top + m;
            else if (area.Right < bounds.Right) x = area.Right - w - m;
            else if (area.Left > bounds.Left) x = area.Left + m;
            else y = area.Bottom - h - m; // auto-hidden taskbar: assume it is at the bottom
            var target = new Rectangle(x, y, w, h);
            Bounds = target;
            if (Bounds != target) Bounds = target; // moving to a monitor with another DPI can resize it

            if (!showWhenSized && Visible) return;
            showWhenSized = false;
            Show();
            if (activates)
            {
                Activate();
                SetForegroundWindow(Handle);
                web.Focus();
            }
            if (ready) web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"opened\"}");
        }

        static double ScaleAt(Point p)
        {
            try
            {
                uint dx, dy;
                if (GetDpiForMonitor(MonitorFromPoint(p, 2), 0, out dx, out dy) == 0) return dx / 96.0;
            }
            catch (DllNotFoundException) { }
            return 1;
        }

        public void HidePopup()
        {
            showWhenSized = false;
            if (!Visible) return;
            Hide();
            HiddenAt = DateTime.Now;
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (activates) HidePopup(); // like the Windows flyouts, clicking elsewhere closes it
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Alt+F4 only hides it; TrayApp disposes it on exit.
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HidePopup();
            }
            base.OnFormClosing(e);
        }
    }
}
