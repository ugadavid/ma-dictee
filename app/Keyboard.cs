using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using Microsoft.Win32.SafeHandles;
using static System.Windows.Automation.Text.TextPatternRangeEndpoint;

namespace MaDictee;

// La frappe et les contrôles de premier plan sont distincts des lectures UIA.
// Les appels aux fournisseurs d'accessibilité s'exécutent hors de la boucle UI.
internal static class Keyboard
{
    [StructLayout(LayoutKind.Sequential)] struct Gui {
        internal int cb,flags;
        internal nint active,focus,capture,menu,move,caret;
        internal Rectangle rect;
    }
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(nint h,out int pid);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(int thread,ref Gui info);
    [DllImport("user32.dll")] internal static extern nint GetAncestor(nint h,int flag);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(nint h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(nint h,StringBuilder name,int n);
    [DllImport("kernel32.dll")] static extern SafeProcessHandle OpenProcess(uint rights,bool inherit,int id);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(SafeProcessHandle process,uint access,out SafeAccessTokenHandle token);
    [DllImport("advapi32.dll")] static extern bool GetTokenInformation(SafeAccessTokenHandle token,int info,out int value,int size,out int read);
    [DllImport("user32.dll")] static extern nint OpenInputDesktop(uint f,bool inherit,uint access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(nint desk);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(nint desk,int flag,StringBuilder s,int n,out int len);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern uint SendInput(uint count,Input[] inputs,int size);

    // L'union INPUT contient aussi MOUSEINPUT (la plus grande variante).
    [StructLayout(LayoutKind.Sequential)] struct Mouse { public int x,y,data,flags,time;public nuint extra; }
    [StructLayout(LayoutKind.Sequential)] struct Key { public ushort virtualKey,scan;public uint flags,time;public nuint extra; }
    [StructLayout(LayoutKind.Explicit)] struct Payload {
        [FieldOffset(0)] public Mouse mouse;
        [FieldOffset(0)] public Key key;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct Input {
        uint type;
        Payload payload;
        internal Input(char c,bool up){type=1;payload.key=new(){scan=c,flags=up?6u:4u};}
    }
    internal static Input[]? Prepare(string fragment){
        if(fragment.Length is 0 or >4096)return null;
        var batch=new Input[fragment.Length*2];
        for(int i=0;i<fragment.Length;i++){
            char c=fragment[i];
            if(char.IsControl(c)||c is '\u2028' or '\u2029'||
               char.IsHighSurrogate(c)&&!char.IsSurrogatePair(fragment,i)||
               char.IsLowSurrogate(c)&&(i==0||!char.IsHighSurrogate(fragment[i-1])))return null;
            batch[2*i]=new(c,false);
            batch[2*i+1]=new(c,true);
        }
        return batch;
    }
    internal static Input[][] Batches(string text,int width){
        var at=System.Globalization.StringInfo.ParseCombiningCharacters(text);
        var parts=new List<Input[]>();
        for(int i=0;i<at.Length;i+=width){
            var end=i+width<at.Length?at[i+width]:text.Length;
            parts.Add(Prepare(text[at[i]..end])!);
        }
        return parts.ToArray();
    }
    internal static bool Escape()=>GetAsyncKeyState(27)<0;
    internal static bool Modifiers()=>GetAsyncKeyState(16)<0||GetAsyncKeyState(17)<0||
        GetAsyncKeyState(18)<0||GetAsyncKeyState(91)<0||GetAsyncKeyState(92)<0;
    internal static uint Send(Input[] batch)=>SendInput((uint)batch.Length,batch,Marshal.SizeOf<Input>());
    internal static bool Desktop(){
        var h=OpenInputDesktop(0,false,1);
        if(h==0)return false;
        try{
            var b=new StringBuilder(128);
            return GetUserObjectInformation(h,2,b,256,out _)&&b.ToString()=="Default";
        }finally{CloseDesktop(h);}
    }
    internal sealed record Focus(nint Root,nint Field,int Pid,int Thread);
    internal static Focus? Current(){
        if(!Desktop())return null;
        var root=GetForegroundWindow();
        int thread=GetWindowThreadProcessId(root,out int pid);
        if(root==0||thread==0||pid==Environment.ProcessId)return null;
        var gui=new Gui{cb=Marshal.SizeOf<Gui>()};
        if(!GetGUIThreadInfo(thread,ref gui)||gui.active!=root||gui.menu!=0||gui.move!=0)return null;
        var field=gui.focus;
        if(field==0||GetAncestor(field,2)!=root||!IsWindowEnabled(field)||!IsWindowVisible(field))return null;
        if(GetWindowThreadProcessId(field,out int owner)==0||owner!=pid)return null;
        return new(root,field,pid,thread);
    }

    static bool Safe(Focus t){
        using var p=Process.GetProcessById(t.Pid);
        if(p.ProcessName.ToLowerInvariant() is "madictee" or "cmd" or "powershell" or "pwsh" or "conhost" or
           "openconsole" or "windowsterminal" or "mintty" or "credentialuibroker" or "consent")return false;
        var name=new StringBuilder(128);
        if(GetClassName(t.Root,name,128)==0||name.ToString() is "ConsoleWindowClass" or "CASCADIA_HOSTING_WINDOW_CLASS")return false;
        using var h=OpenProcess(0x1000,false,t.Pid);
        if(h.IsInvalid||!OpenProcessToken(h,8,out var token))return false;
        using(token)return GetTokenInformation(token,20,out int elevated,4,out _)&&elevated==0;
    }

    internal static Rectangle? Caret(Focus t){
        var info=new Gui{cb=Marshal.SizeOf<Gui>()};
        return GetGUIThreadInfo(t.Thread,ref info)&&info.caret==t.Field?info.rect:null;
    }
    internal sealed record Slice(string Left,string Selection,string Right,bool Selected);
    internal sealed record Target(Focus Focus,string Id,Slice? Area,TextPatternRange? Range,Rectangle? Cursor=null){
        internal bool Same(Target other){
            if(Focus!=other.Focus||Id!=other.Id||Area!=other.Area)return false;
            if(Range==null||other.Range==null)return Range==other.Range&&Cursor!=null&&Cursor==other.Cursor;
            return Range.CompareEndpoints(Start,other.Range,Start)==0&&Range.CompareEndpoints(End,other.Range,End)==0;
        }
    }
    internal sealed class Refusal(string reason):Exception(reason);
    static string Around(TextPatternRange range,TextPatternRange bounds,bool left,int count){
        var r=range.Clone();
        r.MoveEndpointByRange(left?End:Start,range,left?Start:End);
        r.MoveEndpointByUnit(left?Start:End,TextUnit.Character,left?-count:count);
        // Certains fournisseurs continuent dans la page au-delà du champ.
        if(r.CompareEndpoints(Start,bounds,Start)<0)r.MoveEndpointByRange(Start,bounds,Start);
        if(r.CompareEndpoints(End,bounds,End)>0)r.MoveEndpointByRange(End,bounds,End);
        return r.GetText(2*count+2);
    }
    internal static Target Read(Focus t,int before=20){
        if(Current()!=t||!Safe(t))throw new Refusal("unsafe");
        var el=AutomationElement.FocusedElement??throw new Refusal("no_focus");
        var c=el.Current;
        if(c.ProcessId!=t.Pid||!c.IsEnabled||!c.HasKeyboardFocus||c.IsOffscreen)throw new Refusal("focus");
        if(c.IsPassword)throw new Refusal("protected");
        if(c.ControlType!=ControlType.Edit&&c.ControlType!=ControlType.Document)throw new Refusal("not_editor");
        string id=string.Join(".",el.GetRuntimeId());
        if(id.Length==0)throw new Refusal("identity");
        var walker=TreeWalker.ControlViewWalker;
        var parent=el;
        for(int n=0;n<16&&parent!=null;n++){
            if(parent.Current.ControlType==ControlType.Document){
                id+="/"+string.Join(".",parent.GetRuntimeId());break;
            }
            if(parent.Current.NativeWindowHandle==t.Root)break;
            parent=walker.GetParent(parent);
        }
        var value=el.TryGetCurrentPattern(ValuePattern.Pattern,out var v)?(ValuePattern)v:null;
        if(value?.Current.IsReadOnly==true)throw new Refusal("readonly");
        if(!el.TryGetCurrentPattern(TextPattern.Pattern,out var p)){
            if(value==null||c.ControlType!=ControlType.Edit)throw new Refusal("ambiguous");
            return new(t,id,null,null,Caret(t)??throw new Refusal("caret"));
        }
        var text=(TextPattern)p;
        var ranges=text.GetSelection();
        if(ranges.Length!=1)throw new Refusal("selection");
        var r=ranges[0];
        var ro=r.GetAttributeValue(TextPattern.IsReadOnlyAttribute);
        if(ro is true||ro is not false&&value==null)throw new Refusal("readonly");
        var selected=r.CompareEndpoints(Start,r,End)!=0;
        var bounds=text.DocumentRange;
        if(r.CompareEndpoints(Start,bounds,Start)<0)throw new Refusal("bounds");
        if(r.CompareEndpoints(End,bounds,End)>0){
            // Fin logique d'un éditeur riche : certains fournisseurs placent le
            // curseur sur la frontière suivante. Refuser tout intervalle de texte.
            if(selected||c.ControlType!=ControlType.Edit)throw new Refusal("bounds");
            var gap=bounds.Clone();
            gap.MoveEndpointByRange(Start,bounds,End);
            gap.MoveEndpointByRange(End,r,Start);
            if(gap.GetText(1)!="")throw new Refusal("bounds");
            r=bounds.Clone();
            r.MoveEndpointByRange(Start,bounds,End);
        }
        var area=new Slice(Around(r,bounds,true,before),selected?r.GetText(40):"",Around(r,bounds,false,20),selected);
        if(Current()!=t)throw new Refusal("changed");
        return new(t,id,area,r);
    }

    internal static string Verify(Target initial,string fragment){
        if(initial.Area is not {} a||initial.Range==null)return "unknown";
        if(Current()!=initial.Focus)return "unknown";
        var now=Read(initial.Focus,fragment.Length+20);
        if(now.Id!=initial.Id||now.Area is not {} b)return "unknown";
        if(b==a&&!b.Left.EndsWith(a.Left+fragment,StringComparison.Ordinal))return "pending";
        if(b.Selected||b.Right!=a.Right)return "mismatch";
        var expected=a.Left+fragment;
        if(!b.Left.EndsWith(expected,StringComparison.Ordinal))
            return expected.StartsWith(b.Left,StringComparison.Ordinal)?"pending":"mismatch";
        return "verified";
    }
}
