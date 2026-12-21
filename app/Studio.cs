using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text.Json;

namespace MaDictee;

internal sealed partial class Studio : Form
{
    private const string Host = "alpes.example";
    private const string Page = "https://" + Host + "/index.html";
    internal readonly WebView2 View = new() { Dock = DockStyle.Fill };
    internal readonly FloatingPanel Panel = new();
    private readonly string profile;
    private bool helpPanel,helpMin;
    private bool ready, closing, approved, attached;

    internal readonly Diagnostics Trace;
    private readonly System.Windows.Forms.Timer pulse = new() { Interval = 500 };
    private string currentView = "mini";
    private readonly Voice? voice;
    private readonly ChromeVoice? chrome;
    internal readonly Direct CursorTarget;
    internal readonly CompanionWindow Companion;
    readonly Action<System.Diagnostics.ProcessStartInfo>? configureBrowser;
    private readonly string speechMode;
    internal Studio(string profile, string environment = "test", string? logs = null, int port = 0, SpeechSource? speech=null,
        Action<string>? chromeLauncher=null,int chromePort=ChromeLink.Port,
        Action<System.Diagnostics.ProcessStartInfo>? configureTestBrowser=null)
    {
        this.profile = profile;
        if(speech?.Test==true)configureBrowser=configureTestBrowser;
        Trace = new(logs ?? Path.Join(profile, "Logs"), environment);
        if (environment=="bench" || (environment=="test" && port!=0))
        {
            transport=new(profile,environment,port==0?BenchAdapter.Port:port);
            Trace.Signal=report=>_ = transport.Enqueue(report);
        }
        pulse.Tick += (_,_) => { chrome?.Pulse();Trace.Sweep(); RefreshDiagnostic(); };
        pulse.Start();
        Companion=new(Reply,Trace);
        CursorTarget=new(Reply,Trace,Panel);
        CursorTarget.Companion=()=>Companion.Handle;
        CursorTarget.Disarmed+=CancelCapture;
        if(speech!=null){
            voice=new(speech,Trace,Reply);
            chrome=new(Trace,Reply,chromeLauncher??LaunchChrome,chromePort,state=>Companion.Update(state));
        }
        speechMode=speech==null?"simulation":speech.Test?"audio":"local";
        using var icon = typeof(Studio).Assembly.GetManifestResourceStream("Marmotte.ico")!;
        Icon = Panel.Icon = new Icon(icon, 64, 64);
        Text = "Ma Dictée · Alpes · "+(speech==null?"Audio simulé":speech.Test?"Audio de test":"Dictée réelle");
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(540, 630);
        var work = Screen.PrimaryScreen!.WorkingArea;
        ClientSize = new Size(Math.Min(1300, work.Width - 48), Math.Min(860, work.Height - 84));
        Controls.Add(View);
        Panel.FormClosing += (_, e) =>
        {
            if (e.CloseReason != CloseReason.UserClosing || approved) return;
            e.Cancel = true;
            CancelCapture();
            View.CoreWebView2.PostWebMessageAsString("dock");
        };
        Panel.Deactivate += (_, _) =>
        {
            if (ready && !approved) View.CoreWebView2.PostWebMessageAsString("blur");
        };
    }

    static string? Browser()=>new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,
            Environment.SpecialFolder.LocalApplicationData}.Select(folder=>
            Path.Join(Environment.GetFolderPath(folder),"Google","Chrome","Application","chrome.exe")).FirstOrDefault(File.Exists);
    private void LaunchChrome(string url)
    {
        string browser=Browser()??throw new FileNotFoundException();
        var start=new System.Diagnostics.ProcessStartInfo(browser){
            UseShellExecute=false,WindowStyle=System.Diagnostics.ProcessWindowStyle.Normal
        };
        configureBrowser?.Invoke(start);
        foreach(var option in new[]{"--user-data-dir="+Path.Join(profile,"Chrome"),"--no-first-run",
            "--no-default-browser-check","--window-size=320,180","--app="+Companion.Prepare(browser,url)})start.ArgumentList.Add(option);
        System.Diagnostics.Process.Start(start)?.Dispose();
    }

    private void CancelCapture(){voice?.Abort();chrome?.Abort();CursorTarget.Interrupt();}

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        var start = Trace.Start("startup");
        try
        {
            Trace.Record(start,"webview","pending");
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
            core.ProcessFailed += (_,a) => ProcessFault(a,"host");
            child.ProcessFailed += (_,a) => ProcessFault(a,"floating");
            child.NewWindowRequested += (_, a) => a.Handled = true;
            child.NavigationStarting += (_, a) => a.Cancel = a.Uri != "about:blank";
            core.WebMessageReceived += Receive;
            core.NavigationCompleted += async (_, a) =>
            {
                if (ready || IsDisposed) return;
                if (!a.IsSuccess)
                {
                    Trace.Record(start,"finish","failed",cause:a.WebErrorStatus.ToString(),critical:true);
                    CannotStart();
                    return;
                }
                try
                {
                    ready = await View.ExecuteScriptAsync("typeof prepareClose==='function' && miniReady && !!editor && !!mMic")=="true";
                    Trace.Record(start,"finish",ready?"interactive":"mismatch",critical:!ready);
                    if(ready&&chrome!=null){
                        Reply(new{kind="engines",chromeAvailable=Browser()!=null});
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
                { Trace.Native(start,ex,true); }
                if (!ready && !IsDisposed) CannotStart();
            };
            Trace.Record(start,"page","pending");
            var info=Edition.Describe(env.BrowserVersionString,Trace.Product.Environment,speechMode);
            await core.AddScriptToExecuteOnDocumentCreatedAsync(
                $"window.mdSpeech='{speechMode}';window.mdEdition={JsonSerializer.Serialize(info)};");
            if(!IsDisposed)core.Navigate(Page);
        }
        catch (Exception ex) when (!IsDisposed && ex is not OutOfMemoryException)
        {
            Trace.Native(start,ex,true);
            CannotStart();
        }
    }

    private void CannotStart()
    {
        MessageBox.Show(this,"Démarrage impossible. Dossier de diagnostic prévu\n"+Trace.Journal.Folder,
            "Ma Dictée · WebView2");
        Close();
    }

    private void ProcessFault(CoreWebView2ProcessFailedEventArgs a,string source)
    {
        CancelCapture();
        Trace.Record(Trace.Start("runtime",currentView),"finish","failed",source,
            new(a.ProcessFailedKind.ToString(),a.ExitCode.ToString(),[]),a.Reason.ToString(),true);
    }

    internal void Fatal(Exception error)
    {
        Trace.Native(Trace.Start("runtime",currentView),error,true);
        Trace.Dispose();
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
        if (e.Source != Page || approved) return;
        string message = e.WebMessageAsJson;
        if (message.Length>1600000 || !message.StartsWith('[')) return;
        try
        {
            using var json = JsonDocument.Parse(message,new(){MaxDepth=2});
            var array = json.RootElement;
            if (array.GetArrayLength() is <1 or >9) return;
            if (array[0].ValueKind==JsonValueKind.Number)
            {
                if (Panel.Visible && !closing && array.GetArrayLength()==2 &&
                    array[1].ValueKind==JsonValueKind.Number && array[0].TryGetInt32(out int x) &&
                    array[1].TryGetInt32(out int y) && x is >=0 and <=408 && y is >=0 and <=76)
                    Panel.MoveWithPointer(x,y);
                return;
            }
            if (array.EnumerateArray().Any(v=>v.ValueKind!=JsonValueKind.String)) return;
            string[] fields = array.EnumerateArray().Select(v=>v.GetString()!).ToArray();
            if(ready&&!showing&&!closing&&voice!=null&&HandleDirect(fields))return;
            if (fields[0]!="confirm" && fields.Any(v=>v.Length>128)) return;
            if (fields[0]=="trace") { Trace.Accept(fields); return; }
            if (closing) return;
            if(fields is ["companion"]&&chrome is {Enabled:true,Idle:true})Companion.Recall();
            else if(fields is ["engine","whisper" or "chrome"] && ready&&!showing&&chrome!=null){
                if(voice!.Idle && chrome.Idle)chrome.Select(fields[1]=="chrome");
                else Reply(new{kind="occupied"});
            }
            else if(fields is ["voice",var take,"start" or "stop" or "cancel","whisper" or "chrome","auto" or "spoken"]
                && ready&&!showing&&chrome!=null&&Guid.TryParseExact(take,"D",out var tid)&&Trace.IsTake(tid)){
                bool remote=fields[3]=="chrome";
                if(fields[2]=="start"){
                    if(CursorTarget.Enabled&&!CursorTarget.Armed(tid)){
                        Trace.Record(tid,"before_capture","refused",cause:"target_changed");
                        Reply(new{kind="voice",id=tid,state="error",cause="target"});return;
                    }
                    if(remote!=chrome.Enabled||!voice!.Idle||!chrome.Idle){
                        Trace.Record(tid,"finish","refused");
                        Reply(new{kind="voice",id=tid,state="error",cause="busy"});
                        return;
                    }
                    if(!remote){Trace.Record(tid,"link","local");Trace.Record(tid,"used","whisper");}
                }
                if(remote)chrome.Command(tid,fields[2],fields[4]=="spoken");
                else voice!.Command(tid,fields[2]);
            }
            else if (fields is ["scene",var scene] && Diagnostics.Views.Contains(scene)) currentView=scene;
            else if (fields is ["window",var key,var mode] && attached && mode is "dock" or "mini" or "slim" &&
                (key=="" || Guid.TryParseExact(key,"D",out _)))
            {
                Guid id=key==""?Guid.Empty:Guid.Parse(key);
                bool dock = mode=="dock";
                if (dock)
                {
                    Panel.Hide();
                    if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                    Activate();
                    View.Focus();
                }
                else Panel.Present(mode=="slim",Bounds);
                bool fits=Panel.Visible!=dock && (dock ||
                    Panel.TopMost && Panel.Width==Panel.LogicalToDeviceUnits(mode=="slim"?375:408) &&
                    Panel.Height==Panel.LogicalToDeviceUnits(mode=="slim"?76:352));
                Trace.WindowResult(id,dock,fits);
                if(!dock)Reply(new{kind="panel",mode,fits});
            }
            else if(fields is ["help","show"] && ready && !showing){
                helpPanel=Panel.Visible;
                helpMin=WindowState==FormWindowState.Minimized;
                if(helpPanel)Panel.Hide();
                if(helpMin)WindowState=FormWindowState.Normal;
                Activate();
                View.Focus();
                Reply(new{kind="helpShortcut",key=shortcut});
            }
            else if(fields is ["help","return"]){
                if(helpPanel){Panel.Show(); Panel.Activate(); Panel.View.Focus();}
                if(helpMin)WindowState=FormWindowState.Minimized;
                helpPanel=helpMin=false;
            }
            else DiagnosticMessage(fields);
        }
        catch (JsonException) { /* Message hors contrat. */ }
    }

    protected override async void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        CancelCapture();
        if (approved || !ready || e.CloseReason != CloseReason.UserClosing) return;
        e.Cancel = true;
        if (closing) return;
        closing = true;
        var op=Trace.Start("close",currentView);
        Trace.Record(op,"dispatch","pending");
        bool saved;
        try
        {
            // Le retour de ExecuteScript peut précéder les messages postés par le script.
            string response=await View.ExecuteScriptAsync($"prepareClose('{op}')").WaitAsync(TimeSpan.FromSeconds(5));
            using var json=JsonDocument.Parse(response);
            var value=json.RootElement;
            saved=value.ValueKind==JsonValueKind.Object && value.TryGetProperty("ok",out var ok) && ok.ValueKind==JsonValueKind.True;
            if (value.ValueKind==JsonValueKind.Object && value.TryGetProperty("steps",out var steps) &&
                steps.ValueKind==JsonValueKind.Array && steps.GetArrayLength()<=8)
                foreach (var row in steps.EnumerateArray())
                    if (row.Deserialize<string[]>() is {Length:9} fields && fields[1]==op.ToString() &&
                        fields.All(s=>s!=null && s.Length<=128)) Trace.Accept(fields);
            if (value.ValueKind!=JsonValueKind.Object) Trace.Record(op,"protect","mismatch");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or TimeoutException or JsonException)
        {
            Trace.Record(op,"protect",ex is TimeoutException?"timeout":"failed",error:new(ex.GetType().Name,ex.HResult.ToString("X8"),["OnFormClosing"]));
            saved=false;
        }
        if (!saved) Trace.Record(op,"warning","pending");
        if (!saved && MessageBox.Show(this, "Secours indisponible. Quitter sans sauvegarder les modifications ?",
            "Ma Dictée", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            Trace.Record(op,"finish","cancelled");
            closing = false;
            return;
        }
        Trace.Record(op,"finish",saved?"protected":"user_discard");
        approved = true;
        BeginInvoke(Close);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            pulse.Dispose();
            ReleaseShortcut();
            CursorTarget.Dispose();
            Companion.Update("off");
            chrome?.Dispose();
            voice?.Dispose();
            Trace.Shutdown();
            Trace.Dispose();
            transport?.Dispose();
            Panel.Dispose();
        }
        base.Dispose(disposing);
    }
}
