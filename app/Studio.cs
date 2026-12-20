using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text.Json;

namespace MaDictee;

internal sealed class Studio : Form
{
    private const string Host = "alpes.example";
    private const string Page = "https://" + Host + "/index.html";
    internal readonly WebView2 View = new() { Dock = DockStyle.Fill };
    internal readonly FloatingPanel Panel = new();
    private readonly string profile;
    private bool ready, closing, approved, attached;

    internal Studio(string profile)
    {
        this.profile = profile;
        Text = "Ma Dictée · Alpes · Audio simulé";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(540, 630);
        var work = Screen.PrimaryScreen!.WorkingArea;
        ClientSize = new Size(Math.Min(1300, work.Width - 48), Math.Min(860, work.Height - 84));
        Controls.Add(View);
        Panel.FormClosing += (_, e) =>
        {
            if (e.CloseReason != CloseReason.UserClosing || approved) return;
            e.Cancel = true;
            View.CoreWebView2.PostWebMessageAsString("dock");
        };
        Panel.Deactivate += (_, _) =>
        {
            if (ready && !approved) View.CoreWebView2.PostWebMessageAsString("blur");
        };
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(userDataFolder: profile);
            if (IsDisposed) return;
            // Une cible déjà initialisée permet à window.open de rester synchrone.
            _ = Panel.Handle;
            _ = Panel.View.Handle;
            await Task.WhenAll(View.EnsureCoreWebView2Async(env), Panel.View.EnsureCoreWebView2Async(env));
            if (IsDisposed) return;
            var core = View.CoreWebView2;
            Configure(core);
            Configure(Panel.View.CoreWebView2);
            core.SetVirtualHostNameToFolderMapping(Host, Path.Combine(AppContext.BaseDirectory, "web"),
                CoreWebView2HostResourceAccessKind.Deny);
            core.NavigationStarting += (_, a) => a.Cancel = a.Uri != Page || ready;
            core.NewWindowRequested += (_, a) =>
            {
                a.Handled = true;
                if (attached || a.Uri != "about:blank" || core.Source != Page) return;
                a.NewWindow = Panel.View.CoreWebView2;
                attached = true;
            };
            var child = Panel.View.CoreWebView2;
            child.NewWindowRequested += (_, a) => a.Handled = true;
            child.NavigationStarting += (_, a) => a.Cancel = a.Uri != "about:blank";
            core.WebMessageReceived += Receive;
            core.NavigationCompleted += (_, a) =>
            {
                if (a.IsSuccess) ready = true;
                else if (!ready) MessageBox.Show(this, a.WebErrorStatus.ToString(), "Chargement impossible");
            };
            core.Navigate(Page);
        }
        catch (Exception ex) when (!IsDisposed)
        {
            MessageBox.Show(this, ex.Message, "Impossible de démarrer WebView2");
            Close();
        }
    }

    private static void Configure(CoreWebView2 core)
    {
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreHostObjectsAllowed = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.IsPinchZoomEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.PermissionRequested += (_, a) => a.State = CoreWebView2PermissionState.Deny;
        core.DownloadStarting += (_, a) => a.Cancel = true;
        core.FrameNavigationStarting += (_, a) => a.Cancel = true;
    }

    private void Receive(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (e.Source != Page || !attached || closing) return;
        switch (e.WebMessageAsJson)
        {
            case "\"slim\"": Panel.Present(true, Bounds); break;
            case "\"mini\"": Panel.Present(false, Bounds); break;
            case var message when Panel.Visible && message.StartsWith('['):
                using (var json = JsonDocument.Parse(message))
                {
                    var point = json.RootElement;
                    if (point.GetArrayLength() == 2 && point[0].ValueKind == JsonValueKind.Number &&
                        point[1].ValueKind == JsonValueKind.Number && point[0].TryGetInt32(out int x) &&
                        point[1].TryGetInt32(out int y) && x is >= 0 and <= 408 && y is >= 0 and <= 76)
                        Panel.MoveWithPointer(x, y);
                }
                break;
            case "\"dock\"":
                Panel.Hide();
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                Activate();
                View.Focus();
                break;
        }
    }

    protected override async void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (approved || !ready || e.CloseReason != CloseReason.UserClosing) return;
        e.Cancel = true;
        if (closing) return;
        closing = true;
        bool saved;
        try { saved = await View.ExecuteScriptAsync("prepareClose()") == "true"; }
        catch (Exception) { saved = false; }
        if (!saved && MessageBox.Show(this, "Secours indisponible. Quitter sans sauvegarder les modifications ?",
            "Ma Dictée", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            closing = false;
            return;
        }
        approved = true;
        BeginInvoke(Close);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Panel.Dispose();
        base.Dispose(disposing);
    }
}
