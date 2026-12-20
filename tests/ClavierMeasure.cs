#if CLAVIER
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using MaDictee;

internal static partial class Checks
{
    static readonly Dictionary<string,string> corpus=new(){
        ["ville"]="Grenoble",["alias"]="Coucou mon GPTouille<3",["initiale"]="Coucou",
        ["montagnes"]="Les montagnes de Grenoble sont couvertes de neige.",
        ["unicode"]=Literal,["compose"]="rééé e\u0301 🐺 ❤️ 👩🏽‍💻 l’été 12,50 €",
        ["long"]=string.Concat(Enumerable.Repeat("Été à Grenoble ! ",55))
    };
    static int Measure(string[] args){
        if(args is ["--measure","field",var ready]){
            using var field=new Form{Text="Ma Dictée · train fictif",Width=680,Height=350,TopMost=true,
                StartPosition=FormStartPosition.Manual,Location=new Point(50,80)};
            var input=new TextBox{Multiline=true,Width=630,Height=212,Left=10,Top=15,Text=Note.Train};
            var next=new TextBox{Width=580,Left=10,Top=235,Text="Voisin"};
            field.Controls.AddRange([input,next]);
            field.Shown+=async (_,_)=>{
                await ShowField(field);
                input.Focus();
                field.Tag=true;
                File.WriteAllText(ready,$"{field.Handle} {input.Handle} {next.Handle}");
            };
            using var timer=new System.Windows.Forms.Timer{Interval=500};
            timer.Tick+=(_,_)=>{if(field.Tag!=null&&!File.Exists(ready))field.Close();};
            timer.Start();
            Application.Run(field);
            return 0;
        }
        if(args.Length<5||args[1] is not ("note" or "forms"))return 2;
        Output=Directory.CreateDirectory(Path.GetFullPath("obj/run-"+Guid.NewGuid())).FullName;
        int result=2;
        using var runner=new Form{Text="Ma Dictée · mesures",ShowInTaskbar=false,Width=300,Height=100};
        runner.Shown+=async (_,_)=>{
            await ShowField(runner);
            runner.TopMost=false;
            try{result=await Series(args);}
            catch(Exception e){Console.Error.WriteLine(e);}
            finally{runner.Close();}
        };
        Application.Run(runner);
        return result;
    }

    static async Task<int> Series(string[] args){
        bool form=args[1]=="forms";
        string ready=Path.Join(Output,"ready");
        using var child=form?Process.Start(new ProcessStartInfo(Environment.ProcessPath!){
            UseShellExecute=false,ArgumentList={"--measure","field",ready}}):null;
        try{
            nint root,h,neighbor=0;
            if(form){
                for(int i=0;i<60&&!File.Exists(ready);i++)await Task.Delay(100);
                var handles=File.ReadAllText(ready).Split().Select(nint.Parse).ToArray();
                (root,h,neighbor)=(handles[0],handles[1],handles[2]);
                await Task.Delay(750);
                if(Keyboard.GetForegroundWindow()!=root)await ForegroundField(root);
            }else (root,h)=await Note.Launch();
            await Task.Delay(950);
            var focus=Keyboard.Current()??throw new Exception("Premier plan absent");
            if(focus.Root!=root||focus.Field!=h||Note.Read(h)!=Note.Train)throw new Exception("Témoin non confirmé");
            using var trace=new Diagnostics(Path.Join(Output,"Logs"),"test");
            using var panel=new FloatingPanel();
            TaskCompletionSource<string> done=new();
            void Reply(object payload){
                var data=JsonSerializer.SerializeToElement(payload);
                var kind=data.GetProperty("kind").GetString();
                if(kind=="aim")done.TrySetResult(data.GetProperty("ok").GetBoolean()?"ready":"refused");
                if(kind=="effect")done.TrySetResult(data.GetProperty("result").GetString()!);
            }
            using var direct=new Direct(Reply,trace,panel);
            direct.Enable(true);
            if(args[2]!="default"){
                // Le témoin historique n'expose aucun réglage.
                var option=typeof(Direct).GetField("SizeForTest",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                if(option==null)throw new ArgumentException();
                option.SetValue(direct,int.Parse(args[2]));
            }
            string csv=Path.GetFullPath(args[4]+".csv");
            using var log=new StreamWriter(csv,false,new UTF8Encoding(false)){AutoFlush=true};
            log.WriteLine("cible,strategie,cas,n,unites,verdict,exact,curseur,voisin,presse_papiers,suivante,annulations,ecart_debut,ecart_fin,premiere_ms,stable_ms,verdict_ms,evenements");
            int misses=0;
            for(int n=1;n<=int.Parse(args[3]);n++)
            foreach(var (name,value) in corpus){
                if(args.Length>5&&!args.Skip(5).Contains(name))continue;
                void Guard(){
                    if(Keyboard.Current()!=focus||Keyboard.Modifiers())throw new Exception("Cible ou touches modifiées");
                }
                Guard();
                if(Note.Read(h)!=Note.Train)throw new Exception("État initial");
                Note.SendMessage(h,0xb1,18,14);
                await Task.Delay(105);
                Guard();
                if(Note.SendMessage(h,0xb0,0,0)!=0x12000e)throw new Exception("Sélection");
                uint clip=GetClipboardSequenceNumber();
                var id=trace.Start("take");
                done=new(TaskCreationOptions.RunContinuationsAsynchronously);
                direct.Aim(id);
                var status=await done.Task.WaitAsync(TimeSpan.FromSeconds(5));
                var timer=Stopwatch.StartNew();
                string previous=Note.Train;
                long first=-1,last=-1,events=0;
                void Poll(){
                    if(Keyboard.Current()!=focus)return;
                    var text=Note.Read(h);
                    if(text==previous)return;
                    last=timer.ElapsedMilliseconds;
                    if(first<0)first=last;
                    previous=text;
                }
                using var poll=new System.Windows.Forms.Timer{Interval=12};
                direct.Transmit=batch=>{var k=Keyboard.Send(batch);events+=k;return k;};
                if(status=="ready"){
                    done=new(TaskCreationOptions.RunContinuationsAsynchronously);
                    poll.Tick+=(_,_)=>Poll();
                    poll.Start();
                    direct.Apply(id,value,0);
                    status=await done.Task.WaitAsync(TimeSpan.FromSeconds(145));
                }
                long elapsed=timer.ElapsedMilliseconds;
                trace.Record(id,"finish",status);
                direct.Cancel(id);
                if(value.Length>200&&status!="verified")await Task.Delay(12000);
                else await Task.Delay(320);
                poll.Stop();
                Guard();Poll();
                var actual=Note.Read(h);
                var expected=Note.Train.Replace("Lyon",value);
                int pos=value.Length+14;
                bool exact=actual==expected,caret=Note.SendMessage(h,0xb0,0,0)==pos*65537;
                var diff=Enumerable.Range(0,Math.Max(expected.Length,actual.Length))
                    .Where(i=>i>=actual.Length||i>=expected.Length||expected[i]!=actual[i]).ToArray();
                bool next=false;
                if(exact&&caret){
                    Guard();
                    Keyboard.Send(Keyboard.Prepare("x")!);
                    await Task.Delay(155);
                    next=Note.Read(h)==expected.Insert(pos,"x")&&Note.SendMessage(h,0xb0,0,0)==(pos+1)*65537;
                }
                int undo=0;
                while(Note.Read(h)!=Note.Train&&undo<1200){
                    Guard();
                    if(Note.SendMessage(h,0xc7,0,0)==0)break;
                    undo++;
                    await Task.Delay(8);
                }
                if(Note.Read(h)!=Note.Train)undo=-1;
                bool safe=!form||Note.Read(neighbor)=="Voisin",unchanged=clip==GetClipboardSequenceNumber();
                string row=string.Join(",",args[1],args[2],name,n,value.Length,status,exact,caret,safe,unchanged,next,undo,
                    diff.FirstOrDefault(-1),diff.LastOrDefault(-1),first,last,elapsed,events);
                Console.WriteLine(row);log.WriteLine(row);
                if(!safe||!unchanged||!exact||!caret||!next||status!="verified"||undo<1)misses++;
                if(!safe)throw new Exception("Voisin modifié");
                if(undo<0){
                    Guard();
                    // Seul le banc peut réinitialiser son fichier jetable identifié.
                    if(!form){
                        var title=new StringBuilder(256);
                        Note.GetWindowText(root,title,title.Capacity);
                        if(!Directory.GetFiles(Output,"MD003-*.txt").Any(f=>title.ToString().Contains(Path.GetFileNameWithoutExtension(f))))throw new Exception("Document inconnu");
                    }
                    Note.SendMessage(h,12,0,Note.Train);
                    await Task.Delay(210);
                }
            }
            return misses==0?0:1;
        }finally{
            if(child!=null){File.Delete(ready);await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(4));}
        }
    }
}
#endif
