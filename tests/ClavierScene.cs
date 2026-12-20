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
        using var r=new WaveFileReader(Path.GetFullPath("../samples/grenoble.wav"));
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
        using var studio=main=new Studio(Output,speech:scene=="startup"?SpeechSource.Local:audio,chromePort:48941,configureTestBrowser:ChromeSample);
        int result=1;
        main.Shown+=async (_,_)=>{
            try{
                await Wait("typeof realVoice==='function'&&realVoice()&&!!mMic",14000);
                await Js("window.chrome.webview.addEventListener('message',e=>{if(e.data?.state==='final')window.rawTest=e.data.words})");
                await Task.Delay(450);
                if(scene=="startup"){
                    Check(await Js("!externalMode&&!voiceTake&&engineName==='chrome'&&chromeState==='first'")=="true"&&
                        !main.Trace.Recent.Any(f=>f.Action=="take"),"Chrome présélectionné, destination interne, aucune prise");
                    await Js("setFormat('studio');selectEngine('chrome')");
                    await Wait("!!document.querySelector('dialog[open].engineOptions')");
                    Check(await Js("document.querySelector('dialog[open].engineOptions').textContent.includes('à distance')&&!voiceTake")=="true","Information avant activation");
                    await Shot("consentement",false);
                    await Js("document.querySelector('dialog[open].engineOptions button').click();selectEngine('whisper')");
                    await Wait("engineName==='whisper'&&!voiceTake");
                    Check(!Directory.Exists(Path.Join(Output,"Chrome")),"Aucun compagnon lancé sans accord");
                    result=0;
                    return;
                }
                if(scene=="resume"){
                    await Wait("externalMode&&!voiceTake&&directKey.value==='off'");
                    Check(main.CursorTarget.Enabled&&!main.CursorTarget.Busy&&!main.Trace.Recent.Any(f=>f.Action=="take"),"Destination restaurée sans reprise");
                    result=0;
                    return;
                }
                Check(await Js("!externalMode&&!voiceTake&&engineName==='whisper'&&!editor.value")=="true","Profil vierge");
                if(scene is "board" or "tail" or "positive"){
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
                if(scene is "board" or "tail" or "positive"){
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
                Check(await Js("externalMode&&localStorage.getItem('md003d.destination')==='external'")=="true","Destination stable");
                main.WindowState=FormWindowState.Minimized;
                await Task.Delay(450);
                await Shot("capsule");
                switch(scene){
                    case "board":case "tail":case "positive":await Cases(scene);break;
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

    static long stopTick;
    static async Task Take(Keyboard.Focus t,string name,bool tour=false,Func<Task>? change=null,bool live=false){
        var clip=GetClipboardSequenceNumber();
        Check(Keyboard.Current()==t,"Cible initiale "+name);
        long start=Environment.TickCount64;
        long sent=0;
        var transmit=main.CursorTarget.Transmit;
        main.CursorTarget.Transmit=b=>{if(sent==0)sent=Environment.TickCount64;return transmit(b);};
        try{
            await Click();
            await Wait("voiceTake?.state==='listening'",9000);
            Check(Keyboard.Current()==t,"Focus au départ");
            if(live){await Wait("!!voiceTake?.preview",9000);await Task.Delay(2600);}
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
            stopTick=start=Environment.TickCount64+60;
            await Click();
            await Wait("!voiceTake",135000);
            Trace();
            Console.WriteLine("Arrêt → demande (ms) "+(sent==0?"—":sent-start)+" · verdict observé "+(Environment.TickCount64-start)+" · "+await Js("feedback?.text"));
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
        Note.SendMessage(h,0xb1,18,14);
        await Task.Delay(300);
        long effect=0,send=0,stable=0;string prior=Note.Train;
        main.CursorTarget.Transmit=b=>{if(send==0)send=Environment.TickCount64;return Keyboard.Send(b);};
        using var poll=new System.Windows.Forms.Timer{Interval=16};
        poll.Tick+=(_,_)=>{
            if(send==0||Keyboard.Current()!=t)return;
            var text=Note.Read(h);
            if(text==prior)return;
            prior=text;
            stable=Environment.TickCount64;
            if(effect==0)effect=stable;
        };
        poll.Start();
        await Take(t!,scene,true,live:scene=="chrome");
        poll.Stop();
        Console.WriteLine($"Arrêt → observation (ms) {(effect==0?-1:effect-stopTick)} · dernière variation {(stable==0?-1:stable-stopTick)}");
        string actual=Note.Read(h);
        Console.WriteLine("Texte fictif "+actual);
        var recognized=JsonSerializer.Deserialize<string>(await Js("listItems(takePrefix)[0]?.text"));
        Console.WriteLine("Brut "+await Js("window.rawTest")+" · archive "+recognized);
        Check(clip==GetClipboardSequenceNumber()&&actual.StartsWith("Le train pour ")&&actual.EndsWith(" part demain.")&&actual!=Note.Train&&
              Note.SendMessage(h,0xb0,0,0)==(actual.Length-13)*65537,"Voix et curseur");
        var exact=actual==Note.Train.Replace("Lyon",recognized);
        Console.WriteLine("Fidélité "+exact);
        Check(exact&&await Js("feedback?.text==='Sélection remplacée'")=="true","Verdict de relecture");
        for(int i=0;i<20&&Note.Read(h)!=Note.Train;i++)Note.SendMessage(h,0xc7,0,0);
        Check(Note.Read(h)==Note.Train,"Annulation finale");
    }
    // Contrôle limité au composeur de recette préparé par son propriétaire.
    const string Paragraph="Coucou mon petit GPTouille, aujourd’hui nous sommes le dimanche 20 décembre 2026 et je suis particulièrement heureux de constater que notre stagiaire a peut-être enfin réussi à supprimer toute cette plomberie. Ce matin, je suis allé chercher deux pains au chocolat à Grenoble et je suis revenu avec une marmotte.";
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
                if(a.Area is not {Selection:"Lyon"} area||!area.Left.EndsWith("retrouve à ")||area.Right!=" demain."){
                    Console.WriteLine($"Aucune frappe · sélection {a.Area?.Selection=="Lyon"} · gauche {a.Area?.Left.EndsWith("retrouve à ")} · droite {a.Area?.Right==" demain."}");
                    continue;
                }
                Check(true,"Contexte du brouillon réservé");
                reserved=a;
                clip=GetClipboardSequenceNumber();
                await Take(t,"grenoble",true);
                await Confirm();
            }
            foreach(var (marker,text) in new[]{("para",Paragraph),("suite","À bientôt."),("encore","Merci.")}){
                if(!File.Exists(Path.Join(Output,marker)))continue;
                File.Delete(Path.Join(Output,marker));
                words=text;
                Console.WriteLine("Préparé "+marker);
            }
            if(File.Exists(Path.Join(Output,"lire"))){
                File.Delete(Path.Join(Output,"lire"));
                await Confirm();
                Console.WriteLine("État "+await Js("[voiceTake?.state,voiceTake?.lost,feedback?.text,!!pip.document.querySelector('dialog[open]')]"));
            }
            async Task Confirm(){
                if(reserved==null&&Keyboard.Current() is {} f&&Process.GetProcessById(f.Pid).ProcessName=="chrome"){
                    var sample=await Task.Run(()=>Keyboard.Read(f));
                    if(sample.Area is {Selected:false,Right:""} a&&(a.Left.EndsWith("Grenoble demain.")||a.Left.EndsWith("une marmotte.")||a.Left.EndsWith("À bientôt."))){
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
                    var value=((TextPattern)el.GetCurrentPattern(TextPattern.Pattern)).DocumentRange.GetText(540);
                    var final=Before.Replace("Lyon","Grenoble");
                    var full=final+" "+Paragraph;
                    Console.WriteLine($"Ville {value==final} · paragraphe {value==full} · suite {value==full+" À bientôt."} · relance {value==full+" À bientôt. Merci."} · curseur {b.Area?.Right==" demain."} · fin {b.Area?.Right==""} · presse-papiers {clip==GetClipboardSequenceNumber()}");
                });
            }
            if(File.Exists(Path.Join(Output,"photo"))){
                File.Delete(Path.Join(Output,"photo"));
                await Shot("suite");
                Trace();
            }
        }
    }
    static async Task Cases(string scene){
        Process? p=null;
        // Seul le champ du processus de test peut être réinitialisé entre prises.
        async Task<Keyboard.Focus> ResetField(){
            if(p==null){p=Board();await Task.Delay(1300);}
            for(int i=0;i<6;i++){
                p.Refresh();
                var root=p.MainWindowHandle;
                if(root!=0){
                    var point=new Point(370,178);
                    if(Keyboard.GetAncestor(WindowFromPoint(point),2)==root)await ClickOwn(root,point);
                    else SetForegroundWindow(root);
                }
                await Order("reset");
                await Task.Delay(250);
                var focus=Keyboard.Current();
                if(focus?.Pid!=p.Id)continue;
                try{
                    var field=await Task.Run(()=>Keyboard.Read(focus));
                    if(field.Area?.Selection=="Lyon")return focus;
                }catch(Keyboard.Refusal){}
            }
            throw new Exception("Le champ de recette n’a pas le focus");
        }
        try{
            var t=await ResetField();
            Check(t.Pid==p!.Id,"Champ du banc");
            if(scene=="positive"){
                await Take(t,"bon",true);
                var exact=(await Data())[1]==Before.Replace("Lyon","Grenoble");
                Check(exact&&await Js("feedback.text==='Sélection remplacée'")=="true","Insertion exacte");
                t=await ResetField();
                words="Sésame";
                await Js("window.aliasC=readAliases;readAliases=()=>[['Sésame','Coucou mon GPTouille<3']]");
                await Take(t,"alias");
                Check((await Data())[1]==Before.Replace("Lyon","Coucou mon GPTouille<3")&&
                    await Js("listItems(takePrefix)[0].text==='Coucou mon GPTouille<3'&&feedback.text==='Sélection remplacée'")=="true","Alias et archive exacts");
                await Click("destChip.firstChild");
                await Wait("!externalMode");
                Check(await Js("editor.value==='Grenoble'")=="true","Retour explicite à l’édition interne");
                return;
            }
            if(scene=="board"){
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
            foreach(string reason in scene=="tail"?new[]{"away","caret","concurrent","held","cancel","second"}:new[]{"round","move","zero","partial","modifiers","ignored","rewrite","line","command","storage","double"}){
                t=await ResetField();
                if(reason is "ignored" or "rewrite")await Order(reason=="ignored"?"ignore":"rewrite");
                var original=main.CursorTarget.Transmit;
                int calls=0;
                main.CursorTarget.Transmit=b=>{
                    calls++;
                    if(reason is "zero" or "double")return 0;
                    if(reason=="partial"||reason=="second"&&calls==2)return 1;
                    var sent=Keyboard.Send(b);
                    if(calls==1){
                        if(reason=="cancel")main.BeginInvoke(main.CursorTarget.Interrupt);
                        if(reason is "away" or "caret" or "concurrent"){
                            // Attendre le premier G observé dans le processus témoin.
                            bool first=false;
                            for(int i=0;i<50&&!first;i++){
                                Thread.Sleep(10);
                                try{first=File.ReadAllLines(Path.Join(folder,"observed"))[1]==Before.Replace("Lyon","G");}
                                catch(IOException){}
                            }
                            if(!first)throw new TimeoutException("Préfixe absent");
                            var label=(reason=="caret"?"move":reason)+":"+Guid.NewGuid();
                            var tmp=Path.Join(folder,"tmp");
                            File.WriteAllText(tmp,label);File.Move(tmp,Path.Join(folder,"command"),true);
                            for(int i=0;i<50;i++){
                                Thread.Sleep(10);
                                try{if(File.ReadAllLines(Path.Join(folder,"observed"))[0]==label)break;}
                                catch(IOException){}
                            }
                        }
                    }
                    return sent;
                };
                main.CursorTarget.Held=()=>reason=="modifiers"||reason=="held"&&calls>=1||Keyboard.Modifiers();
                words=reason switch{"line"=>"Lyon\nGrenoble","command"=>"Stop efface le dernier mot","storage"=>"Secours",_=>"Grenoble"};
                if(reason=="storage")await Js("window.saveC=storeRow;storeRow=()=>{throw new Error()}");
                var count=int.Parse(await Js("listItems(takePrefix).length"));
                Check(Keyboard.Current()==t,"Témoin");
                await Take(t,reason,change:reason is "round" or "move"?()=>Order(reason):null);
                main.CursorTarget.Transmit=original;
                var observed=await Data();
                string expected=scene=="tail"?Before.Replace("Lyon",reason=="concurrent"?"Gx":"G"):Before;
                var label=await Js("feedback?.text");
                var hint=reason switch{
                    "round" or "move"=>"changée","zero" or "double"=>"Aucun","partial"=>"partielle","modifiers"=>"enfoncée",
                    "ignored" or "rewrite"=>"différent","line"=>"Caractère","command"=>"Ordre","storage"=>"Secours",_=>""};
                int planned=reason switch{"rewrite"=>8,"second"=>2,"zero" or "double" or "partial" or "ignored"=>1,_=>scene=="tail"?1:0};
                Console.WriteLine($"Appels {calls}/{planned} · exact {observed[1]==expected}");
                Check(label.Contains(hint)&&observed[1]==expected&&observed[4]=="Témoin"&&calls==planned,"Résultat, voisin, appels "+reason);
                if(reason=="away")Check(Note.Focus(t.Root)!=t.Field,"Focus sur le voisin");
                if(reason=="caret")Check(observed[2]=="0"&&observed[3]=="0","Déplacement confirmé");
                if(scene=="tail"||reason is "partial" or "rewrite" or "ignored"){
                    Check(await Js("['Vérifie le texte déjà écrit','Copier la prise'].every(x=>pip.document.querySelector('dialog[open]').textContent.includes(x))&&listItems(takePrefix)[0].text==='Grenoble'")=="true","Avertissement et prise complète");
                }
                int added=reason is "command" or "storage"?0:1;
                Check(await Js($"externalMode&&editor.value==='Grenoble'&&listItems(takePrefix).length==={count+added}")=="true","Archive et brouillon");
                if(reason=="storage")await Js("storeRow=saveC");
                if(reason=="double"){
                    var acts=main.Trace.Recent.Where(f=>f.Action=="take").ToArray();
                    Check(acts.Count(f=>f.Operation==acts[^1].Operation&&f.Step=="finish")==1,"Double arrêt, une seule fin");
                }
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
