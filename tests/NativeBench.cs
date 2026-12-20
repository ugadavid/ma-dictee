using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using MaDictee;

internal static partial class Program
{
    static class Note
    {
        [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(nint h);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int GetWindowText(nint h,StringBuilder s,int n);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int GetClassName(nint h,StringBuilder s,int n);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern nint SendMessage(nint h,int m,nint w,nint l);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern nint SendMessage(nint h,int m,nint w,string s);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern nint SendMessage(nint h,int m,nint w,StringBuilder s);
        [DllImport("user32.dll")] internal static extern int GetWindowThreadProcessId(nint h,out int pid);
        [DllImport("user32.dll")] internal static extern bool GetGUIThreadInfo(int thread,ref Info info);
        [StructLayout(LayoutKind.Sequential)] internal struct Info {
            internal int cb,flags;
            internal nint active,focus,capture,menu,move,caret;
            internal Rectangle rect;
        }
        internal static nint Focus(nint root){
            var i=new Info{cb=Marshal.SizeOf<Info>()};
            return GetGUIThreadInfo(GetWindowThreadProcessId(root,out _),ref i)?i.focus:0;
        }
        internal static string Class(nint h){
            var b=new StringBuilder(160);GetClassName(h,b,b.Capacity);return b.ToString();
        }
        internal static string Read(nint h){
            var b=new StringBuilder(4096);
            SendMessage(h,13,b.Capacity,b);
            return b.ToString().Replace("\r\n","\n").Replace("\r","\n");
        }
        internal const string Train="Le train pour Lyon part demain.";
        internal static async Task<(nint root,nint field)> Launch()
        {
            string tag="MD003-"+Guid.NewGuid().ToString("N")[..10];
            string file=Path.Join(Output,tag+".txt");
            File.WriteAllText(file,Train);
            var psi=new ProcessStartInfo(Path.Join(Environment.SystemDirectory,"notepad.exe")){UseShellExecute=false};
            psi.ArgumentList.Add(file);
            using var child=Process.Start(psi)!;
            for(int i=0;i<80;i++){
                await Task.Delay(100);
                child.Refresh();
                var root=GetForegroundWindow();
                if(root==0&&!child.HasExited)root=child.MainWindowHandle;
                if(root==0||Class(root)!="Notepad")continue;
                var title=new StringBuilder(256);
                GetWindowText(root,title,title.Capacity);
                if(!title.ToString().Contains(tag))continue;
                var field=Focus(root);
                if(field==0)continue;
                Console.WriteLine($"Notepad · classe {Class(field)} · enfant initial={!child.HasExited&&child.MainWindowHandle==root} · premier plan={root==GetForegroundWindow()}");
                if(Class(field) is not ("Edit" or "RichEditD2DPT" or "RichEditD2D"))continue;
                if(Read(field)==Train)return(root,field);
            }
            throw new Exception($"Document jetable indisponible · lanceur sorti={child.HasExited}");
        }
        internal static async Task Fixed()
        {
            var (root,h)=await Launch();
            if(GetForegroundWindow()!=root||Focus(root)!=h)throw new Exception("Premier plan absent");
            SendMessage(h,0xb1,18,14);
            var t=GetWindowThreadProcessId(root,out var p);
            var u=GetWindowThreadProcessId(h,out var q);
            var gui=new Info{cb=Marshal.SizeOf<Info>()};
            GetGUIThreadInfo(t,ref gui);
            Console.WriteLine($"Bureau={NativeField.Desktop()} même propriétaire={p==q} thread={t==u} actif={gui.active==root} classe={Class(h)}");
            var destination=NativeField.Current(0)??throw new Exception("Protection ou identité refusée");
            var snapshot=NativeField.Read(destination);
            Require(snapshot.Left=="Le train pour "&&snapshot.Selected=="Lyon"&&snapshot.Right==" part demain.","Contexte au départ");
            Console.WriteLine($"Sélection {SendMessage(h,0xb0,0,0):X} longueur {SendMessage(h,14,0,0)}");
            if(Read(h)!=Train||GetForegroundWindow()!=root||Focus(root)!=h)throw new Exception("Cible changée");
            NativeField.Replace(destination,"Grenoble");
            await Task.Delay(150);
            Require(Read(h)=="Le train pour Grenoble part demain."&&SendMessage(h,0xb0,0,0)==0x160016,"Phrase fixe externe et curseur");
            Require(NativeField.Read(destination,14,22).Selected=="Grenoble","Fragment relu");
            SendMessage(h,0xc7,0,0);
            Require(Read(h)==Train,"Annulation native");
            // Le document de test est revenu à son état initial.
        }
    }
}
