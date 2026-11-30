using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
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

        public bool Ready { get { return ready; } }

        // Renders the current screen at width x height pixels and returns it as PNG bytes.
        // The page lays itself out for that size for a moment, then goes back to the preview size.
        public async Task<byte[]> CaptureAsync(int width, int height)
        {
            var core = CoreWebView2;
            await core.CallDevToolsProtocolMethodAsync("Emulation.setDeviceMetricsOverride",
                "{\"width\":" + width + ",\"height\":" + height + ",\"deviceScaleFactor\":1,\"mobile\":false}");
            string json = null;
            Exception error = null;
            try
            {
                await core.ExecuteScriptAsync("fit()");
                json = await core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot", "{\"format\":\"png\"}");
            }
            catch (Exception ex)
            {
                error = ex; // C# 5 cannot await in finally, so restore the size first and rethrow below
            }
            await core.CallDevToolsProtocolMethodAsync("Emulation.clearDeviceMetricsOverride", "{}");
            await core.ExecuteScriptAsync("fit()");
            if (error != null) throw error;
            var result = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, string>>(json);
            return Convert.FromBase64String(result["data"]);
        }
    }
}
