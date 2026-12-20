using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MaDictee;

// Aucun message de clavier. Les seuls destinataires sont des HWND d'édition
// Unicode dont la classe, le propriétaire et la sélection ont été contrôlés.
internal static class NativeField
{
    [StructLayout(LayoutKind.Sequential)] struct Gui {
        internal int cb,flags;
        internal nint active,focus,capture,menu,move,caret;
        internal Rectangle rect;
    }
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(nint h,out int pid);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(int thread,ref Gui info);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint h,int flag);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(nint h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool IsWindowUnicode(nint h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(nint h,StringBuilder name,int n);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int Style(nint h,int n);
    [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW")] static extern nint Send(nint h,int m,nint w,nint l,uint flags,int timeout,out nint value);
    [DllImport("kernel32.dll")] static extern SafeProcessHandle OpenProcess(uint rights,bool inherit,int id);
    [DllImport("advapi32.dll",SetLastError=true)] static extern bool OpenProcessToken(SafeProcessHandle process,uint access,out SafeAccessTokenHandle token);
    [DllImport("advapi32.dll")] static extern bool GetTokenInformation(SafeAccessTokenHandle token,int info,out int value,int size,out int read);
    [DllImport("user32.dll")] static extern nint OpenInputDesktop(uint f,bool inherit,uint access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(nint desk);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(nint desk,int field,StringBuilder s,int n,out int len);

    internal static bool Desktop(){
        var h=OpenInputDesktop(0,false,1);
        if(h==0)return false;
        try{
            var b=new StringBuilder(128);
            return GetUserObjectInformation(h,2,b,256,out _)&&b.ToString()=="Default";
        }finally{CloseDesktop(h);}
    }
    static string Class(nint h){
        var b=new StringBuilder(128);
        GetClassName(h,b,b.Capacity);
        return b.ToString();
    }
    internal sealed record Identity(nint Root,nint Field,int Pid,int Thread,string Kind,bool Rich,bool Multiline);
    internal sealed record Slice(int Start,int End,int Length,string Left,string Selected,string Right);
    internal static string? ForegroundFamily(){
        var h=GetForegroundWindow();
        if(h==0||GetWindowThreadProcessId(h,out int pid)==0||pid==Environment.ProcessId)return null;
        try{
            using var process=Process.GetProcessById(pid);
            return process.ProcessName.ToLowerInvariant() switch{
                "chrome"=>"chrome","textotheque" or "textothèque"=>"textotheque",_=>"other"
            };
        }catch{return "other";}
    }
    internal static Identity? Current(int chromePid,int chatPid=0)
    {
        if(!Desktop())return null;
        nint root=GetForegroundWindow();
        if(root==0)return null;
        int thread=GetWindowThreadProcessId(root,out int pid);
        if(pid==Environment.ProcessId||thread==0)return null;
        var gui=new Gui{cb=Marshal.SizeOf<Gui>()};
        if(!GetGUIThreadInfo(thread,ref gui)||gui.active!=root||gui.menu!=0||gui.move!=0)return null;
        var field=gui.focus;
        if(field==0||GetAncestor(field,2)!=root||!IsWindowEnabled(field)||!IsWindowVisible(field))return null;
        string type=Class(field),name=Class(root);
        bool chat=chatPid>0&&pid==chatPid&&name=="Chrome_WidgetWin_1";
        bool web=chat||chromePid>0&&pid==chromePid&&name=="Chrome_WidgetWin_1";
        bool note=name=="Notepad",rich=note&&type is "RichEditD2DPT" or "RichEditD2D";
        if(!web){
            if(!rich&&type!="Edit"&&!type.StartsWith("WindowsForms10.EDIT.",StringComparison.OrdinalIgnoreCase))return null;
            int editorThread=GetWindowThreadProcessId(field,out int owner);
            if(editorThread==0||owner!=pid||!IsWindowUnicode(field))return null;
            thread=editorThread;
            if((Style(field,-16)&(0x20|0x800))!=0)return null; // ES_PASSWORD, ES_READONLY
        }
        try{
            using var process=Process.GetProcessById(pid);
            if(process.ProcessName.ToLowerInvariant() is "textotheque" or "textothèque")return null;
            if(note&&!process.ProcessName.Equals("notepad",StringComparison.OrdinalIgnoreCase))return null;
            if(!web&&(process.ProcessName.ToLowerInvariant() is "chrome" or "code" or "windowsterminal" or "conhost" or "powershell" or "pwsh" or "cmd"))return null;
            using var handle=OpenProcess(0x1000,false,pid);
            if(handle.IsInvalid||!OpenProcessToken(handle,8,out var token))return null;
            using(token)if(!GetTokenInformation(token,20,out int elevated,4,out _)||elevated!=0)return null;
        }catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){return null;}
        return new(root,field,pid,thread,chat?"chat":web?"web":note?"notepad":"edit",rich,web||(Style(field,-16)&4)!=0);
    }
    internal static int Message(nint h,int m,int w=0,nint l=0)
    {
        if(Send(h,m,w,l,0x23,180,out var value)==0)throw new TimeoutException();
        return (int)value;
    }
    static (int start,int end) Bounds(nint h)
    {
        int range=Message(h,0xb0);
        if(range==-1)throw new InvalidOperationException();
        return (range&65535,range>>>16);
    }

    // EM_GETLINE ne lit que les lignes visées. Les offsets RichEdit comptent un
    // seul caractère pour une fin de paragraphe, ceux d'Edit en comptent deux.
    internal static Slice Read(Identity target,int? from=null,int? to=null)
    {
        long deadline=Environment.TickCount64+400;
        var h=target.Field;
        if(Message(h,0xd2)!=0)throw new InvalidOperationException(); // EM_GETPASSWORDCHAR
        var bounds=Bounds(h);
        int start=from??bounds.start,end=to??bounds.end;
        int length=Message(h,14),a=Message(h,0xc9,start),b=Message(h,0xc9,end);
        if(a<0||b<a||b-a>16||start<0||end<start||end-start>4096)throw new InvalidOperationException();
        int origin=Message(h,0xbb,a);
        var text=new StringBuilder();
        for(int i=a;i<=b;i++){
            if(Environment.TickCount64>deadline)throw new TimeoutException();
            int index=Message(h,0xbb,i);
            if(index<0)throw new InvalidOperationException();
            if(i!=a){
                int gap=index-origin-text.Length;
                if(gap==1)text.Append('\n');
                else if(gap==2)text.Append("\r\n");
                else if(gap!=0)throw new InvalidOperationException();
            }
            int size=Message(h,0xc1,index);
            if(size<0||size>4096)throw new InvalidOperationException();
            var buffer=Marshal.AllocHGlobal((size+4)*2);
            try{
                Marshal.WriteInt16(buffer,(short)(size+2));
                int n=Message(h,0xc4,i,buffer);
                if(n<size||n>size+2)throw new InvalidOperationException();
                text.Append(Marshal.PtrToStringUni(buffer,size));
            }finally{Marshal.FreeHGlobal(buffer);}
        }
        if(Environment.TickCount64>deadline)throw new TimeoutException();
        if(origin<0||origin>start||end-origin>text.Length||Bounds(h)!=bounds)throw new InvalidOperationException();
        string value=text.ToString();
        var left=value[..(start-origin)];
        var right=value[(end-origin)..];
        return new(start,end,length,left.Length>40?left[^40..]:left,value[(start-origin)..(end-origin)],right[..Math.Min(right.Length,40)]);
    }
    internal static void Replace(Identity target,string fragment)
    {
        var h=target.Field;
        var p=Marshal.StringToHGlobalUni(fragment.Replace("\n","\r\n"));
        try{Message(h,0xc2,1,p);}
        finally{Marshal.FreeHGlobal(p);}
    }
    internal static bool At(Identity target,int start,int end)=>Bounds(target.Field)==(start,end);
}
