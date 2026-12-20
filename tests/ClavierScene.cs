#if CLAVIER
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using NAudio.Wave;
using MaDictee;
using System.Windows.Automation;

internal static partial class Checks
{
    sealed class Sample(bool shortWord) : IAudio{
        Action<bool>? stop;
        System.Threading.Timer? silence;
        public void Start(AudioFrame receive,Action<bool> done,CancellationToken cancel){
            using var sound=new WaveFileReader(Path.GetFullPath(shortWord?"../samples/ville.wav":"../samples/grenoble.wav"));
            if(sound.WaveFormat.SampleRate!=16000||sound.WaveFormat.BitsPerSample!=16||sound.WaveFormat.Channels!=1)
                throw new InvalidDataException();
            byte[] data=new byte[sound.Length];
            sound.ReadExactly(data);
            receive(MemoryMarshal.Cast<byte,short>(data));
            stop=done;
            // Une source continue émet aussi pendant les pauses de l'opérateur.
            short[] zeros=new short[1600];
            silence=new(_=>receive(zeros),null,100,100);
        }
        public void Stop(){Dispose();stop?.Invoke(true);}
        public void Dispose()=>silence?.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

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

    }
    static string Output="";
    static string words="Grenoble";
    sealed class Decoder : IDecoder{
        public Task<string> Decode(float[] data,CancellationToken cancel)=>Task.FromResult(words);
        public void Dispose(){}
    }
    static void ChromeSample(ProcessStartInfo start){
        string path=Path.Join(Output,"voix.wav");
        using var r=new WaveFileReader(Path.GetFullPath("../samples/ville.wav"));
        using var w=new WaveFileWriter(path,r.WaveFormat);
        w.Write(new byte[r.WaveFormat.AverageBytesPerSecond*8/10]);
        r.CopyTo(w);
        start.ArgumentList.Add("--use-fake-device-for-media-stream");
        start.ArgumentList.Add("--use-file-for-fake-audio-capture="+path+"%noloop");
        start.ArgumentList.Add("--use-fake-ui-for-media-stream");
    }
    static Studio main=null!;
    static Task<string> Js(string js)=>main.View.ExecuteScriptAsync(js);
    static async Task Shot(string name,bool panel=true){
        await Task.Delay(150);
        using var f=File.Create(Path.Join(Output,name+".png"));
        await (panel?main.Panel.View:main.View).CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
    }
    static async Task Wait(string expr,int ms=6000){
        long start=Environment.TickCount64;
        while(Environment.TickCount64-start<ms){
            if(main.View.CoreWebView2!=null&&await Js(expr)=="true")return;
            await Task.Delay(45);
        }
        throw new TimeoutException(expr);
    }
    static async Task Click(string expr="mMic"){
        int[] xy=JsonSerializer.Deserialize<int[]>(await Js("(()=>{const r=("+expr+").getBoundingClientRect();return [Math.round(r.x+r.width/2),Math.round(r.y+r.height/2)]})()"))!;
        await ClickOwn(main.Panel.Handle,main.Panel.PointToScreen(new Point(xy[0],xy[1])));
    }
    static void Trace(){
        var facts=main.Trace.Recent.Where(f=>f.Action=="take").ToArray();
        if(facts.Length==0)return;
        Console.WriteLine(string.Join(" ",facts.Where(f=>f.Operation==facts[^1].Operation)
            .Select(f=>f.Step+"/"+f.Observed+(f.Cause!="none"?"-"+f.Cause:"")+"="+f.DurationMs)));
    }
    static int Run(string scene){
        if(scene!="resume")Output=Directory.CreateDirectory(Path.GetFullPath("obj/run-"+Guid.NewGuid())).FullName;
        Console.WriteLine(Path.GetFileName(Output));
        var audio=new SpeechSource(()=>new Sample(scene=="ville"),()=>scene is "whisper" or "ville"?
            new LocalWhisper(Path.GetFullPath("../models")):new Decoder(),true);
        using var studio=main=new Studio(Output,speech:audio,chromePort:48941,configureTestBrowser:ChromeSample);
        int result=1;
        main.Shown+=async (_,_)=>{
            try{
                await Wait("typeof realVoice==='function'&&realVoice()&&!!mMic&&!!window.mdKeyboard",14000);
                await Task.Delay(450);
                if(scene=="resume"){
                    await Wait("externalMode&&!voiceTake&&directKey.value==='off'");
                    Check(main.CursorTarget.Enabled&&!main.CursorTarget.Busy&&!main.Trace.Recent.Any(f=>f.Action=="take"),"Destination restaurée sans reprise");
                    result=0;
                    return;
                }
                Check(await Js("!externalMode&&!voiceTake&&engineName==='whisper'&&!editor.value")=="true","Profil vierge");
                if(scene is "board" or "tail"){
                    await Js("setFormat('studio');startVoice()");
                    await Wait("voiceTake?.state==='listening'");
                    await Task.Delay(460);
                    await Js("stopVoice()");
                    await Wait("!voiceTake&&editor.value==='Grenoble'");
                    await Js("clearFeedback();render()");
                    await Shot("studio",false);
                }
                if(scene=="chrome"){
                    await Js("host(['engine','chrome'])");
                    await Wait("chromeState==='ready'",22000);
                    await Task.Delay(550);
                }
                await Js("setFormat('slim');toggleSetting('mode','switch');detach()");
                await Wait("!!pip&&pip.innerWidth===375");
                await Task.Delay(450);
                if(scene is "board" or "tail"){
                    for(int i=0;i<6;i++){
                        await Js("setTheme("+i+",false)");
                        await Shot("theme"+i);
                        Console.WriteLine(await Js("[destChip.offsetWidth,destChip.scrollWidth,engineChip.offsetWidth,mMic.offsetWidth]"));
                    }
                    await Js("setTheme(4,false)");
                }
                await Click("destChip.lastChild");
                await Wait("externalMode");
                await Click("destChip.lastChild");
                Check(await Js("externalMode&&localStorage.getItem('md003c.destination')==='external'")=="true","Destination stable");
                main.WindowState=FormWindowState.Minimized;
                await Task.Delay(450);
                await Shot("capsule");
                switch(scene){
                    case "board":case "tail":await Cases(scene=="tail");break;
                    case "manual":await Manual();break;
                    case "save":break;
                    default:await Notepad(scene);break;
                }
                result=0;
            }catch(Exception e){
                Console.WriteLine(e);
                Trace();
                if(main.Panel.Visible)await Shot("erreur");
            }finally{main.Close();}
        };
        Application.Run(main);
        return result;
    }

    static async Task Take(Keyboard.Focus t,string name,bool tour=false,Func<Task>? change=null,bool live=false){
        var clip=GetClipboardSequenceNumber();
        Check(Keyboard.Current()==t,"Cible initiale "+name);
        long start=Environment.TickCount64;
        long sent=0;
        var transmit=main.CursorTarget.Transmit;
        main.CursorTarget.Transmit=b=>{sent=Environment.TickCount64;return transmit(b);};
        try{
            await Click();
            await Wait("voiceTake?.state==='listening'",9000);
            Check(Keyboard.Current()==t,"Focus au départ");
            if(live)await Wait("!!voiceTake?.preview",9000);
            if(tour){
                await Shot("ecoute");
                await Click("miniEl('unfold')");
                await Wait("pip.innerHeight===352");
                await Shot("mini");
                Check(Keyboard.Current()==t,"Focus Mini");
                await Click("miniEl('shrink')");
                await Wait("pip.innerHeight===76");
            }
            if(change!=null)await change();
            if(name=="double"){
                await Js("stopVoice();stopVoice()");
                await Wait("!voiceTake");
                Trace();
                Check(clip==GetClipboardSequenceNumber(),"Presse-papiers stable");
                return;
            }
            await Task.Delay(540);
            start=Environment.TickCount64+60;
            await Click();
            await Wait("!voiceTake",24000);
            Trace();
            Console.WriteLine("Arrêt → demande (ms) "+(sent==0?"—":sent-start)+" · "+await Js("feedback?.text"));
            Check(GetClipboardSequenceNumber()==clip,"Presse-papiers stable");
            await Shot(name);
            var events=main.Trace.Recent.Where(f=>f.Action=="take").ToArray();
            var last=events.Where(f=>f.Operation==events[^1].Operation).ToArray();
            Check(last.Count(f=>f.Step=="finish")==1&&last.Count(f=>f.Step=="dispatch")<=1,"Fin unique et au plus un envoi");
        }finally{main.CursorTarget.Transmit=transmit;}
    }
    static async Task Notepad(string scene){
        var (root,h)=await Note.Launch();
        await Task.Delay(780);
        var t=Keyboard.Current()!;
        Check(t?.Root==root&&t.Field==h,"Bloc-notes témoin");
        var clip=GetClipboardSequenceNumber();
        foreach(string value in scene=="long"?new[]{Literal,string.Concat(Enumerable.Repeat("Été à Grenoble ! ",55))}:new[]{"Grenoble"}){
            Note.SendMessage(h,0xb1,18,14);
            await Task.Delay(220);
            var shot=await Task.Run(()=>Keyboard.Read(t!));
            Check(shot.Area?.Selection=="Lyon"&&Keyboard.Current()==t&&!Keyboard.Modifiers(),"Lyon sélectionné");
            var b=Keyboard.Prepare(value)!;
            Check(Keyboard.Send(b)==b.Length,"Lot accepté");
            await Task.Delay(value.Length>100?12000:1800);
            Console.WriteLine(await Task.Run(()=>Keyboard.Verify(shot,value)));
            var observed=Note.Read(h);
            var expected=Note.Train.Replace("Lyon",value);
            var caret=Note.SendMessage(h,0xb0,0,0);
            Console.WriteLine($"Exact {observed==expected} · curseur {caret== (14+value.Length)*65537} · taille {observed.Length} · écarts "+string.Join(",",Enumerable.Range(0,Math.Min(observed.Length,expected.Length)).Where(i=>observed[i]!=expected[i]).Take(15).Select(i=>$"{i}-{(int)observed[i]:X}")));
            Note.SendMessage(h,0xc7,0,0);
            await Task.Delay(240);
            Check(Note.Read(h)==Note.Train,"Annulation native");
        }
        if(scene=="long")return;
        Note.SendMessage(h,0xb1,18,14);
        await Task.Delay(300);
        var timer=Stopwatch.StartNew();
        long effect=0,send=0,stable=0;string prior=Note.Train;
        main.CursorTarget.Transmit=b=>{send=timer.ElapsedMilliseconds;return Keyboard.Send(b);};
        using var poll=new System.Windows.Forms.Timer{Interval=16};
        poll.Tick+=(_,_)=>{
            if(send==0||Keyboard.Current()!=t)return;
            var text=Note.Read(h);
            if(text==prior)return;
            prior=text;
            stable=timer.ElapsedMilliseconds;
            if(effect==0)effect=stable;
        };
        poll.Start();
        await Take(t!,scene,true,live:scene=="chrome");
        poll.Stop();
        Console.WriteLine($"Demande → observation (ms) {effect-send} · dernière variation {stable-send}");
        string actual=Note.Read(h);
        Console.WriteLine("Texte fictif "+actual);
        var recognized=JsonSerializer.Deserialize<string>(await Js("listItems(takePrefix)[0]?.text"));
        Console.WriteLine("Décodé "+recognized);
        Check(clip==GetClipboardSequenceNumber()&&actual.StartsWith("Le train pour ")&&actual.EndsWith(" part demain.")&&actual!=Note.Train&&
              Note.SendMessage(h,0xb0,0,0)==(actual.Length-13)*65537,"Voix et curseur");
        var exact=actual==Note.Train.Replace("Lyon",recognized);
        Console.WriteLine("Fidélité "+exact);
        Check(await Js(exact?"feedback?.text==='Sélection remplacée'":"feedback?.text==='Résultat différent'")=="true","Verdict de relecture");
        Note.SendMessage(h,0xc7,0,0);
        Check(Note.Read(h)==Note.Train,"Annulation finale");
    }
    // Contrôle limité au composeur de recette préparé par son propriétaire.
    static void Inspect(){
        static void Describe(AutomationElement e){
            var c=e.Current;
            Console.WriteLine($"{c.ControlType.ProgrammaticName} focus={c.HasKeyboardFocus} mdp={c.IsPassword} activé={c.IsEnabled} masque={c.IsOffscreen} cadre={c.FrameworkId} clavier={c.IsKeyboardFocusable} texte={e.TryGetCurrentPattern(TextPattern.Pattern,out _)}");
            if(!c.IsPassword&&e.TryGetCurrentPattern(ValuePattern.Pattern,out var v))Console.WriteLine("Lecture seule "+((ValuePattern)v).Current.IsReadOnly);
        }
        var el=AutomationElement.FocusedElement;
        Console.WriteLine("Chrome au premier plan "+(Process.GetProcessById(el.Current.ProcessId).ProcessName=="chrome"));
        Describe(el);
        if(el.Current.IsPassword||el.Current.ControlType!=ControlType.Edit||!el.TryGetCurrentPattern(TextPattern.Pattern,out var p))return;
        var ranges=((TextPattern)p).GetSelection();
        Console.WriteLine("Plages "+ranges.Length);
        if(ranges.Length!=1)return;
        var r=ranges[0];
        Console.WriteLine("Lecture seule plage "+r.GetAttributeValue(TextPattern.IsReadOnlyAttribute));
        if(Process.GetProcessById(el.Current.ProcessId).ProcessName!="chrome")return;
        Console.WriteLine($"Sélection {r.GetText(8).Length} · Lyon {r.GetText(8).Trim()=="Lyon"}");
        var bounds=((TextPattern)p).DocumentRange;
        Console.WriteLine($"Bornes {r.CompareEndpoints(System.Windows.Automation.Text.TextPatternRangeEndpoint.Start,bounds,System.Windows.Automation.Text.TextPatternRangeEndpoint.Start)} {r.CompareEndpoints(System.Windows.Automation.Text.TextPatternRangeEndpoint.End,bounds,System.Windows.Automation.Text.TextPatternRangeEndpoint.End)}");
        Console.WriteLine("Égal Grenoble "+(bounds.GetText(64)==Before.Replace("Lyon","Grenoble")));
        var t=Keyboard.Read(Keyboard.Current()!);
        if(t.Area is {} a&&a.Selection.Trim()=="Lyon"){
            var value=((TextPattern)p).DocumentRange.GetText(48);
            Console.WriteLine($"Avant {value==Before} · gauche {a.Left.Length} terminaison {a.Left.EndsWith("retrouve à ")} · droite {a.Right.Length} suffixe {a.Right==" demain."} · diff "+string.Join(",",Enumerable.Range(0,Math.Min(Before.Length,value.Length)).Where(i=>Before[i]!=value[i])));
        }
        var parent=r.GetEnclosingElement();
        for(int i=0;i<14&&parent!=null;i++){
            if(parent.Current.IsKeyboardFocusable){
                Describe(parent);
                if(parent.Current.ControlType!=ControlType.Document){
                    var bound=((TextPattern)p).RangeFromChild(parent);
                    Console.WriteLine("Plage du groupe en lecture seule "+bound.GetAttributeValue(TextPattern.IsReadOnlyAttribute));
                }
            }
            if(parent.Current.ControlType==ControlType.Document||parent.Current.IsPassword||parent.Current.ControlType==ControlType.Edit)break;
            parent=TreeWalker.RawViewWalker.GetParent(parent);
        }
    }

    static async Task Manual(){
        Check(main.ChangeShortcut("F8"),"Raccourci enregistré");
        Console.WriteLine("PRÊT");
        Keyboard.Target? reserved=null;
        uint clip=0;
        for(int i=0;i<3600;i++){
            await Task.Delay(160);
            if(File.Exists(Path.Join(Output,"stop")))return;
            if(File.Exists(Path.Join(Output,"clic"))){
                File.Delete(Path.Join(Output,"clic"));
                var t=Keyboard.Current()??throw new Exception("Premier plan");
                Check(Process.GetProcessById(t.Pid).ProcessName=="chrome","Fenêtre de recette");
                var a=await Task.Run(()=>Keyboard.Read(t));
                Check(a.Area?.Selection=="Lyon"&&a.Area.Left.EndsWith("retrouve à ")&&a.Area.Right==" demain.","Contexte du brouillon réservé");
                reserved=a;
                clip=GetClipboardSequenceNumber();
                await Take(t,"grenoble",true);
                await Confirm();
            }
            if(File.Exists(Path.Join(Output,"lire"))){
                File.Delete(Path.Join(Output,"lire"));
                await Confirm();
            }
            async Task Confirm(){
                if(reserved==null&&Keyboard.Current() is {} f&&Process.GetProcessById(f.Pid).ProcessName=="chrome"){
                    var sample=await Task.Run(()=>Keyboard.Read(f));
                    if(sample.Area is {Selected:false,Right:""} a&&a.Left.EndsWith("Grenoble demain.")){
                        reserved=sample;clip=GetClipboardSequenceNumber();
                    }
                }
                if(reserved==null||Keyboard.Current()!=reserved.Focus){Console.WriteLine("Focus différent");return;}
                await Task.Run(()=>{
                    var b=Keyboard.Read(reserved.Focus);
                    if(b.Id!=reserved.Id||b.Range==null){Console.WriteLine("Champ différent");return;}
                    var el=AutomationElement.FocusedElement;
                    if(!el.Current.HasKeyboardFocus||el.Current.IsPassword||el.Current.ControlType!=ControlType.Edit||
                       !reserved.Id.StartsWith(string.Join(".",el.GetRuntimeId())+"/"))return;
                    var value=((TextPattern)el.GetCurrentPattern(TextPattern.Pattern)).DocumentRange.GetText(96);
                    var final=Before.Replace("Lyon","Grenoble");
                    Console.WriteLine($"Exact {value==final} · avant {value==Before} · témoin {value==final.Replace("Grenoble","Grenoblex")} · suite {value==final+" Grenoble"} · suite2 {value==final+" Grenoble Grenoble"} · curseur {b.Area?.Right==" demain."} · fin {b.Area?.Right==""} · occurrences {value.Split("Grenoble").Length-1} · presse-papiers {clip==GetClipboardSequenceNumber()}");
                });
            }
            if(File.Exists(Path.Join(Output,"photo"))){
                File.Delete(Path.Join(Output,"photo"));
                await Shot("suite");
                Trace();
            }
        }
    }
    static async Task Cases(bool tail){
        Process? p=null;
        // Nouvelle fenêtre fictive par scénario, avant le geste et sans reprise
        // d'une opération déjà lancée. Les fermetures ne concernent que le banc.
        async Task<Keyboard.Focus> ResetField(){
            if(p!=null){await Order("end");await p.WaitForExitAsync();p.Dispose();}
            p=Board();
            await Task.Delay(1300);
            await Activate(p);
            await Order("reset");
            var focus=Keyboard.Current();
            if(focus?.Pid!=p.Id)throw new Exception("Le champ de recette n’a pas le focus");
            return focus;
        }
        try{
            var t=await ResetField();
            Check(t.Pid==p!.Id,"Champ du banc");
            if(!tail){
                await Take(t,"bon",true);
                var exact=(await Data())[1]==Before.Replace("Lyon","Grenoble");
                Check(await Js(exact?"feedback.text==='Sélection remplacée'":"feedback.text==='Résultat différent'")=="true","Verdict conforme, exact="+exact);
                if(!exact){
                    await Js("pip.document.querySelector('dialog[open] button:last-child').click()");
                    await Task.Delay(450);
                }
                foreach(string reason in new[]{"password","readonly"}){
                    await ResetField();
                    await Order(reason);
                    Check(Keyboard.Current()?.Pid==p.Id,"Témoin");
                    await Click();
                    await Wait("!!pip.document.querySelector('dialog[open]')");
                    Trace();
                    Check(await Js("!voiceTake&&externalMode")=="true"&&main.Trace.Recent.Last(f=>f.Action=="take").Observed=="refused","Refus avant écoute "+reason);
                    await Js("pip.document.querySelector('dialog[open] button').click()");
                    await Task.Delay(450);
                }
            }
            foreach(string reason in tail?new[]{"storage","double"}:new[]{"round","move","zero","partial","modifiers","ignored","rewrite","line","alias","command","storage","double"}){
                t=await ResetField();
                if(reason is "ignored" or "rewrite")await Order(reason=="ignored"?"ignore":"rewrite");
                var original=main.CursorTarget.Transmit;
                int calls=0;
                main.CursorTarget.Transmit=b=>{calls++;return reason switch{"zero" or "double"=>0,"partial"=>2,_=>Keyboard.Send(b)};};
                main.CursorTarget.Held=()=>reason=="modifiers"||Keyboard.Modifiers();
                words=reason switch{"line"=>"Lyon\nGrenoble","alias"=>"Sésame","command"=>"Stop efface le dernier mot","storage"=>"Secours",_=>"Grenoble"};
                if(reason=="alias")await Js("window.aliasC=readAliases;readAliases=()=>[['Sésame','Coucou mon GPTouille<3']]");
                if(reason=="storage")await Js("window.saveC=storeRow;storeRow=()=>{throw new Error()}");
                var count=int.Parse(await Js("listItems(takePrefix).length"));
                Check(Keyboard.Current()==t,"Témoin");
                await Take(t,reason,change:reason is "round" or "move"?()=>Order(reason):null);
                main.CursorTarget.Transmit=original;
                var observed=await Data();
                string expected=reason=="alias"?Before.Replace("Lyon","Coucou mon GPTouille<3"):Before;
                var label=await Js("feedback?.text");
                var hint=reason switch{
                    "round" or "move"=>"changée","zero" or "double"=>"Aucun","partial"=>"partielle","modifiers"=>"enfoncée",
                    "ignored" or "rewrite"=>"différent","line"=>"Caractère","alias"=>observed[1]==expected?"remplacée":"différent","command"=>"Ordre",_=>"Secours"};
                Check(label.Contains(hint)&&(observed[1]==expected||reason=="alias"&&hint=="différent")&&observed[4]=="Témoin"&&
                    calls==(reason is "zero" or "double" or "partial" or "ignored" or "rewrite" or "alias"?1:0),"Résultat, voisin, appels "+reason);
                int added=reason is "command" or "storage"?0:1;
                Check(await Js($"externalMode&&editor.value==='Grenoble'&&listItems(takePrefix).length==={count+added}")=="true","Archive et brouillon");
                if(reason=="storage")await Js("storeRow=saveC");
                if(reason=="double"){
                    var acts=main.Trace.Recent.Where(f=>f.Action=="take").ToArray();
                    Check(acts.Count(f=>f.Operation==acts[^1].Operation&&f.Step=="finish")==1,"Double arrêt, une seule fin");
                }
                if(reason=="alias")await Js("readAliases=aliasC");
                if(await Js("!!pip.document.querySelector('dialog[open]')")=="true"){
                    await Js("pip.document.querySelector('dialog[open] button:last-child').click()");
                    await Task.Delay(250);
                }
            }
            await Js("showDiagnostic()");
            await Wait("byId('diagnostic').open&&byId('dxRoute').textContent.includes('Unicode')");
            Check(main.CursorTarget.Enabled,"Diagnostic sans désarmement");
            await Shot("diagnostic",false);
        }finally{if(p!=null){await Order("end");p.Dispose();}}
    }
}
#endif
