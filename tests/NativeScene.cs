#if NATIVE_BENCH
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using NAudio.Wave;
using System.Runtime.InteropServices;

namespace MaDictee;

// Compilation séparée, sans source micro. Aucun accès aux données de Chrome.
// L'opérateur choisit le champ et déclenche chaque prise sur le vrai bureau.
internal static class NativeBench
{
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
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
    sealed class Fixed(string words):IDecoder{
        public Task<string> Decode(float[] data,CancellationToken token)=>Task.FromResult(words);
        public void Dispose(){}
    }
    internal static void Run(ChatHost host,string sample){
        string folder=Path.GetFullPath(Path.Join("obj","recette",Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(folder);
        string marker=Path.Join(folder,"steps.txt");
        void Note(string code)=>File.AppendAllText(marker,DateTime.UtcNow.ToString("HH:mm:ss.fff")+" "+code+"\n");
        string words=sample switch{
            "ville" or "panne" or "coupure"=>"Grenoble","suite"=>"Avec plaisir.","fin"=>"À bientôt.",
            "whisper"=>"",_=>throw new ArgumentException()
        };
        bool fault=sample=="panne";
        string key=@"Software\MaDictee-Tests-"+Guid.NewGuid().ToString("N");
        using var fake=fault?new ChatHost(key,folder):null;
        if(fake!=null){
            if(!fake.Enter())return;
            fake.BeforeCheck=()=>Registry.SetValue(@"HKEY_CURRENT_USER\"+key,"","autre");
        }
        var audio=new SpeechSource(()=>new Sample(),()=>sample=="whisper"?
            new LocalWhisper(Path.GetFullPath("../models")):new Fixed(words),true);
        using var main=new Studio(folder,speech:audio,chromePort:48939,chromeLauncher:_=>throw new InvalidOperationException());
        main.CursorTarget.Host=fake??host;
        main.CursorTarget.Chat.Connected+=()=>Note("connected");
        main.CursorTarget.Chat.Disconnected+=()=>Note("disconnected");
        async Task<string> Js(string js)=>await main.View.ExecuteScriptAsync(js);
        async Task Shot(string name,bool floating=true){
            using var stream=File.Create(Path.Join(folder,name+".png"));
            await (floating?main.Panel.View:main.View).CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
        }
        main.Shown+=async (_,_)=>{
            try{
                for(int i=0;i<300;i++){
                    if(main.View.CoreWebView2!=null&&await Js("typeof realVoice==='function'&&realVoice()&&!!mMic")== "true")break;
                    await Task.Delay(80);
                }
                await Task.Delay(350);
                if(await Js("!externalMode&&!voiceTake&&engineName==='whisper'&&!editor.value")!="true")throw new InvalidOperationException();
                Note("internal");
                if(fault){
                    if(fake!.Status!="mismatch")throw new InvalidOperationException();
                    await Js("startVoice()");
                    await Task.Delay(550);
                    await Js("stopVoice()");
                    await Task.Delay(800);
                    if(await Js("editor.value==='Grenoble'&&!voiceTake")!="true")throw new InvalidOperationException();
                    Note("internal-verified");
                    await Js("showDiagnostic()");
                    await Task.Delay(500);
                    if(await Js("byId('dxLink').textContent.includes('non confirmée')")!="true")throw new InvalidOperationException();
                    await Shot("panne",false);
                    Note("mismatch");
                    main.Close();return;
                }
                await Js("setFormat('slim');toggleSetting('mode','switch');detach()");
                await Task.Delay(600);
                await Js("destination('external')");
                await Task.Delay(450);
                if(!main.CursorTarget.Enabled||!main.ChangeShortcut("F8")||!main.Panel.Visible)throw new InvalidOperationException();
                main.WindowState=FormWindowState.Minimized;
                Note("ready");
                string? previous=null;
                uint clip=0;
                Guid take=Guid.Empty;
                while(!main.IsDisposed){
                    await Task.Delay(95);
                    if(main.IsDisposed)return;
                    var state=await Js("fieldName+'-'+(voiceTake?.state||'idle')");
                    if(state!=previous){
                        previous=state;
                        if(state=="\"chat-idle\""){
                            Note("composer");
                            if(!File.Exists(Path.Join(folder,"cible.png")))await Shot("cible");
                        }
                        if(take==Guid.Empty&&state.Contains("listening")){
                            clip=GetClipboardSequenceNumber();
                            take=main.Trace.Recent.Last(f=>f.Action=="take").Operation;
                            Note("listening");await Shot("ecoute");
                        }
                        if(take!=Guid.Empty&&state.EndsWith("-idle\"")){
                            Note(clip==GetClipboardSequenceNumber()?"clipboard-ok":"clipboard-changed");
                            await Shot("resultat");
                            if(await Js("!editor.value&&listItems(takePrefix).length===new Set(listItems(takePrefix).map(r=>r.id)).size")!="true")
                                throw new InvalidOperationException();
                            Note("archive-count "+await Js("listItems(takePrefix).length"));
                            take=Guid.Empty;
                        }
                    }
                }
            }catch(Exception e){if(!main.IsDisposed){Note("error "+e.GetType().Name);main.Close();}}
        };
        try{Application.Run(main);}
        finally{if(fault)Registry.CurrentUser.DeleteSubKey(key,false);}
    }
}
#endif
