using MaDictee;
using System.Net.WebSockets;
using System.Text.Json;

internal static partial class Program
{
    static readonly string[] DualPhases=["compare-a","units","remote","remote-again","remote-deny","remote-read","remote-local","remote-keys","chrome-live","chrome-views","chrome-reading","duo","duo-again","segments","interruptions","proof"];
    static int RunDual(string[] phases)
    {
        int failed=0;
        string profile="";
        foreach(var phase in phases){
            if(phase is not ("duo-again" or "remote-again" or "remote-deny"))profile=Guid.NewGuid().ToString();
            if(TestDesktop.Run(phase,profile,Output)!=0)failed++;
            Thread.Sleep(650);
        }
        Console.WriteLine($"Moteurs · {failed} phase(s) en échec");
        return failed==0?0:1;
    }

    const string Origin="http://127.0.0.1:48931";
    static string? pair;
    static ClientWebSocket client=null!;
    static Guid operation;
    static int sequence;

    static async Task Connect(bool rejects=false)
    {
        for(int i=0;i<200&&pair==null;i++)await Task.Delay(20);
        Require(pair!=null,"Adresse de test reçue");
        var key=new Uri(pair!).Fragment[1..];
        pair=null;
        async Task<ClientWebSocket> Open(string origin,string token)
        {
            var ws=new ClientWebSocket();
            ws.Options.SetRequestHeader("Origin",origin);
            ws.Options.AddSubProtocol(token);
            using var timeout=new CancellationTokenSource(3000);
            try{await ws.ConnectAsync(new Uri("ws://127.0.0.1:48931/speech"),timeout.Token);}
            catch{ws.Dispose();throw;}
            return ws;
        }
        async Task Reject(string origin,string token){
            try{using var other=await Open(origin,token);}
            catch(WebSocketException){return;}
            throw new Exception("Connexion inattendue");
        }
        if(rejects){
            await Reject("https://autre.example",key);
            await Reject(Origin,"md.invalide");
            using var http=new HttpClient(new HttpClientHandler{UseProxy=false});
            http.DefaultRequestHeaders.Host="autre.example";
            Require((int)(await http.GetAsync(Origin)).StatusCode==403,"Hôte étranger refusé");
        }
        client=await Open(Origin,key);
        if(rejects){await Reject(Origin,key);Console.WriteLine("OK origine, clé et second client refusés");}
        await Packet(new[]{"ready"});
        await ChromeReady();
    }

    static async Task Packet(object row)
    {
        await client.SendAsync(JsonSerializer.SerializeToUtf8Bytes(row).AsMemory(),WebSocketMessageType.Text,true,CancellationToken.None);
    }
    static async Task<JsonElement> ReadCommand(string expected)
    {
        using var limit=new CancellationTokenSource(3500);
        byte[] data=new byte[512];
        while(true){
            var received=await client.ReceiveAsync(data.AsMemory(),limit.Token);
            if(!received.EndOfMessage||received.MessageType!=WebSocketMessageType.Text)throw new Exception("Trame inattendue");
            using var json=JsonDocument.Parse(data.AsMemory(0,received.Count));
            var a=json.RootElement;
            if(a[0].GetString()=="ping")continue;
            Require(a[0].GetString()==expected,"Commande "+expected,false);
            return a.Clone();
        }
    }
    static Task Event(string type,object? data=null)=>Packet(new object?[]{operation,++sequence,type,data});
    static Task Parts(string confirmed,string guess="")
    {
        List<object[]> parts=[];
        if(confirmed!="")parts.Add([true,confirmed]);
        if(guess!="")parts.Add([false,guess]);
        return Event("parts",parts);
    }
    static async Task Begin(bool capture=true)
    {
        await main.View.ExecuteScriptAsync("format==='studio'?beginTake():miniStart()");
        var cmd=await ReadCommand("start");
        operation=cmd[1].GetGuid();
        sequence=0;
        if(!capture)return;
        await Event("granted");await Event("started");await Event("audio");
        await Until("voiceTake?.state==='listening'");
    }
    static async Task Release()
    {
        await main.View.ExecuteScriptAsync("endTake();endTake()");
        var cmd=await ReadCommand("stop");
        Require(cmd[1].GetGuid()==operation,"Même UUID",false);
        await Event("released");
    }
    static async Task End(string reason="ok"){
        await Event("end",reason);
        await Until("!voiceTake");
    }
    static async Task Dictate(string text){
        await Begin();await Parts(text);await Release();await End();
    }

    static async Task CheckDual(string phase)
    {
        if(phase=="compare-a"){
            await Task.Delay(400);
            Sound("grenoble");
            await Check("A · Capsule","setFormat('slim');toggleSetting('mode','switch');detach();return !!pip");
            await Until("pip.innerWidth===375");
            await Task.Delay(430);
            await main.View.ExecuteScriptAsync("destination('external')");
            await Until("externalMode");
            await Photo("temoin",true);
            await main.View.ExecuteScriptAsync("mMic.click()");
            await Until("!!pip.document.querySelector('.engineOptions')");
            await Photo("refus",true);
            Require(opened==0,"A · refus sans ouverture");
            await main.View.ExecuteScriptAsync("pip.document.querySelector('.engineOptions button').click()");
            await Until("!externalMode");
            await Say("Grenoble","mMic.click()","mMic.click()");
            await Check("A · transcription interne","return editor.value==='Grenoble'&&!externalMode");
            return;
        }
        Console.WriteLine(phase);
        await Task.Delay(300);
        if(phase=="duo-again"){
            await Connect();
            await Check("Préférence Chrome restaurée sans prise","return !recording&&engineName==='chrome'&&listItems(takePrefix).length===10");
            await Check("Reprise exacte des dix prises","""
                const doc=Array(5).fill('À Grenoble. Les montagnes de Grenoble sont couvertes de neige.').join(' ');
                byId('resumeLast').click();return editor.value===doc&&mEditor.value===doc&&editor.selectionEnd===doc.length
                """);
            return;
        }
        await Check("Whisper par défaut","""
            setFormat('studio');window.target=mic;
            window.seed=(v,a=v.length,b=a)=>{editor.value=v;editor.setSelectionRange(a,b,'backward');editor.oninput();flushDraft()};
            window.both=t=>editor.value===t&&mEditor.value===t;
            return engineName==='whisper' && !editor.value
            """);
        await SelectChrome();await Connect(phase=="segments");
        switch(phase){
            case "units":await Units();break;
            case "duo":await BothEngines();break;
            case "segments":await SegmentRules();break;
            case "interruptions":await Breaks();break;
            case "proof":await Proof();break;
        }
        await Task.Delay(200);
        var facts=main.Trace.Recent.Where(f=>f.Action=="take").ToArray();
        Require(facts.Length>0&&facts.GroupBy(f=>f.Operation).All(g=>g.Count(f=>f.Step=="finish")==1),"Une seule fin par UUID");
        Require(!JsonSerializer.Serialize(main.Trace.Freeze("studio")).Contains("SECRET_TEST")&&
            !Directory.GetFiles(main.Trace.Journal.Folder,"*.jsonl").Any(f=>File.ReadAllText(f).Contains("SECRET_TEST")),"Diagnostic sans marqueur");
        if(phase=="interruptions"){
            var id=facts.Single(f=>f.Cause=="network").Operation;
            Console.WriteLine(string.Join(" ",facts.Where(f=>f.Operation==id).Select(f=>f.Step+"/"+f.Observed+"="+f.DurationMs)));
        }
    }
    static async Task BothEngines()
    {
        int count=0;
        foreach(string view in new[]{"studio","mini","slim","floating-mini","floating-slim"}){
            await Check(view,$"setFormat('{view.Split('-').Last()}');target=format==='studio'?mic:mMic;return true");
            bool floating=view.StartsWith("floating-");
            if(floating&&!main.Panel.Visible){
                await Check("Détacher","detach();return !!pip");
                await Task.Delay(400);main.WindowState=FormWindowState.Minimized;
            }
            await Dictate("À Grenoble.");
            if(view=="floating-slim"){
                await Check("Accès une main","engineChip.click();return pip.document.querySelector('.engineOptions').open");
                await Photo("choix",true);
                await main.View.ExecuteScriptAsync("pip.document.querySelector('.engineOptions button').click()");
            }else await main.View.ExecuteScriptAsync("selectEngine('whisper')");
            await Until("engineName==='whisper'");
            await ReadCommand("bye");client.Dispose();
            Sound("grenoble");
            await Say("");
            count+=2;
            await Check("Deux prises, même document",$"return listItems(takePrefix).length==={count}&&both(Array({count/2}).fill('À Grenoble. Les montagnes de Grenoble sont couvertes de neige.').join(' '))");
            await SelectChrome();await Connect();
            if(floating)Require(main.WindowState==FormWindowState.Minimized,"Choix sans restaurer Studio");
        }
        Require(opened==5&&closed==5,"Cinq ouvertures locales exactement");
    }
    static async Task SegmentRules()
    {
        await Check("Sélection","seed('Ici demain matin',4,10);return true");
        await Begin();
        await Parts("","Stop efface mot");
        await Until("liveStudio.querySelector('i').textContent==='Stop efface mot'");
        await Check("Aucun effet du provisoire","selectEngine('whisper');return both('Ici demain matin')&&!listItems(takePrefix).length&&engineName==='chrome'");
        await Parts("","à Grenoble demain");
        await Parts("","à Grenoble");
        await Packet(new object[]{operation,sequence,"parts",new[]{new object[]{true,"Stop efface ligne"}}});
        await Event("parts",Array.Empty<object>());
        await Until("liveStudio.hidden");
        await Release();
        await Parts("à Grenoble");
        await End();
        await Event("end","ok");
        await Check("Résultat tardif avant fin, une insertion","return both('Ici à Grenoble matin')&&editor.selectionEnd===14&&listItems(takePrefix).length===1");
        await Dictate("Stop annule.");
        await Check("Retour sélection inversée","return both('Ici demain matin')&&editor.selectionDirection==='backward'&&mEditor.selectionEnd===10");
        Guid old=operation;
        await Check("Français","seed('');return true");
        await Begin();
        await Packet(new object[]{old,99,"parts",new[]{new object[]{true,"Stop efface ligne"}}});
        await Parts("le maire","va à la montagne");
        await Event("parts",new[]{new object[]{true,"le maire"},new object[]{true,"va à la mer"},new object[]{false,"à midi"}});
        await Event("parts",new[]{new object[]{true,"le maire"},new object[]{true,"va à la mer"},new object[]{true,"à 8 h pour 12,50 €"}});
        await Release();await End();
        await Check("Heure et prix","return both('le maire va à la mer à 8 h pour 12,50 €')");
        await Dictate("Stop efface ligne");
        await Check("Ligne unique conservée","return both('le maire va à la mer à 8 h pour 12,50 €')");
        await Check("Répétition","seed('');return true");
        await Begin();
        await Event("parts",new[]{new object[]{true,"oui"},new object[]{true,"oui"}});
        await Release();await End();
        await Check("Deux vrais oui","if(!both('oui oui'))return false;seed('');return true");
        await Dictate("Stop, je réfléchis.");
        await Dictate("Coucou mon compagnon.");
        await Check("Alias et texte","return both('Stop, je réfléchis. Coucou mon GPTouille<3')");
        await Check("Virgule interne","seed('');return true");
        await Dictate("Coucou, mon compagnon.");
        await Check("Limite connue","mode='hold';return both('Coucou, mon compagnon.')");
        await Dictate("Stop reprise");
        await Check("Reprise explicite","punct='spoken';return !!repeatVoice");
        await Dictate("Coucou virgule Grenoble point");
        await Check("Reprise et ponctuation","return both('Coucou, Grenoble.')");
    }
    static async Task Breaks()
    {
        await Check("Texte initial","seed('Texte intact');return true");
        await Begin(false);await Event("released");await End("not-allowed");
        await Until("chromeState==='denied'");
        await Packet(new[]{"ready"});await ChromeReady();
        await Begin(false);await Release();await End("aborted");
        await Begin();await Release();await End();
        await Check("Refus, arrêt précoce, silence","return both('Texte intact')&&!listItems(takePrefix).length");
        await Begin();await Parts("","Stop efface mot");
        await Event("released");await End("network");
        await Check("Récupération réseau","return both('Texte intact')&&document.querySelector('.recoverVoice').open");
        await Photo("reseau");
        await main.View.ExecuteScriptAsync("document.querySelector('.recoverVoice button:last-child').click()");
        await Begin();await Parts("SECRET_TEST");await Release();
        await Until("!voiceTake && chromeState==='disconnected'",9000);
        await Check("Fin absente","document.querySelector('.recoverVoice button:last-child').click();return both('Texte intact')&&!listItems(takePrefix).length");
        client.Dispose();
        await main.View.ExecuteScriptAsync("selectEngine('whisper')");
        await Until("engineName==='whisper'");
        await Say("Retour.");
        await Check("Retour hors ligne","return both('Texte intact Retour.')");
        await SelectChrome();await Connect();
        await Check("Flottant","setFormat('slim');detach();return !!pip");
        await Task.Delay(350);
        await Begin();
        main.Panel.Close();
        await ReadCommand("cancel");await Event("released");await End("aborted");
        await Until("!pip");
        await Begin();client.Abort();
        await Until("chromeState==='uncertain'&&!voiceTake");
        await Check("Pas de double écoute après coupure","selectEngine('whisper');return engineName==='chrome'&&both('Texte intact Retour.')");
        Require(opened==1,"Une seule ouverture locale");
    }
    static async Task Proof()
    {
        foreach(var substitution in new[]{false,true}){
            await Check("Insertion injectée","seed('Texte');editor.setRangeText="+(substitution?
                "function(x,...args){HTMLTextAreaElement.prototype.setRangeText.call(this,x.replace('lune','dune'),...args)}":"()=>{}")+";return true");
            await Dictate("La lune.");
            await Check("Aucun faux succès","delete editor.setRangeText;return both('Texte')&&!listItems(takePrefix).length&&listItems(draftPrefix)[0].text==='Texte'");
            Require(main.Trace.Recent.Last(f=>f.Action=="take").Observed=="mismatch","Écart attesté");
        }
        await Begin();await Release();
        await Check("Édition récente","seed('Édition récente');return true");
        await Parts("SECRET_TEST");await End();
        await Check("Conflit","document.querySelector('.recoverVoice button:last-child').click();return both('Édition récente')&&!listItems(takePrefix).length");
        await Check("Historique neutralisé","""
            window.write=Storage.prototype.setItem;
            Storage.prototype.setItem=function(k,v){if(!k.startsWith(takePrefix))write.call(this,k,v)};
            return true
            """);
        await Dictate("Premier.");
        await Check("Lecture de l’historique obligatoire","return !listItems(takePrefix).length&&both('Édition récente Premier.')");
        Require(main.Trace.Recent.Any(f=>f.Step=="archive"&&f.Observed=="failed"),"Historique non attesté");
        await Check("Secours neutralisé","Storage.prototype.setItem=function(k,v){if(!k.startsWith(draftPrefix))write.call(this,k,v)};return true");
        await Dictate("Second.");
        await Check("Secours non attesté","return saveFault&&!byId('copy').disabled&&both('Édition récente Premier. Second.')&&!prepareClose()");
        Require(main.Trace.Recent.Last(f=>f.Action=="take").Observed=="stored_partial","Succès partiel");
        await Check("Réessai","Storage.prototype.setItem=write;byId('toast').hidden=true;return flushDraft()&&listItems(draftPrefix)[0].text===editor.value");
        main.ClientSize=new Size(640,660);
        await Task.Delay(350);
        await Check("Petite largeur","return mic.getBoundingClientRect().top>0&&engineBar.getBoundingClientRect().bottom<innerHeight");
        await Photo("petit");
        main.ClientSize=new Size(1200,850);main.View.ZoomFactor=1.25;
        await Task.Delay(400);
        await Check("Six thèmes et Minuit","for(let i=0;i<6;i++){setTheme(i,false);if(themeIndex!==i)return false}setTheme(4,false);return !!document.querySelector('.banner svg')");
        await Photo("zoom125");
    }
}
