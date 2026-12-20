using System.Runtime.InteropServices;
using static MaDictee.NativeField;

namespace MaDictee;

// Toutes les transitions ont lieu sur la boucle du formulaire. Une prise perdue
// ne peut jamais retrouver sa cible, même si le premier plan revient.
internal sealed class Direct(Action<object> reply,Diagnostics trace,FloatingPanel panel) : IDisposable
{
    internal readonly WebTarget Browser=new();
    internal readonly ChatLink Chat=new();
    bool probing;
    long nextProbe;
    string examined="none";
    internal ChatHost? Host;
    internal void Listen(){
        Chat.Disconnected+=()=>{
            if(disposed)return;
            if(shot?.Target.Kind=="chat")Drop();
            trace.Record(trace.Start("relay"),"finish","disconnected");
        };
        Chat.Connected+=()=>trace.Record(trace.Start("relay"),"finish","verified");
        if(Host==null){_=Chat.Listen();return;}
        var id=trace.Start("registration");
        string result=Host.Publish();
        trace.Record(id,"finish",result,cause:result switch{
            "verified"=>"none","conflict"=>"foreign_host","mismatch"=>"registration_readback",_=>"host_unavailable"});
        if(result=="verified")_=Chat.Listen();
    }
    internal object Diagnosis()=>new {enabled,examined,connected=Chat.Pid!=0,registration=Host?.Status};
    sealed record Shot(Guid Id,Identity Target,Slice Sample,string? Previous);
    sealed record Receipt(Identity Target,int Caret,string Fragment){
        internal readonly long Stamp=Environment.TickCount64;
    }
    Shot? shot;
    Receipt? last;
    int epoch;
    bool enabled,writing,disposed;
    Guid acquiring;
    string? label;
    readonly System.Windows.Forms.Timer monitor=new(){Interval=110};
    delegate void Notify(nint hook,uint ev,nint window,int obj,int child,uint thread,uint timestamp);
    [DllImport("user32.dll")] static extern nint SetWinEventHook(uint from,uint to,nint module,Notify callback,uint pid,uint thread,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(nint hook);
    Notify? notify;
    nint foreground,changes;
    internal bool Enabled=>enabled;
    internal event Action? Disarmed;
    internal void Interrupt()=>Drop();
    internal bool Armed(Guid id)=>shot?.Id==id&&Current(Browser.Pid,Chat.Pid)==shot.Target;
    internal bool Busy=>writing||acquiring!=Guid.Empty;
    internal void Enable(bool value)
    {
        if(value==enabled)return;
        enabled=value;
        panel.Remote=value;
        Drop();
        if(enabled){
            notify=Changed;
            foreground=SetWinEventHook(3,3,0,notify,0,0,0);
            monitor.Tick+=Watch;
            monitor.Start();
            Watch(null,EventArgs.Empty);
        }else{
            monitor.Stop();
            monitor.Tick-=Watch;
            if(foreground!=0)UnhookWinEvent(foreground);
            foreground=0;
            label=null;
        }
    }

    void Changed(nint hook,uint ev,nint h,int obj,int child,uint thread,uint timestamp)
    {
        if(!enabled)return;
        var target=shot?.Target??last?.Target;
        if(ev==3){
            if(h!=target?.Root)Drop();
            return;
        }
        if(hook!=changes||target==null||writing)return;
        if(ev==0x8005&&h!=target.Field||ev==0x8001&&(h==target.Root||h==target.Field)||
           ev==0x800c&&h==target.Root||h==target.Field&&(ev is 0x800e or 0x8006 or 0x8014||
           ev==0x800b&&obj==-8))Drop();
    }

    void Watch(object? sender,EventArgs e)
    {
        if(!enabled||writing)return;
        if(!Desktop()){Reset();return;}
        if(last is {} r&&Environment.TickCount64-r.Stamp>180000)Drop();
        var current=Current(Browser.Pid,Chat.Pid);
        var target=shot?.Target??last?.Target;
        try{
            if(target!=null&&(current!=target||target.Kind is not ("web" or "chat")&&
                (shot is {} s?!At(target,s.Sample.Start,s.Sample.End):!At(target,last!.Caret,last.Caret))))Drop();
        }catch{Drop();}
        if(current?.Kind=="chat"){
            if(!probing&&Environment.TickCount64>=nextProbe)_=InspectChat(current);
            return;
        }
        var family=current?.Kind??ForegroundFamily();
        if(family!=null)examined=family;
        Display(current?.Kind??"none");
    }

    async Task InspectChat(Identity current){
        probing=true;
        var id=shot?.Id??Guid.Empty;
        int guard=epoch;
        try{
            var status=await Chat.Probe(id);
            if(!enabled||writing||guard!=epoch||Current(Browser.Pid,Chat.Pid)!=current)return;
            if(id!=Guid.Empty&&shot?.Id==id&&status!="ready")Drop();
            examined=status switch{"ready"=>"chat","click"=>"click",_=>"chrome"};
            Display(examined=="chrome"?"none":examined);
        }finally{probing=false;nextProbe=Environment.TickCount64+250;}
    }
    void Display(string name){
        if(name!=label){
            label=name;
            reply(new{kind="field",name});
        }
    }
    void Drop(){
        epoch++;
        if(shot is {Target.Kind:"chat"} pinned&&!disposed)_=Chat.Forget(pinned.Id);
        if(shot is {} s&&!disposed)reply(new{kind="lost",id=s.Id});
        if((shot?.Target??last?.Target)?.Kind=="web")Browser.Forget();
        shot=null;last=null;
        if(changes!=0)UnhookWinEvent(changes);
        changes=0;
    }
    internal void Reset(){
        Enable(false);
        Disarmed?.Invoke();
        if(!disposed)reply(new{kind="internal"});
    }
    internal void Cancel(Guid id){
        if(acquiring==id||shot?.Id==id)Drop();
    }

    internal async void Aim(Guid id)
    {
        if(!enabled||Busy||foreground==0){reply(new{kind="aim",id,ok=false});return;}
        acquiring=id;
        // Les horloges de Chrome et Windows ont des granularités différentes.
        // Avancer la borne de stabilité vers le passé évite une date future.
        long since=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-20,start=Environment.TickCount64;
        bool waiting=false;
        int guard=epoch;
        try{
            var t=Current(Browser.Pid,Chat.Pid);
            if(t==null&&Chat.Pid==0&&Host?.Status=="verified"&&ForegroundFamily()=="chrome"){
                waiting=true;
                var root=GetForegroundWindow();
                trace.Record(id,"relay","pending");
                reply(new{kind="preparing",id});
                while(Chat.Pid==0&&Environment.TickCount64-start<1900&&guard==epoch&&enabled)
                    await Task.Delay(25);
                if(guard!=epoch||!enabled||GetForegroundWindow()!=root||Environment.TickCount64-start>=1900)return;
                t=Current(Browser.Pid,Chat.Pid);
                if(t?.Kind!="chat")return;
                trace.Record(id,"relay","verified");
            }
            if(t==null){trace.Record(id,"target","refused",cause:"unsupported");return;}
            trace.Record(id,"target",t.Kind);
            if(last?.Target!=t){Drop();guard=epoch;}
            if(t.Kind is not ("web" or "chat")&&changes==0){
                changes=SetWinEventHook(0x8001,0x8014,0,notify!,(uint)t.Pid,0,0);
                if(changes==0)return;
            }
            var b=t.Kind switch{"chat"=>await Chat.Aim(id,since),"web"=>await Browser.Aim(id),_=>Read(t)};
            if(t.Kind=="chat"&&b==null){trace.Record(id,"target","refused",cause:"composer_unavailable");return;}
            if(t.Kind=="chat"&&(await Chat.Probe(id)!="ready"||Environment.TickCount64-start>2600)){
                await Chat.Forget(id);return;
            }
            if(!enabled||b==null||epoch!=guard||Current(Browser.Pid,Chat.Pid)!=t)return;
            string? previous=null;
            if(last is {} r&&b.Start==b.End&&b.End==r.Caret&&
               (t.Kind=="web"?Browser.CanErase:Read(t,b.End-Size(t,r.Fragment),b.End).Selected==NativeText(t,r.Fragment)))
                previous=r.Fragment;
            last=null;
            shot=new(id,t,b,previous);
            trace.Record(id,"target","verified");
            reply(new{kind="aim",id,ok=true,name=t.Kind,selection=b.Start!=b.End,previous,
                left=b.Left.Length==0?"":b.Left[^1..],right=b.Right[..Math.Min(1,b.Right.Length)]});
        }catch(Exception e) when(e is not OutOfMemoryException){ }
        finally{
            acquiring=Guid.Empty;
            if(shot?.Id!=id&&!disposed){
                if(Chat.Pid!=0)_=Chat.Forget(id);
                if(waiting)trace.Record(id,"relay","refused",cause:Chat.Pid==0?"no_response":"target_changed");
                Drop();reply(new{kind="aim",id,ok=false,waiting});
            }
        }
    }

    static string NativeText(Identity t,string s)=>t.Rich?s:s.Replace("\n","\r\n");
    static int Size(Identity t,string s)=>NativeText(t,s).Length;
    internal async void Apply(Guid id,string fragment,int erase)
    {
        if(writing)return;
        if(shot is not {} s||s.Id!=id){
            trace.Record(id,"readback","lost",cause:"target_changed");
            reply(new{kind="effect",id,result="lost"});return;
        }
        var t=s.Target;
        bool asked=false;
        string result="lost";
        try{
            if(fragment.Length>4096||fragment.Any(c=>char.IsControl(c)&&c!='\n')||
                (!t.Multiline&&fragment.Contains('\n'))||erase<0||
                erase>0&&(s.Previous==null||erase>s.Previous.Length||fragment!="")||erase==0&&fragment==""){
                result="refused";return;
            }
            // Vider les notifications de focus déjà en file avant la dernière comparaison.
            await Task.Yield();
            if(shot!=s||Current(Browser.Pid,Chat.Pid)!=t)return;
            writing=true;
            if(t.Kind=="chat"){
                asked=true;
                trace.Record(id,"method","composer");
                result=await Chat.Apply(id,fragment);
                if(result=="verified"&&(shot!=s||Current(Browser.Pid,Chat.Pid)!=t))result="unknown";
                return;
            }
            if(t.Kind=="web"){
                asked=true;
                trace.Record(id,"method","dom");
                result=await Browser.Apply(id,fragment,erase);
                if(result=="verified"&&shot!=s)result="unknown";
                if(result=="verified"&&shot==s&&erase==0)last=new(t,s.Sample.Start+fragment.Length,fragment);
                return;
            }
            if(Read(t)!=s.Sample||Current(Browser.Pid,Chat.Pid)!=t)return;
            int start=s.Sample.Start,end=s.Sample.End;
            var expected=s.Sample;
            if(erase>0){
                string previous=s.Previous!;
                if(Read(t,start-Size(t,previous),start).Selected!=NativeText(t,previous))return;
                start-=Size(t,previous[^erase..]);
                expected=Read(t,start,end);
                if(Current(Browser.Pid,Chat.Pid)!=t||!At(t,end,end))return;
                Message(t.Field,0xb1,start,end);
            }
            trace.Record(id,"method","replace_selection");
            if(shot!=s||Current(Browser.Pid,Chat.Pid)!=t||!At(t,start,end))return;
            asked=true;
            Replace(t,fragment);
            trace.Record(id,"dispatch","accepted");
            await Task.Delay(100);
            if(shot!=s||Current(Browser.Pid,Chat.Pid)!=t){result="unknown";return;}
            int caret=start+Size(t,fragment);
            var actual=Read(t,start,caret);
            bool exact=actual.Selected==NativeText(t,fragment)&&actual.Left==expected.Left&&actual.Right==expected.Right&&
                At(t,caret,caret)&&Current(Browser.Pid,Chat.Pid)==t;
            result=exact?"verified":"mismatch";
            if(exact&&erase==0)last=new(t,caret,fragment);
        }
        catch(Exception e) when(e is not OutOfMemoryException){result=asked?"unknown":"lost";}
        finally{
            writing=false;
            if(last==null)Drop();else shot=null;
            if(!disposed){
                trace.Record(id,"readback",result,cause:result switch{
                    "mismatch"=>"unexpected_effect","lost"=>"target_changed","unknown"=>"unconfirmed",
                    "refused"=>"unsupported_operation",_=>"none"
                });
                reply(new{kind="effect",id,result});
            }
        }
    }
    public void Dispose(){
        disposed=true;
        Enable(false);
        monitor.Dispose();
        if(Host!=null){
            var id=trace.Start("registration");
            bool removed=Host.Withdraw();
            trace.Record(id,"finish",removed?"removed":"kept",cause:removed?"none":"withdraw_unconfirmed");
        }
        Chat.Dispose();
        Browser.Dispose();
    }
}
