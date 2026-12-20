using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MaDictee;

internal sealed partial class Studio
{
    private Report? snapshot;
    private readonly LocalTransport? transport;
    private bool showing, restorePanel, restoreMin;
    private string? lastStatus;

    private void Reply(object payload)
    {
        if (!ready || IsDisposed) return;
        try { View.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(payload,Wire.Json)); }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        { ReturnToView(); }
    }

    private void RefreshDiagnostic(bool show=false)
    {
        if (!ready) return;
        var log=Trace.Journal;
        var items=transport?.Items??[];
        var queueWarning=transport?.Warning??"";
        string state=$"{log.Degraded}/{log.Gap}/{log.Previous}/{queueWarning}/{JsonSerializer.Serialize(items)}";
        if (state==lastStatus && !show) return;
        lastStatus=state;
        Reply(new {
            kind=show?"show":"status",degraded=log.Degraded,gap=log.Gap,previous=log.Previous,
            bench=transport!=null,items,queueWarning,path=log.Folder,view=currentView,
            destination=CursorTarget.Diagnosis(),Trace.Product.Environment,Trace.Product.Version
        });
    }

    private void ReturnToView()
    {
        if (!showing) return;
        showing=false;
        snapshot=null;
        if (restorePanel) { Panel.Show(); Panel.Activate(); Panel.View.Focus(); }
        if (restoreMin) WindowState=FormWindowState.Minimized;
    }

    private void DiagnosticMessage(string[] fields)
    {
        if (!ready) return;
        if (fields is ["diagnostic",var scene] && !showing && Diagnostics.Views.Contains(scene))
        {
            CancelCapture();
            showing=true;
            currentView=scene;
            restorePanel=Panel.Visible;
            restoreMin=WindowState==FormWindowState.Minimized;
            if (restorePanel) Panel.Hide();
            if (restoreMin) WindowState=FormWindowState.Normal;
            Activate();
            View.Focus();
            RefreshDiagnostic(true);
            return;
        }
        if (!showing) return;
        switch (fields)
        {
            case ["return"]: ReturnToView(); break;
            case ["forget"]: snapshot=null; break;
#if !VOICE_KEYBOARD
            case ["extension"] when voice!=null:
                try{Process.Start(new ProcessStartInfo(ChatHost.Extension){UseShellExecute=true})?.Dispose();}
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
                {Notice("Dossier de l’extension inaccessible.");}
                break;
#endif
            case ["folder"]:
                try
                {
                    if (!Directory.Exists(Trace.Journal.Folder)) throw new DirectoryNotFoundException();
                    Process.Start(new ProcessStartInfo(Trace.Journal.Folder){UseShellExecute=true})?.Dispose();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
                { Notice("Dossier inaccessible. Copie le diagnostic depuis le journal technique."); }
                break;
            case ["journal"]: Reply(new {kind="journal",facts=Trace.Recent}); break;
            case ["freeze",var view] when Diagnostics.Views.Contains(view):
                snapshot ??= Trace.Freeze(view);
                Reply(new {kind="snapshot",report=snapshot});
                break;
            case ["confirm",var payload] when transport!=null && snapshot!=null:
                if (!Matches(snapshot,payload)) { Notice("Aperçu invalide. Vérifie ton signalement."); break; }
                var report=snapshot;
                snapshot=null;
                Confirm(transport,report,payload);
                break;
            case ["retry" or "delete",var key] when transport!=null && Guid.TryParseExact(key,"D",out var id):
                _=transport.Change(id,fields[0]=="delete");
                break;
        }
    }

    private async void Confirm(LocalTransport target,Report report,string payload)
    {
        bool ok=await target.Enqueue(report,payload);
        if (IsDisposed || !showing || snapshot!=null) return;
        if (!ok) snapshot=report;
        RefreshDiagnostic();
        Notice(ok?"Signalement confirmé. Suivi dans la liste du banc.":"Mise en attente impossible. Copie ton signalement.",ok);
    }

    private void Notice(string text,bool queued=false) => Reply(new {kind="notice",text,queued});

    // Ne jamais accepter du navigateur des faits, une origine ou une destination libres.
    internal static bool Matches(Report frozen,string preview)
    {
        if (preview.Length>800000 || System.Text.Encoding.UTF8.GetByteCount(preview)>1000000) return false;
        try
        {
            if (JsonNode.Parse(preview) is not JsonObject node ||
                node["expected"]?.GetValue<string>() is not {Length:<=800} expected ||
                node["actual"]?.GetValue<string>() is not {Length:<=800} actual) return false;
            var report=frozen with { Expected=expected,Actual=actual,
                Facts=node["facts"] is JsonArray {Count:0}?[]:frozen.Facts };
            return JsonNode.DeepEquals(node,JsonSerializer.SerializeToNode(report,Wire.Json));
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or ArgumentException)
        { return false; }
    }
}
