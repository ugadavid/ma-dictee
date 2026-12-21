#if CLAVIER
using System.Runtime.InteropServices;
using MaDictee;

internal static partial class Checks
{
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    static void Check(bool ok,string detail){
        if(!ok)throw new Exception(detail);
        Console.WriteLine("OK "+detail);
    }
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint x,uint y,uint data,nuint extra);
    static async Task ClickOwn(nint root,Point point){
        var old=Cursor.Position;
        if(Keyboard.GetAncestor(WindowFromPoint(point),2)!=root)throw new Exception("Point masqué "+point);
        Cursor.Position=point;
        await Task.Delay(60);
        if(Cursor.Position!=point||Keyboard.GetAncestor(WindowFromPoint(point),2)!=root)throw new Exception("Point perdu");
        mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);
        await Task.Delay(135);
        if(Cursor.Position==point)Cursor.Position=old;
    }
    [STAThread] static int Main(string[] args){
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        try{
            if(args is ["--restart"]){
                int first=Run("save");
                if(first!=0)return first;
                Thread.Sleep(900);
                return Run("resume");
            }
            if(args is ["--scene","help" or "seed" or "upgrade" or "startup" or "note" or "whisper" or "chrome" or "browser" or "fault" or "rich"])return Run(args[1]);
            return 2;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
#endif
