using System.Runtime.InteropServices;

namespace MaDictee;

internal sealed partial class Studio
{
    const int ShortcutId=303;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint window,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint window,int id);
    [DllImport("wtsapi32.dll")] static extern bool WTSRegisterSessionNotification(nint window,int flags);
    [DllImport("wtsapi32.dll")] static extern bool WTSUnRegisterSessionNotification(nint window);
    string shortcut="off";
    bool sessionWatch;
    long pressedAt;

    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0x312&&m.WParam==ShortcutId){
            if(shortcut!="off"&&ready&&!closing&&!showing&&CursorTarget.Enabled&&Environment.TickCount64-pressedAt>250){
                pressedAt=Environment.TickCount64;
                Reply(new{kind="hotkey"});
            }
            return;
        }
        if(m.Msg==0x2b1&&sessionWatch&&m.WParam is 7 or 2 or 4){
            CursorTarget.Reset();
        }
        base.WndProc(ref m);
    }
    void ReleaseShortcut(){
        if(shortcut!="off"&&IsHandleCreated)UnregisterHotKey(Handle,ShortcutId);
        if(sessionWatch&&IsHandleCreated)WTSUnRegisterSessionNotification(Handle);
        shortcut="off";
        sessionWatch=false;
    }
    internal bool ChangeShortcut(string key){
        if(shortcut!="off")UnregisterHotKey(Handle,ShortcutId);
        shortcut="off";
        if(key=="off")return true;
        uint vk=key switch{"F8"=>0x77,"F9"=>0x78,"F10"=>0x79,_=>0u};
        if(!CursorTarget.Enabled||vk==0||!RegisterHotKey(Handle,ShortcutId,0x4003,vk))return false;
        shortcut=key;return true;
    }
    bool HandleDirect(string[] fields){
        if(fields is ["destination","external" or "internal"]){
            if(!voice!.Idle||chrome?.Idle!=true||CursorTarget.Busy){Reply(new{kind="occupied"});return true;}
#if VOICE_KEYBOARD
            if((fields[1]=="external")==CursorTarget.Enabled)return true;
            var change=Trace.Start("destination");
            Trace.Record(change,"choice",fields[1]);
#endif
            ReleaseShortcut();
            if(fields[1]=="external")sessionWatch=WTSRegisterSessionNotification(Handle,0);
            CursorTarget.Enable(sessionWatch);
#if VOICE_KEYBOARD
            Trace.Record(change,"finish",fields[1]=="external"&&!sessionWatch?"failed":"verified");
#endif
            Reply(new{kind="destination",external=sessionWatch,failed=fields[1]=="external"&&!sessionWatch});
            return true;
        }
        if(fields is ["recover","show" or "hide"]){
            Panel.Remote=CursorTarget.Enabled&&fields[1]=="hide";
            return true;
        }
        if(fields is ["shortcut",var key]){
            bool ok=ChangeShortcut(key);
            Reply(new{kind="shortcut",ok,key=shortcut});
            return true;
        }
#if !VOICE_KEYBOARD
        if(fields is ["browser"]){
            if(voice!.Idle&&chrome!.Idle)_=LaunchTarget();
            return true;
        }
#endif
        if(fields.Length<2||!Guid.TryParseExact(fields[1],"D",out var id))return false;
        if(fields is ["forget",_]){CursorTarget.Cancel(id);return true;}
        if(!Trace.IsTake(id))return false;
#if VOICE_KEYBOARD
        if(fields is ["intent",_,"whisper" or "chrome","shortcut" or "button"]){
            Trace.Record(id,"trigger",fields[3]);
            Trace.Record(id,"engine",fields[2]);
            Trace.Record(id,"destination",CursorTarget.Enabled?"external":"internal");
            Trace.Record(id,"method",CursorTarget.Enabled?"unicode":"editor");
            return true;
        }
#endif
        if(fields is ["aim",_]){
            CursorTarget.Aim(id);return true;
        }
        if(fields is ["insert",_,var fragment,var erase]&&fragment.Length<=12000&&int.TryParse(erase,out int count)){
            CursorTarget.Apply(id,fragment,count);return true;
        }
        return false;
    }

#if !VOICE_KEYBOARD
    async Task LaunchTarget(){
        bool ok=await CursorTarget.Browser.Open();
        Reply(new{kind="browser",ok});
    }
#endif
}
