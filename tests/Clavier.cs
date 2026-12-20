#if CLAVIER
using System.Diagnostics;
using System.Runtime.InteropServices;
using MaDictee;

internal static partial class Checks
{
    const string Before="Coucou ! On se retrouve à Lyon demain.";
    const string Literal="L’été à Grenoble ! 12,50 € · Coucou mon GPTouille<3 ❤️ 🐺 <b> envoyer";
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    static void Check(bool ok,string detail){
        if(!ok)throw new Exception(detail);
        Console.WriteLine("OK "+detail);
    }
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint root);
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
    [DllImport("user32.dll")] static extern bool ShowWindow(nint h,int cmd);
    static async Task ShowField(Form field){
        await Task.Delay(180);
        ShowWindow(field.Handle,9);
        field.TopMost=true;
        field.BringToFront();
        field.Activate();
    }
    static async Task ForegroundField(nint h){
        if(SetForegroundWindow(h))return;
        for(int i=0;i<120;i++){
            if(Keyboard.GetForegroundWindow()==h)return;
            foreach(var pt in new[]{new Point(340,175),new Point(600,180),new Point(600,225),new Point(130,192)}){
                if(Keyboard.GetAncestor(WindowFromPoint(pt),2)!=h)continue;
                await ClickOwn(h,pt);
                return;
            }
            await Task.Delay(200);
        }
        throw new Exception("Point masqué");
    }
    static async Task Activate(Process p){
        p.Refresh();
        var h=p.MainWindowHandle;
        if(h==0)throw new Exception("Témoin absent");
        await ForegroundField(h);
        await Task.Delay(200);
    }
    static string folder="";
    [STAThread] static int Main(string[] args){
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        if(args is ["--field",var output]){
            folder=output;
            using var form=new Form{Text="Ma Dictée · champ fictif",Width=740,Height=350,TopMost=true,StartPosition=FormStartPosition.Manual,Location=new Point(80,100)};
            var input=new TextBox{Multiline=true,Width=660,Height=90,Left=20,Top=15,Text=Before};
            var neighbor=new TextBox{Top=106,Left=20,Width=480,Text="Témoin"};
            var password=new TextBox{Top=151,Left=20,Width=480,UseSystemPasswordChar=true};
            var locked=new TextBox{Top=197,Left=20,Width=480,ReadOnly=true};
            form.Controls.AddRange([input,neighbor,password,locked]);
            long start=Environment.TickCount64;
            string command="",previous="";
            int changes=0;
            long rewrite=0;
            input.KeyPress+=(_,e)=>{if(command.StartsWith("ignore:"))e.Handled=true;};
            input.TextChanged+=(_,_)=>{
                changes++;
                if(command.StartsWith("rewrite:")&&input.Text!=Before)rewrite=Environment.TickCount64+180;
            };
            using var timer=new System.Windows.Forms.Timer{Interval=18};
            timer.Tick+=(_,_)=>{
                if(form.IsDisposed||form.Disposing)return;
                if(Environment.TickCount64-start>240000){form.Close();return;}
                var path=Path.Join(folder,"command");
                try{if(File.Exists(path))command=File.ReadAllText(path);}catch(IOException){return;}
                if(command!=previous){
                    previous=command;
                    switch(command.Split(':')[0]){
                        case "end":timer.Stop();form.Close();return;
                        case "password":password.Focus();break;
                        case "readonly":locked.Focus();break;
                        case "reset":form.Activate();input.Text=Before;input.Focus();input.Select(Before.IndexOf("Lyon",StringComparison.Ordinal)+4,-4);changes=0;break;
                        case "away":neighbor.Focus();break;
                        case "concurrent":input.SelectedText="x";break;
                        case "move":input.Select(0,0);break;
                        case "round":neighbor.Focus();input.Focus();break;
                        case "undo":input.Undo();break;
                    }
                }
                if(rewrite!=0&&Environment.TickCount64>rewrite){rewrite=0;input.Text=Before;}
                var tmp=Path.Join(folder,"next");
                File.WriteAllText(tmp,string.Join("\n",command,input.Text,input.SelectionStart,input.SelectionLength,neighbor.Text,changes));
                try{File.Move(tmp,Path.Join(folder,"observed"),true);}catch(IOException){}
            };
            form.Shown+=async (_,_)=>{await ShowField(form);timer.Start();};
            Application.Run(form);return 0;
        }
        try{
            if(args.Length>0&&args[0]=="--measure")return Measure(args);
            if(args is ["--restart"]){
                int first=Run("save");
                if(first!=0)return first;
                Thread.Sleep(900);
                return Run("resume");
            }
            if(args is ["--scene", "startup" or "board" or "tail" or "positive" or "ville" or "whisper" or "chrome" or "manual"])return Run(args[1]);
            return 2;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static async Task<string[]> Data(){
        for(int i=0;i<60;i++){
            try{return await File.ReadAllLinesAsync(Path.Join(folder,"observed"));}
            catch(IOException){await Task.Delay(20);}
        }
        throw new TimeoutException();
    }
    static async Task Order(string action){
        var label=action+":"+Guid.NewGuid();
        var tmp=Path.Join(folder,"tmp");
        File.WriteAllText(tmp,label);File.Move(tmp,Path.Join(folder,"command"),true);
        if(action=="end")return;
        for(int i=0;i<60;i++){
            if((await Data())[0]==label){await Task.Delay(160);return;}
            await Task.Delay(30);
        }
        throw new TimeoutException();
    }
    static Process Board(){
        folder=Directory.CreateDirectory(Path.GetFullPath("obj/field-"+Guid.NewGuid())).FullName;
        var info=new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false};
        info.ArgumentList.Add("--field");info.ArgumentList.Add(folder);
        return Process.Start(info)!;
    }
}
#endif
