using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MaDictee;

internal static class Wire
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
}

internal record Product(string Application, string Platform, string Version, Guid Build, string Environment);
internal record Failure(string Type, string Code, string[] Frames);
internal record Count(int Occurrences, DateTimeOffset First, DateTimeOffset Last);
internal record Fact(int Schema, DateTimeOffset Utc, Product Product, Guid Session, Guid Operation,
    string Component, string View, string Action, string Step, string Expected, string Observed,
    long DurationMs, string Level, string Cause, string LastStep, Failure? Error, Count? Group);
internal record Report(int Schema, Product Product, Guid ReportId, string Origin, string Reason,
    string View, DateTimeOffset FrozenAt, Count Group, Fact[] Facts, bool Incomplete,
    string? Expected = null, string? Actual = null);

internal sealed class Diagnostics : IDisposable
{
    internal static readonly Dictionary<string, (string expected, int seconds)> Actions = new()
    {
        ["destination"]=("verified",4), ["registration"]=("verified",4), ["relay"]=("verified",4), ["startup"]=("interactive",20), ["draft"]=("verified",3), ["erase"]=("cleared",4),
        ["close"]=("protected",5), ["save"]=("verified",4), ["open"]=("restored",4),
        ["copy"]=("accepted",5), ["detach"]=("visible",4), ["dock"]=("attached",4),
        ["format"]=("rendered",4), ["take"]=("inserted",180), ["runtime"]=("healthy",5),
        ["companion"]=("verified",4), ["lifecycle"]=("shutdown",5)
    };
    internal static readonly string[] Steps = ["request","webview","page","write","read","protect",
        "warning","clipboard","move","simulate","finish","shutdown","dispatch","archive","load","decision","verify","gesture"];
    internal static readonly string[] Views = ["studio","mini","slim","floating-mini","floating-slim"];
    internal static readonly string[] Frames = ["flushDraft","eraseText","prepareClose","saveSession","restore",
        "resumeDraft","copyText","endTake","beginTake","detach","redock","setFormat","storeRow","archiveTake","listItems"];
    internal static readonly string[] Errors = ["Error","TypeError","SyntaxError","RangeError","QuotaExceededError",
        "NotAllowedError","SecurityError","AbortError","InvalidStateError","Mismatch","Unknown"];
    internal static readonly string[] Results = ["requested","pending","verified","cleared","kept_copy_available",
        "failed","mismatch","conflict","refused","cancelled","restored","accepted","rendered","inserted",
        "uncaught","rejected","unavailable","unchanged","simulating","short","ready",
        "silence","command","dictation","applied","armed","stored_partial","mini","slim","hold","switch"];

    private sealed class Operation(string action, string view, long start)
    {
        internal readonly string Action = action, View = view;
        internal readonly long Start = start;
        internal string Last = "request";
        internal bool Counted;
    }

    private readonly Dictionary<Guid,Operation> active = [];
    private readonly Dictionary<(string,string,string),Count> groups = [];
    private readonly Queue<(long stamp, Fact fact)> recent = [];
    private readonly Guid session = Guid.NewGuid();
    private readonly TimeProvider time;
    internal readonly Product Product;
    internal readonly Journal Journal;
    internal Action<Report>? Signal;
    private long? dropped;
    private bool disposed;

    internal Diagnostics(string folder, string environment, TimeProvider? clock = null, Limits? limits = null)
    {
        time = clock ?? TimeProvider.System;
        var asm = typeof(Studio).Assembly;
        Product = new("Ma Dictée","Windows",asm.GetName().Version!.ToString(),asm.ManifestModule.ModuleVersionId,environment);
        Journal = new(folder, session, time, limits);
    }

    internal Guid Start(string action, string view = "studio", Guid? operation = null, string source = "host")
    {
        Guid id = operation ?? Guid.NewGuid();
        if (active.Count >= 128 || active.ContainsKey(id)) { Journal.Gap=true; return Guid.Empty; }
        active.Add(id,new(action,view,time.GetTimestamp()));
        Record(id,"request","requested",source);
        return id;
    }

    internal void Record(Guid id, string step, string observed, string source = "host",
        Failure? error = null, string cause = "none", bool critical = false)
    {
        if (disposed || !active.TryGetValue(id,out var op)) return;
        var now = time.GetUtcNow();
        var (expected, seconds) = Actions[op.Action];
        long elapsed = (long)time.GetElapsedTime(op.Start).TotalMilliseconds;
        bool failure = error != null || observed is "failed" or "mismatch" or "timeout" or "uncaught" or "rejected" or "unavailable";
        bool slow = step=="finish" && observed==expected && elapsed > seconds*500;
        string level = critical ? "critical" : failure ? "error" : slow ? "slow" : "info";
        if (failure && cause=="none") cause = error?.Type ?? (observed=="mismatch" ? "inconsistent" : "unknown");
        if (failure && op.Counted && cause=="unknown") cause="see_previous_step";
        Count? group = null;
        if ((failure || slow) && !op.Counted)
        {
            op.Counted = true;
            var key = (step=="write" ? "draft" : op.Action, cause, observed);
            groups.TryGetValue(key,out var old);
            if (groups.Count>=256 && old==null) groups.Clear();
            group = groups[key] = new((old?.Occurrences ?? 0)+1,old?.First ?? now,now);
        }
        var fact = new Fact(1,now,Product,session,id,source,op.View,op.Action,step,
            step=="write" || (step=="protect" && op.Action=="take") ? "verified" : expected,
            observed,elapsed,level,cause,op.Last,error,group);
        if (step=="finish") active.Remove(id);
        else op.Last = step;
        if (recent.Count==256) dropped = recent.Dequeue().stamp;
        recent.Enqueue((time.GetTimestamp(),fact));
        Journal.Post(fact);
        if (group!=null && (critical || group.Occurrences==3))
            Signal?.Invoke(new(1,Product,Guid.NewGuid(),"automatic",critical?"critical":"repeated",op.View,
                now,group,recent.Where(f=>f.fact.Operation==id).Select(f=>f.fact).ToArray(),Journal.Gap));
    }

    internal void Native(Guid id, Exception ex, bool critical=false)
    {
        var frames = new StackTrace(ex,false).GetFrames().Select(f=>f.GetMethod())
            .Where(m=>m?.DeclaringType?.Assembly==typeof(Studio).Assembly)
            .Select(m=>m!.Name).Where(n=>n is "Receive" or "Present" or "Configure" or "MoveNext" or "Main")
            .Take(5).ToArray();
        Record(id,"finish","failed","host",new(ex.GetType().Name,ex.HResult.ToString("X8"),frames),critical:critical);
    }

    internal bool IsTake(Guid id)=>active.TryGetValue(id,out var op) && op.Action=="take";

    internal void Sweep()
    {
        foreach (var (id,op) in active.ToArray())
            if (op.Action!="close" && time.GetElapsedTime(op.Start).TotalSeconds >= Actions[op.Action].seconds)
                Record(id,"finish","timeout",cause:"unknown");
    }

    internal void WindowResult(Guid id,bool dock,bool ok)
    {
        if (active.TryGetValue(id,out var op) && op.Action is "dock" or "detach" or "format")
            Record(id,"finish",!ok?"mismatch":dock?"attached":op.Action=="format"?"rendered":"visible");
    }

    internal Fact[] Recent => recent.Select(x=>x.fact).ToArray();

    internal Report Freeze(string view)
    {
        long stamp = time.GetTimestamp();
        bool InWindow(long t) => time.GetElapsedTime(t,stamp).TotalSeconds<=120;
        var now = time.GetUtcNow();
        var facts = recent.Where(f=>InWindow(f.stamp)).Select(f=>f.fact).ToArray();
        return new(1,Product,Guid.NewGuid(),"human","unexpected",view,now,new(1,now,now),facts,
            Journal.Gap || (dropped.HasValue && InWindow(dropped.Value)));
    }

    internal bool Accept(string[] fields)
    {
        if (fields.Length != 9 || fields[0]!="trace" || !Guid.TryParseExact(fields[1],"D",out var id) ||
            id==Guid.Empty || !Views.Contains(fields[2]) || !Actions.ContainsKey(fields[3]) ||
            fields[3] is "destination" or "startup" or "lifecycle" or "registration" or "relay" || !Steps.Contains(fields[4]) ||
            fields[4] is "shutdown" or "warning" or "webview" or "page" or "dispatch" ||
            !Results.Contains(fields[5])) return false;
        string source = fields[2].StartsWith("floating-") ? "floating" : "js";
        Failure? error = null;
        if (fields[6]!="")
        {
            string[] frames = fields[8]=="" ? [] : fields[8].Split(',');
            if (!Errors.Contains(fields[6]) || fields[7] is not ("0" or "18" or "22" or "20" or "11") ||
                frames.Length>5 || frames.Any(f=>!Frames.Contains(f))) return false;
            error = new(fields[6],fields[7],frames);
        }
        else if (fields[7]!="" || fields[8]!="") return false;
        if (fields[4]=="request")
            return fields[3]!="close" && fields[5]=="requested" && Start(fields[3],fields[2],id,source)!=Guid.Empty;
        if (!active.TryGetValue(id,out var op) || op.Action!=fields[3] ||
            (op.Action=="close" && fields[4]=="finish")) return false;
        Record(id,fields[4],fields[5],source,error);
        return true;
    }

    internal void Shutdown()
    {
        foreach (var id in active.Keys.ToArray()) Record(id,"finish","interrupted",cause:"unknown");
        Record(Start("lifecycle"),"finish","shutdown");
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Journal.Dispose();
    }
}
