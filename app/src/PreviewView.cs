using System;
using System.Drawing;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace PictogramScreen
{
    // Small live copy of the lock screen (web/overlay.html), shown in Settings.
    class PreviewView : WebView2
    {
        bool ready;
        string pending;

        public PreviewView()
        {
            TabStop = false;
        }

        public async void Init(Task<CoreWebView2Environment> envTask)
        {
            try
            {
                await EnsureCoreWebView2Async(await envTask);
            }
            catch
            {
                Visible = false; // no WebView2 runtime: Settings still works without a preview
                return;
            }
            if (IsDisposed) return;
            var core = CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsPinchZoomEnabled = false;
            core.SetVirtualHostNameToFolderMapping(OverlayForm.Host, Program.WebDir, CoreWebView2HostResourceAccessKind.Deny);
            // The page also posts 'dismiss' on input; a preview ignores it.
            core.WebMessageReceived += (s, e) =>
            {
                string msg;
                try { msg = e.TryGetWebMessageAsString(); } catch { return; }
                if (msg != "ready") return;
                ready = true;
                if (pending != null) core.PostWebMessageAsJson(pending);
            };
            core.Navigate("https://" + OverlayForm.Host + "/overlay.html");
        }

        public void ShowScreen(string payloadJson, Color background)
        {
            pending = payloadJson;
            DefaultBackgroundColor = background;
            if (ready) CoreWebView2.PostWebMessageAsJson(payloadJson);
        }
    }
}
