using MaDictee;
using System.Diagnostics;
using System.Text.Json;

internal static partial class Program
{
    static readonly string[] SpeechPhases=["audio","audio-again","audio-orders","life","rules","guards","missing","local-view"];
    static int SpeechSuite()
    {
        int failed=0;
        var id=Guid.NewGuid().ToString();
        foreach(var phase in SpeechPhases)
        {
            if(phase!="audio-again")id=Guid.NewGuid().ToString();
            if(TestDesktop.Run(phase,id,Output)!=0)failed++;
            if(phase=="audio")Thread.Sleep(600);
        }
        Console.WriteLine($"MD-002 · {failed} phase(s) en échec");
        return failed==0?0:1;
    }

    static int opened,closed,stopped;
    static string fault="",finalWords="Réponse.";
    static int wait;
    static short[] pcm=[];
    sealed class Input : IAudio
    {
        Action<bool> end=null!;
        readonly string issue=fault;
        public void Start(AudioFrame receive,Action<bool> finished,CancellationToken cancel)
        {
            if(issue=="denied")throw new UnauthorizedAccessException("PRIVE_62");
            if(issue=="absent")throw new NoInputException();
            if(issue=="delay")Thread.Sleep(450);
            Interlocked.Increment(ref opened);
            end=finished;
            receive(pcm);
            if(issue=="lost")finished(false);
        }
        public void Stop(){Interlocked.Increment(ref stopped);if(issue!="hang")end(true);}
        public void Dispose()=>Interlocked.Increment(ref closed);
    }
    sealed class Controlled : IDecoder
    {
        public async Task<string> Decode(float[] data,CancellationToken cancel)
        {
            var value=finalWords;
            await Task.Delay(wait);
            return value;
        }
        public void Dispose(){}
    }
    static SpeechSource Fixture(string phase)=>new(()=>new Input(),()=>phase switch {
        "audio" or "audio-orders" or "local-view" or "chrome-live" or "chrome-reading" or "duo" or "remote-local" or "direct" or "liveweb"=>new LocalWhisper(Path.Join("..","models")),
        "missing"=>new LocalWhisper("inexistant"),
        _=>new Controlled()
    },phase!="local-view");

    static async Task Until(string predicate,int timeout=12000)
    {
        var clock=Stopwatch.StartNew();
        do {
            if(await main.View.ExecuteScriptAsync("!!("+predicate+")")=="true")return;
            await Task.Delay(15);
        }while(clock.ElapsedMilliseconds<timeout);
        throw new Exception(predicate+" "+await main.View.ExecuteScriptAsync("[voiceTake?.state,byId('toast').textContent,miniEl('miniToast').textContent]"));
    }

    static async Task Say(string words,string gesture="target.click()",string release="target.click()",string? image=null)
    {
        finalWords=words;
        var clock=Stopwatch.StartNew();
        await main.View.ExecuteScriptAsync(gesture);
        await Until("voiceTake?.state==='listening'");
        long start=clock.ElapsedMilliseconds;
        if(image!=null)await Photo(image+"-ecoute",main.Panel.Visible);
        clock.Restart();
        await main.View.ExecuteScriptAsync(release);
        if(image!=null)
        {
            await Until("voiceTake?.state==='processing'");
            Require(stopped==opened,"Arrêt avant transcription");
            await Photo(image+"-calcul",main.Panel.Visible);
        }
        await Until("!voiceTake");
        Console.WriteLine($"Ouverture {start} ms · fin → vue {clock.ElapsedMilliseconds} ms");
    }

    static async Task CheckSpeech(string phase)
    {
        Console.WriteLine(phase);
        await Task.Delay(250);
        if(phase=="local-view"){
            await Check("Mode local, clic fabriqué sans effet","""
                setFormat('studio');mic.click();
                return mdSpeech==='local' && !recording && !voiceTake && themeIndex===4 && !editor.value && !!pad.value
                """);
            main.ClientSize=new Size(1240,850);
            await Check("Alpes Minuit","setFormat('slim');return !pip&&!!document.querySelector('.banner svg')");
            await Photo("alpes-local");
            Require(opened==0,"Aucune activation");
            Sound("train");
            await Check("Maintenir","toggleSetting('mode','hold');render();return true");
            var coords=JsonSerializer.Deserialize<double[]>(await main.View.ExecuteScriptAsync("""
                (()=>{const r=mMic.getBoundingClientRect();return [r.x+r.width/2,r.y+r.height/2]})()
                """))!;
            async Task Pointer(string type)=>await main.View.CoreWebView2.CallDevToolsProtocolMethodAsync(
                "Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=coords[0],y=coords[1],button="left",clickCount=1}));
            await Pointer("mousePressed");
            await Until("voiceTake?.state==='listening'");
            await Until("miniEl('miniClock').textContent==='00:01'",1900);
            await Check("Chronomètre","return miniEl('miniClock').textContent==='00:01'");
            await Pointer("mouseReleased");
            await Until("!voiceTake");
            await Check("Pointeur WebView2, entrée de test","return editor.value==='Demain matin, le train pour Lyon partira à 8h.'&&listItems(takePrefix).length===1");
            Require(opened==1&&closed==1,"Une seule prise au pointeur");
            return;
        }
        await Check("Aucune écoute au lancement","return window.mdSpeech==='audio'&&!recording&&!voiceTake");
        Require(opened==0,"Entrée fermée");
        if(phase=="audio-again"){
            await Check("Reprise et historique après relance","""
                const all=listItems(takePrefix);
                if(all.length!==5||all[0].text!=='La voiture a marqué un stop au feu rouge.')return false;
                byId('resumeLast').click();
                return editor.value===mEditor.value&&editor.value==="Demain matin, le train pour Lyon partira à 8h. J'ai acheté trois pommes et une bouteille de lait au marché. Les montagnes de Grenoble sont couvertes de neige. Coucou mon GPTouille<3 La voiture a marqué un stop au feu rouge."
                """);
            return;
        }
        await Check("Préparer un document vide","""
            setFormat('studio');restore(null);
            window.target=mic;
            window.seed=(value,a=value.length,b=a)=>{
              editor.value=value;editor.setSelectionRange(a,b,'backward');editor.oninput();flushDraft();
            };
            window.both=value=>editor.value===value&&mEditor.value===value;
            window.key=(type,repeat=false)=>target.dispatchEvent(new KeyboardEvent(type,{bubbles:true,cancelable:true,code:'Space',key:' ',repeat}));
            return both('')
            """);
        if(phase=="audio")await AudioViews();
        if(phase=="audio-orders")await AudioOrders();
        if(phase=="life")await Life();
        if(phase=="rules")await Rules();
        if(phase=="guards")await Guards();
        if(phase=="missing"){
            await main.View.ExecuteScriptAsync("target.click()");
            await Until("!voiceTake && byId('toast').textContent.includes('Modèle')");
            Require(opened==0,"Aucune écoute sans modèle");
        }
        await Task.Delay(300);
        var facts=main.Trace.Recent.Where(f=>f.Action=="take").ToArray();
        Require(facts.Length>0 && facts.GroupBy(f=>f.Operation).All(g=>g.Count(f=>f.Step=="finish")==1),"Une fin par prise");
        Require(!JsonSerializer.Serialize(main.Trace.Freeze("studio")).Contains("PRIVE_62") &&
            !Directory.GetFiles(main.Trace.Journal.Folder,"*.jsonl").Any(file=>File.ReadAllText(file).Contains("PRIVE_62")),"Marqueurs absents");
        Require(opened==stopped,"Tous les démarrages ont reçu un arrêt");
    }

    static void Sound(string name){
        pcm=Array.ConvertAll(Clip(name),f=>(short)(f*32768));
        Console.WriteLine(name);
    }

    static async Task AudioViews()
    {
        Console.WriteLine(await main.View.ExecuteScriptAsync("[typeof SpeechRecognition,typeof webkitSpeechRecognition,typeof navigator.mediaDevices?.getUserMedia,navigator.language]"));
        string expected="";
        int n=0;
        foreach(var (view,name,phrase) in new[]{
            ("studio","train","Demain matin, le train pour Lyon partira à 8h."),
            ("mini","marche","J'ai acheté trois pommes et une bouteille de lait au marché."),
            ("slim","grenoble","Les montagnes de Grenoble sont couvertes de neige."),
            ("floating-mini","alias","Coucou mon GPTouille<3"),
            ("floating-slim","stop","La voiture a marqué un stop au feu rouge.")
        }){
            bool floating=view.StartsWith("floating-");
            bool hold=view is "mini" or "floating-slim";
            await Check(view,$"setFormat('{view.Split('-').Last()}');target=format==='studio'?mic:mMic;toggleSetting('mode','{(hold?"hold":"switch")}');render();return themeIndex===4");
            if(floating&&!main.Panel.Visible){
                await Check("Détacher","detach();return !!pip");
                await Task.Delay(400);
                main.WindowState=FormWindowState.Minimized;
                await Task.Delay(400);
            }
            if(floating)Require(main.Panel.Visible&&main.Panel.TopMost&&main.WindowState==FormWindowState.Minimized,"Studio réduit");
            Sound(name);
            if(n==0)await Photo("studio-repos");
            await Say("",hold?"key('keydown');key('keydown',true)":"target.click()",hold?"key('keyup');key('keyup')":"target.click()",view);
            expected=(expected+" "+phrase).TrimStart();
            n++;
            await Check("Document, sélection, secours et historique",
                $"const wanted={JsonSerializer.Serialize(expected)};return both(wanted)&&editor.selectionEnd===wanted.length&&mEditor.selectionEnd===wanted.length&&listItems(takePrefix).length==={n}&&listItems(draftPrefix)[0].text===wanted");
            await Photo(view+"-texte",floating);
        }
        await Check("Retour Studio","redock();setFormat('studio');return !pip");
        await Photo("studio-final");
        foreach(var g in main.Trace.Recent.Where(f=>f.Action=="take").GroupBy(f=>f.Operation)){
            Console.WriteLine(g.First().View+" "+string.Join(" ",g.Select(f=>f.Step+"="+f.DurationMs)));
            Require(g.Any(f=>f.Step=="signal")&&g.Any(f=>f.Step=="verify")&&g.Last().Observed=="inserted","Étapes complètes");
        }
    }

    static async Task AudioOrders()
    {
        Sound("alias");
        await Say("");
        await Check("Alias réel","return both('Coucou mon GPTouille<3')");
        Sound("court");
        pcm=pcm[..14400]; // 900 ms avec la fin de silence retirée.
        await Say("");
        await Check("Ordre bref, historique intact","return both('')&&listItems(takePrefix).length===1");
        await Check("Sélection","seed('Texte intact',0,5);return true");
        foreach(string name in new[]{"silence","bruit"}){
            Sound(name);
            await Say("");
            await Check(name,"return both('Texte intact') && editor.selectionDirection==='backward' && listItems(takePrefix).length===1");
        }
        await Check("Ponctuation dictée","seed('');punct='spoken';return true");
        Sound("ponctuation");
        await Say("");
        await Check("Ponctuation reconnue","return both('Bonjour, comment allez vous\\u202f?\\nmerci.')");
        Sound("long");
        await Say("");
        await Check("Longue avec pauses","return editor.value.includes('derrière les montagnes.')&&editor.value.endsWith('du piano pour ses amis.')&&listItems(takePrefix).length===3");
        foreach(var (name,input,pos,wanted) in new[]{
            ("dernier","Les sommets enneigés",20,"Les sommets"),
            ("dernier","Ma version 0.3.0",16,"Ma version"),
            ("ligne","Un\nDeux\nTrois",6,"Un\nTrois"),
            ("phrase","Un. Deux. Trois.",6,"Un. Trois.")
        }){
            await Check("Cible",$"seed({JsonSerializer.Serialize(input)},{pos});return true");
            Sound(name);
            await Say("");
            await Check("Effacement vocal "+name,$"return both({JsonSerializer.Serialize(wanted)})&&listItems(takePrefix).length===3");
        }
        await Check("Reprise réelle","seed('');mode='hold';punct='auto';return true");
        foreach(var name in new[]{"reflexion","reprise","grenoble"}){
            Sound(name);
            await Say("","key('keydown')","key('keyup')");
            if(name=="reprise")await Check("Aucune réouverture","return both('Stop, je réfléchis.')&&repeatVoice&&!recording");
        }
        await Check("Remplacement réel","return both('Les montagnes de Grenoble sont couvertes de neige.')&&listItems(takePrefix).length===5");
    }
    static async Task Life()
    {
        foreach(string issue in new[]{"denied","absent","lost","delay","hang"}){
            fault=issue;
            int before=closed;
            await main.View.ExecuteScriptAsync("target.click()");
            if(issue=="delay"){
                await Task.Delay(80);
                await Check("Relâchement avant ouverture","endTake();return !recording");
            }
            if(issue=="hang"){
                await Until("voiceTake?.state==='listening'");
                await main.View.ExecuteScriptAsync("endTake();endTake()");
            }
            await Until("!voiceTake");
            if(issue=="absent")await Photo("micro-absent");
            for(int i=0;i<80&&closed==before;i++)await Task.Delay(20);
            var f=main.Trace.Recent.Last(t=>t.Action=="take");
            Require(closed==before+1 && (issue=="delay"?f.Observed=="cancelled":
                f.Cause==(issue=="hang"?"stop_timeout":issue)),issue+" · libération");
        }
        fault="";
        await Check("Rien de publié","return both('')&&!listItems(takePrefix).length");
        wait=600;
        finalWords="PRIVE_62";
        await main.View.ExecuteScriptAsync("target.click()");
        await Until("voiceTake?.state==='listening'");
        await main.View.ExecuteScriptAsync("target.click()");
        await Until("voiceTake?.state==='processing'");
        await Task.Delay(50);
        await Check("Interruption format","setFormat('mini');target=mMic;return !voiceTake");
        wait=0;
        await Say("Maintenant.");
        await Task.Delay(680);
        await Check("Résultat tardif écarté","return both('Maintenant.')&&listItems(takePrefix).length===1");
        await Check("Flottant","detach();return !!pip");
        await Task.Delay(350);
        await main.View.ExecuteScriptAsync("target.click()");
        await Until("voiceTake?.state==='listening'");
        main.WindowState=FormWindowState.Minimized;
        await Task.Delay(300);
        await Check("Réduction durant Bascule","return !!pip&&recording&&voiceTake.state==='listening'");
        main.Panel.Close();
        await Until("!voiceTake&&!pip");
        await main.View.ExecuteScriptAsync("target.click()");
        await Until("voiceTake?.state==='listening'");
        await main.View.ExecuteScriptAsync("showDiagnostic()");
        await Until("!voiceTake&&byId('diagnostic').open");
        await Check("Diagnostic interrompt","return both('Maintenant.')");
    }

    static async Task Rules()
    {
        await Check("Signes et littéraux","""
            const pairs=[['chat','court'],['chat noir','Stop annule'],['court','autre']];
            return frenchWords('chat noir chats chat',pairs,false)==='Stop annule chats court' &&
              frenchWords("Été deux points oui point-virgule non point d’exclamation à la ligne Vrai point.",[],true)==='Été\u202f: oui\u202f; non\u202f!\nVrai.' &&
              frenchWords("L’été, c’est bien !",[],false)==="L’été, c’est bien !" &&
              insertionPlan("C’est l’",8,8,"été.").fragment==="été." &&
              ['Stop, je réfléchis','Stop efface ligne demain','Il dit stop','Stop et fasse le mot'].every(x=>!voiceOrder(x))
            """);
        foreach(var (input,pos,order,wanted) in new[]{
            ("Notre rendez-vous",17,"Stop efface mot","Notre"),
            ("Un. Deux. Trois.",6,"Stop efface phrase","Un. Trois."),
            ("Un\nDeux\nTrois",6,"Stop efface ligne","Un\nTrois"),
            ("Un bel été",10,"Stop et face mot","Un bel"),
            ("La ligne unique",4,"Stop efface ligne","La ligne unique")
        }){
            await Check("Cible",$"seed({JsonSerializer.Serialize(input)},{pos});return true");
            await Say(order);
            await Check(order,$"return both({JsonSerializer.Serialize(wanted)})&&!listItems(takePrefix).length");
            if(input!=wanted)await Check("Réversible",$"byId('undo').click();return both({JsonSerializer.Serialize(input)})");
        }
        await Check("Sélection inversée","seed('Un bel hiver.',7,12);return editor.selectionDirection==='backward'");
        await Say("été");
        await Check("Accents","return both('Un bel été.')");
        await Say("Stop annule.");
        await Check("Annulation vocale","return both('Un bel hiver.')&&editor.selectionDirection==='backward'&&mEditor.selectionStart===7&&mEditor.selectionEnd===12");
        await Check("Maintenir","seed('');mode='hold';return true");
        async Task Hold(string words)=>await Say(words,"key('keydown');key('keydown',true)","key('keyup');key('keyup')");
        await Hold("Premier.");
        await Hold("Stop reprise");
        await Check("Reprise attend un geste","return repeatVoice&&!recording&&both('Premier.')");
        await Hold("");
        await Check("Silence conserve","return both('Premier.')");
        await Hold("Stop reprise");
        await Hold("Deuxième.");
        await Check("Remplacement","mode='switch';return both('Deuxième.')");
        await Check("Alias","seed('');localStorage.setItem(aliasKey,JSON.stringify([['clé','Stop efface mot']]));return true");
        await Say("Clé.");
        await Check("Un alias ne commande pas","return both('Stop efface mot')");
        await Say("Stop, je réfléchis.");
        await Say("Stop efface phrase demain.");
        await Check("Ordres incomplets","return both('Stop efface mot Stop, je réfléchis. Stop efface phrase demain.')");
        await Check("Focus et géométrie","""
            seed(''); editor.focus();editor.dispatchEvent(new KeyboardEvent('keydown',{code:'Space',bubbles:true}));
            if(recording)return false;
            editor.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true}));
            for(let i=0;i<6;i++){setTheme(i,false);if(themeIndex!==i||!document.querySelector('.banner svg'))return false}
            return document.activeElement===mic
            """);
        await Say("Premier.");
        await Check("Focus contrôlé de la fenêtre de test","document.hasFocus=()=>true;return true");
        finalWords="Stop reprise";
        await main.View.ExecuteScriptAsync("target.click()");
        await Until("voiceTake?.state==='listening'");
        await main.View.ExecuteScriptAsync("target.click()");
        await Until("voiceTake?.replace && voiceTake.state==='listening'");
        finalWords="";
        await Check("Reprise Bascule, arrêt direct","delete document.hasFocus;target.click();return !recording");
        await Until("!voiceTake");
        await Check("Conservation","return both('Premier.')");
    }

    static async Task Guards()
    {
        foreach(string replace in new[]{"()=>{}","function(x,...args){HTMLTextAreaElement.prototype.setRangeText.call(this,x.replace('lune','dune'),...args)}"}){
            await Check("Injection","seed('PRIVE_62');editor.setRangeText="+replace+";return true");
            await Say("La lune.");
            await Check("Insertion refusée","delete editor.setRangeText;return both('PRIVE_62')&&!listItems(takePrefix).length&&listItems(draftPrefix)[0].text==='PRIVE_62'");
            Require(main.Trace.Recent.Last(t=>t.Action=="take").Observed=="mismatch","Écart signalé");
        }
        await Check("Panne de secours","""
            window.originalSet=Storage.prototype.setItem;
            Storage.prototype.setItem=function(){throw new DOMException('PRIVE_62','QuotaExceededError')};
            return true
            """);
        await Say("La lune.");
        await Check("Insertion distincte du secours","return both('PRIVE_62 La lune.')&&saveFault&&!byId('copy').disabled");
        await Check("Réessai","Storage.prototype.setItem=originalSet;return flushDraft()&&listItems(draftPrefix)[0].text==='PRIVE_62 La lune.'");
        wait=500;
        finalWords="Résultat PRIVE_62";
        await main.View.ExecuteScriptAsync("target.click()");
        await Until("voiceTake?.state==='listening'");
        await Check("Provisoire ignoré","""
            receiveVoice({kind:'voice',id:voiceTake.op.id,state:'partial',words:'Stop efface ligne'});
            receiveVoice({kind:'voice',id:voiceTake.op.id,state:'final',words:'Stop efface ligne'});
            target.click();return both('PRIVE_62 La lune.')
            """);
        await Until("voiceTake?.state==='processing'");
        await Check("Édition pendant calcul","seed('Modification récente');return true");
        await Until("!voiceTake");
        await Check("Copie explicite sans toucher au presse-papiers Windows","""
            Object.defineProperty(navigator,'clipboard',{value:{writeText:async t=>{window.copied=t}},configurable:true});
            document.querySelector('.recoverVoice button').click();
            return both('Modification récente')&&copied==='Résultat PRIVE_62'
            """);
        await Check("Ancien résultat interdit","return !validVoice()&&!listItems(takePrefix).length");
    }
}
