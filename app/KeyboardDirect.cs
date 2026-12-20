using System.Runtime.InteropServices;
using static MaDictee.Keyboard;

namespace MaDictee;

// Sur le thread de la fenêtre. La garde ne vit que pendant une prise.
// Un aller-retour du focus invalide la prise même si la photographie finale concorde.
internal sealed class TargetWatch : IDisposable
{
    delegate void Notify(nint hook,uint ev,nint window,int obj,int child,uint tid,uint time);
    [DllImport("user32.dll")] static extern nint SetWinEventHook(uint first,uint last,nint lib,Notify fn,int pid,int thread,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(nint hook);
    readonly List<nint> hooks=[];
    readonly Notify callback;
    readonly System.Windows.Forms.Timer pulse=new(){Interval=45};
    internal bool Delivering;
    internal TargetWatch(Focus focus,Action<string> lost){
        callback=(_,ev,h,obj,_,_,_)=>{
            if(hooks.Count==0)return;
            if(ev==3){if(h!=focus.Root)lost("foreground");return;}
            if(ev==0x8005){lost("focus");return;}
            if(h!=focus.Field&&h!=focus.Root)return;
            if(ev==0x8001&&obj==0)lost("destroyed");
            if(Delivering)return; // le collage déplace lui-même la sélection, contrôlée par relecture
            if(ev==0x800b&&obj==-8)lost("caret");
            if(ev is >=0x8006 and <=0x8009 or 0x800e or 0x8014)lost("revision");
        };
        hooks.Add(SetWinEventHook(3,3,0,callback,0,0,0));
        hooks.Add(SetWinEventHook(0x8001,0x8014,0,callback,focus.Pid,0,0));
        if(hooks.Contains(0)){Dispose();throw new Refusal("monitor");}
        pulse.Tick+=(_,_)=>{if(Current()!=focus)lost("focus");};
        pulse.Start();
    }
    public void Dispose(){
        pulse.Dispose();
        foreach(var h in hooks)if(h!=0)UnhookWinEvent(h);
        hooks.Clear();
    }
}

internal sealed class Direct(Action<object> reply,Diagnostics trace,FloatingPanel panel) : IDisposable
{
    Guid active;
    TargetWatch? watch;
    Target? target;
    bool writing,disposed,changed,started;
    string examined="none";
    internal bool Enabled {get;private set;}
    internal event Action? Disarmed;
    internal Func<nint> Companion=()=>0;
    internal Func<uint> Transmit=Paste;
    internal Action? Copied;
    internal Func<bool> Held=Modifiers;
    internal object Diagnosis()=>new{enabled=Enabled,keyboard=true,examined};
    internal bool Busy=>active!=Guid.Empty;
    internal void Enable(bool value)=>panel.Remote=Enabled=value;
    internal bool Armed(Guid id)=>active==id&&!changed&&target!=null&&Current()==target.Focus;
    void Lost(string reason){
        if(!Busy||changed)return;
        changed=true;
        trace.Record(active,"stability","lost",cause:reason);
        if(target!=null&&!writing)reply(new{kind="lost",id=active});
    }
    void Forget(){
        active=Guid.Empty;
        target=null;
        watch?.Dispose();watch=null;
        writing=changed=started=false;
    }
    internal void Interrupt(){
        if(!Busy)return;
        var id=active;
        Lost("interrupted");
        if(writing)reply(new{kind="effect",id,result=started?"unknown":"cancelled"});
        else if(target==null)reply(new{kind="aim",id,ok=false,reason="changed"});
        Forget();
    }
    internal void Reset(){Interrupt();Disarmed?.Invoke();examined="none";}
    internal void Stop(Guid id){if(active==id)Interrupt();}
    internal void Cancel(Guid id){if(active==id)Forget();}
    static string Edge(string? s,bool left){
        if(string.IsNullOrEmpty(s))return "";
        char c=left?s[^1]:s[0];
        return " (‘’'[-.,)]«;:!?»".Contains(c)?c.ToString():char.IsWhiteSpace(c)?" ":"x";
    }
    internal async void Aim(Guid id){
        if(!Enabled||Busy||disposed){reply(new{kind="aim",id,ok=false});return;}
        active=id;
        try{
            var f=Current()??throw new Refusal("no_focus");
            if(f.Root==Companion())throw new Refusal("companion");
            watch=new(f,Lost);
            var shot=await Task.Run(()=>Read(f)).WaitAsync(TimeSpan.FromMilliseconds(1800));
            if(active!=id)return;
            if(changed||Current()!=f)throw new Refusal("changed");
            target=shot;
            examined="editable";
            trace.Record(id,"target","verified");
            reply(new{kind="aim",id,ok=true,name="keyboard",selection=shot.Area?.Selected==true,
                left=Edge(shot.Area?.Left,true),right=Edge(shot.Area?.Right,false)});
        }catch(Exception e) when(e is not OutOfMemoryException){
            if(active!=id)return;
            Forget();
            examined=e is Refusal r?r.Message:e is TimeoutException?"timeout":"provider";
            trace.Record(id,"before_listening","refused",cause:examined);
            reply(new{kind="aim",id,ok=false,reason=examined});
        }
    }

    // La copie et le raccourci restent sur le thread UI. Les lectures UIA
    // en retard n’ont aucun effet de bord, même si une autre prise a commencé.
    internal async void Apply(Guid id,string fragment){
        if(writing||disposed)return;
        if(!Armed(id)||target is not {} shot){
            trace.Record(id,"before_dispatch","refused",cause:"target_changed");
            reply(new{kind="effect",id,result="lost"});return;
        }
        writing=true;
        var result="lost";
        bool Valid()=>Armed(id)&&trace.IsTake(id)&&shot.Focus.Root!=Companion();
        bool Blocked(){
            if(!Valid()){result="lost";return true;}
            if(Escape()){result="cancelled";return true;}
            if(Held()){result="modifiers";return true;}
            return false;
        }
        async Task<bool> Same(){
            return await Task.Run(()=>shot.Same(Read(shot.Focus))).WaitAsync(TimeSpan.FromMilliseconds(1500));
        }
        try{
            if(!Supported(fragment)){result="unsupported";return;}
            long begin=Environment.TickCount64;
            while(active==id&&Held()){
                if(Escape()){result="cancelled";return;}
                if(Environment.TickCount64-begin>=900){result="modifiers";return;}
                await Task.Delay(20);
            }
            if(Blocked()||!await Same()||Blocked())return;
            trace.Record(id,"stability","verified");
            if(!PlainText.Copy(panel.Handle,fragment,out uint stamp)){
                trace.Record(id,"clipboard","failed",cause:"copy");
                result="copy";return;
            }
            trace.Record(id,"clipboard","verified");
            Copied?.Invoke();
            if(!await Same())return;
            await Task.Yield();
            if(Blocked())return;
            if(!PlainText.Unchanged(stamp)){
                trace.Record(id,"clipboard","conflict",cause:"newer_copy");
                result="conflict";return;
            }
            watch!.Delivering=true;
            started=true;
            uint count=Transmit();
            trace.Record(id,"dispatch",count==4?"requested":count==0?"zero":"partial");
            if(count!=4){result=count==0?"zero":"partial";return;}
            result="unknown";
            if(shot.Area==null)return;
            // Une seule lecture du résultat après stabilisation, sans réessai.
            await Task.Delay(350);
            if(!Valid())return;
            var verdict=await Task.Run(()=>Verify(shot,fragment)).WaitAsync(TimeSpan.FromMilliseconds(1500));
            if(Valid())result=verdict;
        }catch(Exception e) when(e is not OutOfMemoryException){
            result=started?"unknown":"unconfirmed";
        }finally{
            if(active==id){
                trace.Record(id,started?"readback":"before_dispatch",result);
                Forget();
                reply(new{kind="effect",id,result});
            }
        }
    }
    public void Dispose(){disposed=true;Forget();}
}
