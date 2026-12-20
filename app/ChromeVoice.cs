using System.Diagnostics;
using System.Text.Json;

namespace MaDictee;

internal sealed class ChromeVoice(Diagnostics trace,Action<object> reply,Action<string> launch,int port,Action<string> window) : IDisposable
{
    sealed class Capture(Guid id)
    {
        internal readonly Guid Id=id;
        internal readonly Stopwatch Clock=Stopwatch.StartNew();
        internal long? Stop,Audio;
        internal int Sequence;
        internal int? Level;
        internal string[] Confirmed=[];
        internal bool Released,Interim,Cancelled,Granted,Limit;
        internal string Stable="",Draft="";
    }
    ChromeLink? link;
    Capture? take;
    string state="off";
    long ping,opening;
    internal bool Idle=>take==null&&state is not ("grant" or "uncertain" or "linking");
    internal bool Enabled=>state!="off";

    void Status(string value)
    {
        state=value;
        window(value);
        reply(new{kind="engine",state});
    }

    internal async void Select(bool chrome)
    {
        if(!Idle){Status(state);return;}
        Disconnect();
        if(!chrome){Status("off");return;}
        Status("linking");
        opening=Environment.TickCount64;
        var ui=SynchronizationContext.Current!;
        ChromeLink? session=null;
        session=new ChromeLink(port,
            data=>ui.Post(_=>{if(link==session)Receive(data);},null),
            ()=>ui.Post(_=>{if(link==session)Lost();},null));
        link=session;
        try{
            await session.Listen();
            if(session==link)launch(session.Address);
        }
        catch(Exception ex) when(ex is not OutOfMemoryException){
            if(session==link){Disconnect();Status(ex is FileNotFoundException?"missing":"unavailable");}
        }
    }

    internal void Command(Guid id,string action,bool spoken)
    {
        if(action=="start")
        {
            trace.Record(id,"link",state=="ready"?"ready":"unavailable");
            if(state!="ready"||take!=null||link==null){
                trace.Record(id,"finish","refused");
                reply(new{kind="voice",id,state="error",cause="chrome"});
                return;
            }
            take=new(id);
            trace.Record(id,"open","pending");
            if(!link.Send("start",id,spoken))Lost();
            return;
        }
        if(take?.Id!=id)return;
        if(action=="cancel"){Abort();return;}
        if(take.Stop.HasValue)return;
        take.Stop=take.Clock.ElapsedMilliseconds;
        trace.Record(id,"stop","pending");
        if(link?.Send("stop",id)!=true)Lost();
    }

    internal void Abort()
    {
        if(take is not {} t||t.Cancelled)return;
        t.Cancelled=true;
        t.Stop??=t.Clock.ElapsedMilliseconds;
        trace.Record(t.Id,"finish","cancelled");
        reply(new{kind="voice",id=t.Id,state="cancelled"});
        if(link?.Send("cancel",t.Id)!=true)Lost();
    }

    internal void Pulse()
    {
        long now=Environment.TickCount64;
        if(link!=null&&now-ping>2000){
            ping=now;
            if(!link.Send("ping")){Lost();return;}
        }
        if((state=="linking"&&now-opening>16000)||(state=="grant"&&now-opening>45000)){Lost();return;}
        if(take is not {} t)return;
        long ms=t.Clock.ElapsedMilliseconds;
        if(t.Stop is long end){
            if(ms-end>6500)Lost("stop_timeout");
        }else if(!t.Audio.HasValue&&ms>9000)Lost("open_timeout");
        else if(ms>150000){t.Limit=true;reply(new{kind="voice",id=t.Id,state="autostop"});Command(t.Id,"stop",false);}
        else if(t.Audio.HasValue)reply(new{kind="voice",id=t.Id,state="meter",ms=ms-t.Audio.Value,level=t.Level});
    }

    static string? Token(JsonElement field)=>field.ValueKind==JsonValueKind.String?field.GetString():null;
    void Receive(JsonElement packet)
    {
        if(packet.GetArrayLength()==1&&take==null){
            string? value=Token(packet[0]);
            if(value=="grant")opening=Environment.TickCount64;
            if(value is "ready" or "denied" or "missing" or "grant" or "permission" or "absent" or "site" or "service")Status(value);
            return;
        }
        if(packet.GetArrayLength()!=4||take is not {} t||Token(packet[0])!=t.Id.ToString()||
            packet[1].ValueKind!=JsonValueKind.Number||!packet[1].TryGetInt32(out int seq)||seq<=t.Sequence)return;
        if(seq!=++t.Sequence){Lost("protocol");return;}
        var id=t.Id;
        switch(Token(packet[2])){
            case "granted" when !t.Granted:
                t.Granted=true;
                trace.Record(id,"permission","granted");
                trace.Record(id,"used","chrome");
                return;
            case "started" when t.Granted: trace.Record(id,"service","ready");return;
            case "level" when t.Granted&&packet[3].ValueKind==JsonValueKind.Number&&
                    packet[3].TryGetInt32(out int level)&&level is >=0 and <=100:
                t.Level=level;
                return;
            case "audio" when t.Granted&&!t.Audio.HasValue:
                t.Audio=t.Clock.ElapsedMilliseconds;
                trace.Record(id,"capture","ready");
                if(t.Stop==null)reply(new{kind="voice",id,state="listening"});
                return;
            case "parts" when t.Audio.HasValue:
                if(!Segments(packet[3],out string[] finals,out string draft)){Lost("protocol");return;}
                if(!finals.Take(t.Confirmed.Length).SequenceEqual(t.Confirmed)){Lost("revision");return;}
                t.Confirmed=finals;
                var stable=string.Join(" ",finals.Where(s=>s!=""));
                if(stable==t.Stable&&draft==t.Draft)return;
                t.Stable=stable;t.Draft=draft;
                if(draft.Length>0&&!t.Interim){t.Interim=true;trace.Record(id,"interim","ready");}
                if(!t.Cancelled)reply(new{kind="voice",id,state="preview",stable,draft});
                return;
            case "released":
                t.Released=true;
                trace.Record(id,"release","verified");
                return;
            case "end" when t.Released:
                string? code=Token(packet[3]);
                if(t.Cancelled){take=null;Status(state);return;}
                if(t.Limit){Fail("incomplete");return;}
                if(!t.Stop.HasValue||code!="ok"||t.Draft.Length!=0||!t.Audio.HasValue){
                    if(!t.Granted)trace.Record(id,"permission",code=="not-allowed"?"refused":"unconfirmed");
                    Fail(code switch{
                        "not-allowed"=>"denied","service-not-allowed"=>"service","site"=>"site","absent"=>"absent","audio-capture"=>"open",
                        "network"=>"network","no-speech"=>"no_speech",_=>"incomplete"
                    });
                    if(code=="not-allowed")Status("denied");
                    if(code=="service-not-allowed")Status("service");
                    if(code=="site")Status("site");
                    return;
                }
                take=null;
                trace.Record(id,"stop","verified");
                trace.Record(id,"final",t.Stable.Length==0?"silence":"ready");
                reply(new{kind="voice",id,state="processing"});
                reply(new{kind="voice",id,state="final",words=t.Stable});
                return;
            default: Lost("protocol");return;
        }
    }

    // Web Speech livre la liste complète. Les index confirmés forment un préfixe.
    static bool Segments(JsonElement rows,out string[] confirmed,out string draft)
    {
        confirmed=[];draft="";
        if(rows.ValueKind!=JsonValueKind.Array||rows.GetArrayLength()>128)return false;
        List<string> finals=[],partials=[];
        foreach(var row in rows.EnumerateArray()){
            if(row.ValueKind!=JsonValueKind.Array||row.GetArrayLength()!=2||
               row[0].ValueKind is not (JsonValueKind.True or JsonValueKind.False)||
               Token(row[1]) is not {Length:<=4096} raw||raw.Any(char.IsControl))return false;
            if(row[0].GetBoolean()&&partials.Count!=0)return false;
            (row[0].GetBoolean()?finals:partials).Add(raw.Trim());
        }
        confirmed=finals.ToArray();
        draft=string.Join(" ",partials.Where(s=>s!=""));
        return finals.Sum(s=>s.Length)+draft.Length<=12000;
    }

    void Fail(string cause)
    {
        if(take is not {} t)return;
        take=null;
        if(t.Cancelled)return;
        trace.Record(t.Id,"finish","failed",cause:cause);
        reply(new{kind="voice",id=t.Id,state="error",cause,available=(t.Stable+" "+t.Draft).Trim()});
    }

    void Lost(string reason="disconnected")
    {
        bool uncertain=take is {Released:false}||state=="grant";
        Fail(reason);
        Disconnect();
        Status(uncertain?"uncertain":"disconnected");
    }

    void Disconnect(){var old=link;link=null;old?.Dispose();}
    public void Dispose(){Abort();Disconnect();}
}
