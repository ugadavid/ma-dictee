using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace MaDictee;

// Marque publique aléatoire du lancement, indépendante du secret WebSocket.
// Chrome peut transférer --app à un processus existant du profil dédié.
internal sealed class CompanionWindow(Action<object> reply,Diagnostics trace,Action<nint>? minimizeTest=null)
{
    delegate bool Visit(nint window,nint arg);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visit visit,nint arg);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(nint h,StringBuilder title,int max);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(nint h,StringBuilder name,int max);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(nint h,out int pid);
    [DllImport("user32.dll")] internal static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] internal static extern bool ShowWindowAsync(nint h,int command);
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern int GetDpiForWindow(nint h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,int flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Rectangle bounds);

    internal static Size Measure(nint h){
        GetWindowRect(h,out var r);
        return new(r.Width-r.X,r.Height-r.Y);
    }
    internal static nint Find(string marker,string browser)
    {
        if(marker.Length!=16)return 0;
        List<nint> matches=[];
        EnumWindows((h,_)=>{
            if(!IsWindowVisible(h))return true;
            StringBuilder title=new(256);
            GetWindowText(h,title,title.Capacity);
            if(title.ToString()!="Alpes · "+marker)return true;
            StringBuilder name=new(64);
            GetClassName(h,name,name.Capacity);
            if(name.ToString()!="Chrome_WidgetWin_1")return true;
            GetWindowThreadProcessId(h,out int pid);
            try{
                using var process=Process.GetProcessById(pid);
                if(string.Equals(process.MainModule?.FileName,browser,StringComparison.OrdinalIgnoreCase))matches.Add(h);
            }
            catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){}
            return true;
        },0);
        return matches.Count==1?matches[0]:0;
    }

    string marker="",browser="",state="off";
    int version;
    bool recalled;
    internal nint Handle {get;private set;}
    internal string Result {get;private set;}="";
    internal string Prepare(string path,string url)
    {
        browser=path;
        marker=Guid.NewGuid().ToString("N")[..16];
        return url+":"+marker;
    }
    internal void Update(string status,bool recall=false)
    {
        if(!recall&&status==state)return;
        state=status;
        version++;
        if(status is "off" or "linking" or "disconnected" or "unavailable" or "uncertain"){
            Handle=0;marker="";recalled=false;Result="";
        }
        if(recall)recalled=true;
        if(marker==""||status=="grant"){
            if(recall)reply(new{kind="companion",state="missing"});
            return;
        }
        _=Apply(version,recall);
    }
    internal void Recall()=>Update(state,true);

    async Task Apply(int generation,bool recall)
    {
        bool ready=state=="ready",minimize=ready&&!recalled;
        nint h=0;
        for(int i=0;i<24;i++){
            if(version!=generation)return;
            h=Find(marker,browser);
            if(h!=0)break;
            await Task.Delay(55);
        }
        if(version!=generation)return;
        void Finish(string result){
            var id=trace.Start("companion");
            trace.Record(id,"window",result);
            Result=result;
            trace.Record(id,"finish",result=="manual"?"mismatch":"verified",cause:result=="manual"?"window_unverified":"none");
            reply(new{kind="companion",state=result});
        }
        if(h==0||Handle!=0&&Handle!=h){Finish("manual");return;}
        Handle=h;
        int dpi=GetDpiForWindow(h);
        if(dpi<=0){Finish("manual");return;}
        if(!minimize&&IsIconic(h)){
            ShowWindowAsync(h,recall?9:4);
            await Task.Delay(120);
        }
        if(version!=generation)return;
        if(Find(marker,browser)!=h){Finish("manual");return;}
        if(!IsIconic(h)){
            int w=(ready?320:520)*dpi/96, height=(ready?180:380)*dpi/96;
            SetWindowPos(h,0,0,0,w,height,0x4016); // asynchrone, sans déplacement, activation ni changement de plan
        }
        if(minimize&&!IsIconic(h)){
            if(minimizeTest!=null)minimizeTest(h);
            else ShowWindowAsync(h,GetForegroundWindow()==h?6:7);
        }
        if(recall)SetForegroundWindow(h);
        for(int i=0;i<14;i++){
            await Task.Delay(65);
            if(version!=generation)return;
            if(Find(marker,browser)!=h){Finish("manual");return;}
            if(IsIconic(h)==minimize&&IsWindowVisible(h)&&
               (minimize||Measure(h).Height>=(ready?180:380)*dpi/96)){
                Finish(minimize?"minimized":"visible");
                return;
            }
        }
        Finish("manual");
    }
}
