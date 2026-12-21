#if CLAVIER
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using NAudio.Wave;
using MaDictee;


internal static partial class Checks
{
    sealed class Sample : IAudio{
        Action<bool>? stop;
        System.Threading.Timer? silence;
        public void Start(AudioFrame receive,Action<bool> done,CancellationToken cancel){
            using var sound=new WaveFileReader(Path.GetFullPath("../samples/grenoble.wav"));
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
        internal const string Train="Le train pour Annecy part demain.";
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
    static string words="Bonjour Grenoble.";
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
        if(scene is "seed" or "upgrade")Output=Path.GetFullPath("obj/temoin");
        Console.WriteLine(Path.GetFileName(Output));
        var audio=new SpeechSource(()=>new Sample(),()=>scene=="whisper"?
            new LocalWhisper(Directory.Exists(Path.Join(AppContext.BaseDirectory,"models"))?Path.Join(AppContext.BaseDirectory,"models"):Path.GetFullPath("../models")):new Decoder(),true);
        using var studio=main=new Studio(Output,speech:scene is "startup" or "help" or "seed" or "upgrade"?SpeechSource.Local:audio,chromePort:48941,configureTestBrowser:ChromeSample);
        int result=1;
        main.Shown+=async (_,_)=>{
            try{
                await Wait("typeof realVoice==='function'&&realVoice()&&!!mMic",14000);
                await Js("window.chrome.webview.addEventListener('message',e=>{if(e.data?.state==='final')window.rawTest=e.data.words})");
                await Task.Delay(450);
                if(scene is "help" or "seed" or "upgrade"){
                    await Help(scene);
                    result=0;
                    return;
                }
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
                if(scene=="browser"){
                    Clipboard.SetText("Témoin interne");
                    var stamp=GetClipboardSequenceNumber();
                    await Js("setFormat('studio');startVoice()");
                    await Wait("voiceTake?.state==='listening'");
                    await Task.Delay(460);
                    await Js("stopVoice()");
                    await Wait("!voiceTake&&editor.value==='Bonjour Grenoble.'");
                    await Js("clearFeedback();render()");
                    Check(stamp==GetClipboardSequenceNumber()&&Clipboard.GetText()=="Témoin interne","Dictée interne sans copie");
                    await Shot("studio",false);
                    await Js("byId('openHelp').click()");
                    await Shot("aide",false);
                    await Js("byId('help').close()");
                }
                if(scene=="chrome"){
                    await Js("host(['engine','chrome'])");
                    await Wait("chromeState==='ready'",22000);
                    await Task.Delay(550);
                }
                await Js("setFormat('slim');toggleSetting('mode','switch');detach()");
                await Wait("!!pip&&pip.innerWidth===375");
                await Task.Delay(450);
                if(scene=="browser"){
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
                Check(await Js("externalMode&&localStorage.getItem('md003e.destination')==='external'")=="true","Destination stable");
                main.WindowState=FormWindowState.Minimized;
                await Task.Delay(450);
                await Shot("capsule");
                switch(scene){
                    case "browser":case "fault":case "rich":await BrowserCases(scene);break;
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

    static long stopTick,sent,verdict;
    static int calls;
    static async Task Take(Keyboard.Focus t,string name,bool tour=false,Func<Task>? change=null,bool live=false){
        sent=stopTick=verdict=0;calls=0;
        Check(Keyboard.Current()==t,"Cible initiale "+name);
        var transmit=main.CursorTarget.Transmit;
        main.CursorTarget.Transmit=()=>{calls++;sent=Environment.TickCount64;return transmit();};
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
            await Task.Delay(390);
            if(name=="double"){
                stopTick=Environment.TickCount64;
                await Js("stopVoice();stopVoice()");
            }else{
                stopTick=Environment.TickCount64+60;
                await Click();
            }
            await Wait("!voiceTake",30000);
            verdict=Environment.TickCount64;
            Trace();
            Console.WriteLine($"Verdict {await Js("feedback?.text")} · appels {calls}");
            await Shot(name);
            var events=main.Trace.Recent.Where(f=>f.Action=="take").ToArray();
            var last=events.Where(f=>f.Operation==events[^1].Operation).ToArray();
            Check(last.Count(f=>f.Step=="finish")==1&&last.Count(f=>f.Step=="dispatch")<=1&&calls<=1,"Fin unique et au plus un envoi");
        }finally{main.CursorTarget.Transmit=transmit;}
    }
}
#endif
