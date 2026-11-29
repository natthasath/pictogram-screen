using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace PictogramScreen
{
    // Borderless, topmost window covering one monitor, showing web/overlay.html.
    class OverlayForm : Form
    {
        public const string Host = "pictogram.local";

        readonly WebView2 web;
        bool ready;
        string pending;

        public bool AllowClose;
        public event EventHandler Dismissed;

        public OverlayForm(CoreWebView2Environment env, Rectangle bounds)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            TopMost = true;
            ShowInTaskbar = false;
            Text = Program.AppName;

            web = new WebView2 { Dock = DockStyle.Fill };
            Controls.Add(web);
            Init(env);
        }

        async void Init(CoreWebView2Environment env)
        {
            await web.EnsureCoreWebView2Async(env);
            var core = web.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsPinchZoomEnabled = false;
            core.SetVirtualHostNameToFolderMapping(Host, Program.WebDir, CoreWebView2HostResourceAccessKind.Deny);
            core.WebMessageReceived += OnMessage;
            core.Navigate("https://" + Host + "/overlay.html");
        }

        void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string msg;
            try { msg = e.TryGetWebMessageAsString(); } catch { return; }
            if (msg == "ready")
            {
                ready = true;
                if (pending != null) web.CoreWebView2.PostWebMessageAsJson(pending);
            }
            else if (msg == "dismiss" && Dismissed != null)
            {
                Dismissed(this, EventArgs.Empty);
            }
        }

        public void ShowScreen(string payloadJson, Color background)
        {
            pending = payloadJson;
            BackColor = background;
            web.DefaultBackgroundColor = background;
            if (ready) web.CoreWebView2.PostWebMessageAsJson(payloadJson);
            if (!Visible) Show();
        }

        public void FocusPage(bool activate)
        {
            if (activate) Activate();
            web.Focus();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Alt+F4 counts as dismissing the lock screen, not closing the window.
            if (!AllowClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                if (Dismissed != null) Dismissed(this, EventArgs.Empty);
            }
            base.OnFormClosing(e);
        }
    }
}
