using MaDictee;
using System.Diagnostics;
using System.Text.Json;
using System.Runtime.InteropServices;

internal static partial class Program
{
    // Uniquement dans le processus de recette et sur son bureau Win32 non affiché.
    static void SyntheticBrowser(ProcessStartInfo start,string phase)
    {
        string wav=Path.GetFullPath(phase=="remote-again"?"../samples/dernier.wav":"../samples/lecture.wav");
        if(!File.Exists(wav))throw new FileNotFoundException();
        // Laisser le temps d'attendre « À l'écoute » avant la première consonne.
        if(phase is "remote-again" or "direct"){
            wav=Path.Join(Output,Guid.NewGuid()+".wav");
            using var writer=new NAudio.Wave.WaveFileWriter(wav,new NAudio.Wave.WaveFormat(16000,16,1));
            var speech=Clip(phase=="direct"?"ville":"dernier");
            writer.WriteSamples(new float[12800],0,12800);
            writer.WriteSamples(speech,0,speech.Length);
        }
        start.ArgumentList.Add("--use-fake-device-for-media-stream");
        start.ArgumentList.Add("--use-file-for-fake-audio-capture="+wav+"%noloop");
        if(phase!="remote-deny")start.ArgumentList.Add("--use-fake-ui-for-media-stream");
    }

    [DllImport("user32.dll")] static extern bool PrintWindow(nint window,nint dc,int flags);
    static async Task WindowState(bool minimized,string name)
    {
        var c=main.Companion;
        for(int i=0;i<60&&c.Result!=(minimized?"minimized":"visible");i++)await Task.Delay(45);
        var h=c.Handle;
        Console.WriteLine($"{name} · {c.Result} · fenêtre {h} · focus Studio={main.ContainsFocus} compagnon={CompanionWindow.GetForegroundWindow()==h}");
        Require(h!=0&&CompanionWindow.IsIconic(h)==minimized&&c.Result==(minimized?"minimized":"visible"),"État Windows relu");
        if(minimized)return;
        await Task.Delay(450);
        var size=CompanionWindow.Measure(h);
        Console.WriteLine(size);
        using var bitmap=new Bitmap(size.Width,size.Height);
        using(var g=Graphics.FromImage(bitmap)){
            nint dc=g.GetHdc();
            try{Require(PrintWindow(h,dc,2),"Capture de la seule fenêtre de recette");}
            finally{g.ReleaseHdc(dc);}
        }
        bitmap.Save(Path.Join(Output,name+".png"),System.Drawing.Imaging.ImageFormat.Png);
    }

    static async Task Remote(string phase)
    {
        await Task.Delay(300);
        using var neighbour=phase=="remote"?await Neighbour():null;
        if(phase=="remote-read"){await RemoteRead();return;}
        if(phase=="remote-local"){await RemoteLocal();return;}
        if(phase=="remote-keys"){await RemoteKeys();return;}
        if(phase=="remote-deny"){
            await Until("chromeState==='permission'");
            await WindowState(false,"revoque");
            await Check("Pas de prise à la relance","return !recording&&!voiceTake");
        }else{
            if(phase=="remote"){
                await Check("Aucune écoute","return engineName==='whisper'&&!recording");
                await SelectChrome();
            }
            await ChromeReady();
            await WindowState(true,"auto");
            if(phase=="remote-again"){
                await Check("Texte exact après relance","""
                    const rows=listItems(takePrefix);
                    byId('resumeLast').click();
                    return !recording&&!voiceTake&&rows.length===1&&editor.value===rows[0].text&&editor.value===mEditor.value&&/50/.test(editor.value)
                    """);
                await Check("Ordre après reprise du document","""
                    setFormat('slim');toggleSetting('mode','switch');
                    window.beforeOrder=editor.value;mEditor.setSelectionRange(editor.value.length,editor.value.length);
                    mMic.click();return recording
                    """);
                await Until("voiceTake?.state==='listening'");
                await Task.Delay((int)(Clip("dernier").Length/16)+1700);
                await main.View.ExecuteScriptAsync("mMic.click()");
                await Until("!voiceTake");
                await Photo("07-ordre");
                await main.View.ExecuteScriptAsync("setFormat('studio')");
                await Photo("08-effet");
                await Check("Ordre vocal reconnu et vérifié","""
                    return feedback?.text.includes('Dernier mot effacé')&&editor.value===beforeOrder.replace(/ 12,50\s*€\s*$/,'')&&
                      mEditor.value===editor.value&&listItems(takePrefix).length===1&&listItems(draftPrefix)[0].text===editor.value
                    """);
                return;
            }
            await Check("Paramètres","setFormat('studio');byId('openSettings').click();return byId('settings').open&&!byId('recallChrome').hidden");
            await Photo("parametres");
            await Check("Rappel","byId('recallChrome').click();byId('settings').close();return engineName==='chrome'");
            await WindowState(false,"compact");
            await Task.Delay(600);
            Require(!CompanionWindow.IsIconic(main.Companion.Handle),"Rappel persistant");
            await Check("Whisper","selectEngine('whisper');return !voiceTake");
            await Until("chromeState==='off'");
            await Task.Delay(1400);
            await SelectChrome();await ChromeReady();
            await WindowState(true,"retour");
            await Crossing();
            Require(neighbour!=null&&!neighbour.HasExited&&!CompanionWindow.IsIconic(neighbour.MainWindowHandle),"Autre Chrome intact après la dictée");
        }
        await main.View.ExecuteScriptAsync("if(chromeState!=='ready')selectEngine('whisper')");
    }

    sealed class SampleChrome(Process process,nint handle):IDisposable
    {
        public nint MainWindowHandle=>handle;
        public bool HasExited=>process.HasExited;
        public void Dispose(){
            if(!process.HasExited&&process.MainWindowHandle==handle)process.CloseMainWindow();
            process.Dispose();
        }
    }

    static async Task<SampleChrome> Neighbour()
    {
        string browser=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Google","Chrome","Application","chrome.exe");
        var windows=new CompanionWindow(_=>{},main.Trace,_=>{});
        string marker=windows.Prepare(browser,"").TrimStart(':');
        async Task<SampleChrome> Open(){
            string folder=Directory.CreateDirectory(Path.Join(Output,Guid.NewGuid().ToString())).FullName;
            string html=Path.Join(folder,"témoin.html");
            File.WriteAllText(html,"<meta charset=utf-8><title>Alpes · "+marker+"</title>Profil fictif");
            var start=new ProcessStartInfo(browser){UseShellExecute=false};
            foreach(var option in new[]{"--user-data-dir="+Path.Join(folder,"temoin"),"--no-first-run",
                "--no-default-browser-check","--app="+new Uri(html).AbsoluteUri})start.ArgumentList.Add(option);
            var child=Process.Start(start)!;
            for(int i=0;i<80&&child.MainWindowHandle==0;i++){child.Refresh();await Task.Delay(60);}
            for(int i=0;i<60&&!child.HasExited;i++){
                child.Refresh();
                if(child.MainWindowTitle=="Alpes · "+marker)break;
                await Task.Delay(75);
            }
            Console.WriteLine($"Chrome fictif · titre attendu={child.MainWindowTitle=="Alpes · "+marker} · longueur={child.MainWindowTitle.Length} · handle {child.MainWindowHandle} · unique {CompanionWindow.Find(marker,browser)}");
            return new(child,child.MainWindowHandle);
        }
        var first=await Open();
        try{
        Require(first.MainWindowHandle!=0&&CompanionWindow.Find(marker,browser)==first.MainWindowHandle,"Profil Chrome factice ciblé");
        windows.Update("ready");
        await Task.Delay(1400);
        Require(windows.Result=="manual"&&!CompanionWindow.IsIconic(first.MainWindowHandle),"Réduction sans effet détectée");
        using var second=await Open();
        Require(second.MainWindowHandle!=0&&CompanionWindow.Find(marker,browser)==0,"Deux titres identiques refusés");
        var before=CompanionWindow.Measure(first.MainWindowHandle);
        windows.Recall();
        await Task.Delay(1700);
        Require(windows.Result=="manual"&&before==CompanionWindow.Measure(first.MainWindowHandle)&&
            !CompanionWindow.IsIconic(first.MainWindowHandle)&&!CompanionWindow.IsIconic(second.MainWindowHandle),"Aucune manipulation en cas d’ambiguïté");
        return first;
        }catch{first.Dispose();throw;}
    }

    static async Task Crossing()
    {
        await Check("Bascule","window.original=pad.value;setFormat('slim');toggleSetting('mode','switch');detach();return !!pip");
        await Task.Delay(450);
        main.WindowState=FormWindowState.Minimized;
        main.Panel.Activate();main.Panel.View.Focus();
        await Task.Delay(200);
        var clock=Stopwatch.StartNew();
        await ClickPanel("mMic");
        await Until("voiceTake?.state==='listening'");
        long listening=clock.ElapsedMilliseconds;
        await Until("voiceTake.preview?.length>0 && !takeCount.hidden");
        Console.WriteLine($"Écoute {listening} ms · premiers mots {clock.ElapsedMilliseconds} ms");
        await Check("Aucun mot dans la Capsule","""
            window.first=voiceTake.preview;window.uidA=voiceTake.op.id;
            return !editor.value&&liveMini.hidden&&miniEl('meter').getBoundingClientRect().height>0&&takeCount.textContent===countWords(wordCount(first))
            """);
        await Photo("01-capsule",true);
        await ClickPanel("miniEl('unfold')");
        await Until("format==='mini'&&!liveMini.hidden&&pip.innerHeight===352");
        await Until("voiceTake.preview.length>first.length+15");
        await Photo("02-mini",true);
        await ClickPanel("miniEl('shrink')");
        await Until("format==='slim'&&pip.innerHeight===76");
        await Task.Delay(500);
        await Photo("03-retour",true);
        await ClickPanel("miniEl('unfold')");
        await Until("format==='mini'&&!liveMini.hidden&&pip.innerHeight===352");
        await Task.Delay(800);
        await Photo("04-suite",true);
        await ClickPanel("miniEl('shrink')");
        await Until("format==='slim'&&pip.innerHeight===76");
        await Check("Même prise sans publication","return recording&&voiceTake.op.id===uidA&&!editor.value&&!listItems(takePrefix).length&&pad.value===original");
        await Task.Delay((int)Math.Max(0,7700-clock.ElapsedMilliseconds));
        Console.WriteLine($"Arrêt demandé à {clock.ElapsedMilliseconds} ms");
        clock.Restart();
        await ClickPanel("mMic");
        await Until("!voiceTake");
        Console.WriteLine($"Arrêt → DOM {clock.ElapsedMilliseconds} ms");
        await Photo("05-ajout",true);
        await Check("Derniers mots et insertion unique","""
            const rows=listItems(takePrefix);
            return rows.length===1&&/grenoble/i.test(editor.value)&&/mer/i.test(editor.value)&&/50/.test(editor.value)&&
              rows[0].text===editor.value&&mEditor.value===editor.value&&listItems(draftPrefix)[0].text===editor.value&&
              feedback.text.includes(countWords(wordCount(editor.value)))&&pad.value===original
            """);
        Require(CompanionWindow.IsIconic(main.Companion.Handle)&&main.WindowState==FormWindowState.Minimized&&main.Panel.TopMost&&main.Panel.Visible,"Chrome et Studio réduits, flottant au premier plan");
        var facts=main.Trace.Recent.Where(f=>f.Action=="take").ToArray();
        Console.WriteLine(string.Join(" ",facts.Select(f=>f.Step+"/"+f.Observed+"="+f.DurationMs)));
        Require(facts.Select(f=>f.Operation).Distinct().Count()==1&&facts.Count(f=>f.Step=="open")==1&&
            facts.Count(f=>f.Step=="move")==4&&facts.Count(f=>f.Step=="release")==1&&facts.Count(f=>f.Step=="finish")==1&&facts.Last().Observed=="inserted","Une prise vérifiée");
        await Check("Studio","redock();setFormat('studio');return editor.value===mEditor.value");
        await Photo("06-document");
    }
    static async Task ClickPanel(string element)
    {
        var xy=JsonSerializer.Deserialize<double[]>(await main.View.ExecuteScriptAsync(
            "(()=>{const r="+element+".getBoundingClientRect();return [r.x+r.width/2,r.y+r.height/2]})()"))!;
        foreach(string type in new[]{"mousePressed","mouseReleased"})
            await main.Panel.View.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",
                JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",clickCount=1}));
    }
    static async Task RemoteRead()
    {
        await SelectChrome();await Connect();
        await Check("Un ordre sans Stop reste du texte","return voiceOrder('top efface le dernier mot')===null");
        await Check("Correction au milieu","""
            window.prefix=('La Bastille domine le centre de Grenoble.\n').repeat(30)+'Nous retrouvons ';
            window.suffix=' sur les quais de l’Isère.\n'+('Les cinq bulles montent vers le fort.\n').repeat(35);
            window.original=prefix+'demain'+suffix;
            editor.value=original;editor.oninput();setFormat('mini');mode='hold';render();
            mEditor.setSelectionRange(prefix.length,prefix.length+6,'backward');
            mEditor.scrollTop=1550;window.oldScroll=mEditor.scrollTop;
            saveCaret();flushDraft();
            return themeIndex===4&&mEditor.selectionDirection==='backward'&&oldScroll>0
            """);
        await Begin();
        await Parts("","Stop efface mot");
        await Until("takeCount.textContent==='3 mots'");
        await Parts("","à Grenoble");
        await Until("takeCount.textContent==='2 mots'");
        await Event("parts",Array.Empty<object>());
        await Until("takeCount.textContent==='0 mot'&&liveMini.hidden");
        await Parts("nos amis près du pont","avant de prendre le téléphérique");
        await Until("!liveMini.hidden&&liveMini.scrollTop>0");
        await Check("Aperçu fidèle sans effet","""
            const [a,b,c,marker,d]=liveMini.children;
            const y=marker.getBoundingClientRect().top, r=mEditor.getBoundingClientRect();
            return getComputedStyle(b).fontStyle==='normal'&&getComputedStyle(c).fontStyle==='italic'&&
              a.textContent===prefix&&d.textContent===suffix&&y>=r.top&&y<r.bottom&&
              editor.value===original&&mEditor.value===original&&listItems(draftPrefix)[0].text===original&&!listItems(takePrefix).length
            """);
        await Photo("long-mini");
        await main.View.ExecuteScriptAsync("liveMini.scrollTop=50");
        await Until("!liveMini.back.hidden");
        await Parts("nos amis près du pont","avant le départ <img src=x>");
        await Until("liveMini.textContent.includes('<img')");
        await Check("Lecture libre et texte littéral","return liveMini.scrollTop===50&&!liveMini.querySelector('img')");
        await Photo("lecture-libre");
        await Check("Relecture au retour","miniEl('shrink').click();miniEl('unfold').click();return liveMini.scrollTop===50&&!liveMini.back.hidden");
        await Check("Retour au direct","liveMini.back.click();return liveMini.back.hidden&&liveMini.scrollTop>50");
        await Check("Sans nouvel événement","""
            const id=voiceTake.op.id;
            for(let i=0;i<3;i++){
              miniEl('shrink').click();
              if(format!=='slim'||!liveMini.hidden||!recording)return false;
              miniEl('unfold').click();
              if(liveMini.hidden||!liveMini.textContent.includes('avant le départ')||voiceTake.op.id!==id)return false;
            }
            return true
            """);
        await Release();
        await Event("parts",new[]{new object[]{true,"nos amis près du pont"},new object[]{true,"avant le départ"}});
        await End();
        await Check("Sélection remplacée","return feedback.text.includes('Sélection remplacée')&&editor.value===prefix+'nos amis près du pont avant le départ'+suffix&&listItems(takePrefix).length===1");
        await Photo("remplacement");
        await Dictate("Stop annule");
        await Check("Annulation, sens et défilement","return mEditor.value===original&&mEditor.selectionDirection==='backward'&&mEditor.scrollTop===oldScroll&&mEditor.selectionStart===prefix.length");
        await Check("Studio","setFormat('studio');return editor.selectionDirection==='backward'");
        await Begin();await Parts("nos amis près du pont","avant le départ");
        await Until("!liveStudio.hidden&&liveStudio.scrollTop>0");
        await Photo("long-studio");
        main.ClientSize=new Size(640,660);
        await Task.Delay(350);
        await Check("Studio étroit","""
            return getComputedStyle(liveStudio).padding===getComputedStyle(editor).padding&&
              byId('wave').getBoundingClientRect().height>0&&byId('clock').offsetWidth>0&&
              byId('shortcut').offsetWidth>0&&byId('shortcut').dataset.source.includes('8 mots')&&
              mic.getBoundingClientRect().right<=innerWidth
            """);
        await Photo("studio-etroit");
        main.ClientSize=new Size(929,973);
        await Task.Delay(250);
        await Release();await Event("parts",new[]{new object[]{true,"nos amis près du pont"},new object[]{true,"avant le départ"}});await End();
        await Check("Même rendu dans Studio","return editor.value===prefix+'nos amis près du pont avant le départ'+suffix&&editor.value===mEditor.value");
        await Check("Capsule détachée","editor.value='';editor.oninput();setFormat('slim');detach();return !!pip");
        await Task.Delay(350);
        await Dictate("Coucou mon compagnon.");
        await Check("Compte après alias","return editor.value==='Coucou mon GPTouille<3'&&feedback.text.includes(countWords(wordCount(editor.value)))");
        await Photo("alias",true);
        await Dictate("Stop, efface le dernier mot");
        var watch=Stopwatch.StartNew();
        await Check("Effet réel","return editor.value==='Coucou mon GPTouille'&&feedback.text.includes('Dernier mot effacé')");
        await Photo("efface",true);
        await Until("feedback===null");
        Console.WriteLine($"Retour {watch.ElapsedMilliseconds} ms");
        Require(watch.ElapsedMilliseconds is >=2000 and <=3000,"Durée du retour");
        await Dictate("Stop efface ligne");
        await Check("Ligne unique","return !feedback&&editor.value==='Coucou mon GPTouille'");
        await Dictate("Grenoble");
        await Check("Singulier","return feedback.text==='✓ 1 mot ajouté'");
        await Dictate("Stop reprise");
        await Check("Reprise armée","return repeatVoice&&!feedback&&miniEl('miniStatus').textContent==='Reprise prête'");
        await Dictate("Lyon");
        await Check("Reprise appliquée","return editor.value.endsWith('Lyon')&&feedback.text.includes('Reprise appliquée')");
        await Begin();await Task.Delay(2600);
        await Check("Ancien délai sans effet","return recording&&miniEl('miniStatus').textContent==='À l’écoute'");
        await Release();await End();
        await Check("Silence","return feedback.text.includes('Aucune parole')");
        await Check("Secours indisponible","""
            window.save=Storage.prototype.setItem;
            Storage.prototype.setItem=function(key,value){if(!key.startsWith(draftPrefix))save.call(this,key,value)};
            return true
            """);
        await Dictate("Sur les quais.");
        await Task.Delay(2850);
        await Check("Alerte durable, copie possible","return saveFault&&feedback.issue&&!miniEl('capCopy').disabled&&editor.value.endsWith('Sur les quais.')");
        await Photo("secours",true);
        await Check("Réessai","Storage.prototype.setItem=save;return flushDraft()");
    }
    static async Task RemoteLocal()
    {
        Sound("grenoble");
        await Check("Départ","setFormat('slim');window.target=mMic;return engineName==='whisper'");
        int total=0;
        foreach(bool detached in new[]{false,true}){
            if(detached){
                await Check("Flottant","detach();return !!pip");await Task.Delay(350);
                main.WindowState=FormWindowState.Minimized;
                main.Panel.Activate();main.Panel.View.Focus();
            }
            foreach(bool hold in new[]{false,true}){
                await Check("Geste","toggleSetting('mode','"+(hold?"hold":"switch")+"');mMic.focus();return !voiceTake");
                await Gesture(hold,true);
                await Until("voiceTake?.state==='listening'");
                await Check("Avant arrêt","window.firstId=voiceTake.op.id;return takeCount.textContent==='Après arrêt'&&liveMini.hidden");
                for(int i=0;i<2;i++){
                    await Check("Mini","miniEl('unfold').click();return voiceTake.op.id===firstId&&format==='mini'");
                    if(detached)await Until("pip.innerHeight===352");
                    await Check("Capsule","miniEl('shrink').click();return voiceTake.op.id===firstId&&format==='slim'");
                    if(detached&&i==0)await Until("pip.innerHeight===76");
                }
                await Gesture(hold,false);
                await Until("!voiceTake");
                total++;
                await Check("Texte et compte Whisper",$"""
                    return editor.value===Array({total}).fill('Les montagnes de Grenoble sont couvertes de neige.').join(' ')&&
                      editor.value===mEditor.value&&listItems(takePrefix).length==={total}&&feedback.text==='✓ 8 mots ajoutés'
                    """);
                Require(opened==total&&stopped==total&&closed==total,"Un seul flux et un arrêt");
            }
        }
        await Photo("whisper-fin",true);
    }

    static async Task Gesture(bool space,bool start)
    {
        if(!space){await main.View.ExecuteScriptAsync("mMic.click()");return;}
        var view=main.Panel.Visible?main.Panel.View:main.View;
        await view.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{
            type=start?"rawKeyDown":"keyUp",windowsVirtualKeyCode=32,key=" ",code="Space"
        }));
    }

    static async Task RemoteKeys()
    {
        await SelectChrome();await Connect();
        await Check("Départ","setFormat('slim');toggleSetting('mode','hold');return true");
        foreach(bool detached in new[]{false,true}){
            if(detached){
                await Check("Flottant","detach();return !!pip");await Task.Delay(350);
                main.WindowState=FormWindowState.Minimized;
                main.Panel.Activate();main.Panel.View.Focus();
            }
            await main.View.ExecuteScriptAsync("mMic.focus()");
            await Gesture(true,true);
            var cmd=await ReadCommand("start");
            operation=cmd[1].GetGuid();sequence=0;
            await Event("granted");await Event("audio");await Parts("au pied","du fort");
            await Until("voiceTake?.preview==='au pied du fort'");
            await Check("Espace tenu","miniEl('unfold').click();return format==='mini'&&recording&&!liveMini.hidden");
            await Gesture(true,false);
            Require((await ReadCommand("stop"))[1].GetGuid()==operation,"Relâché sur la bonne prise");
            await Check("Retour pendant arrêt","miniEl('shrink').click();return format==='slim'&&voiceTake.state==='closing'");
            await Event("released");await Event("parts",new[]{new object[]{true,"au pied"},new object[]{true,"du fort"}});await End();
            await Check("Commande unique","return editor.value.endsWith('au pied du fort')");

            var core=(detached?main.Panel.View:main.View).CoreWebView2;
            var point=JsonSerializer.Deserialize<double[]>(await main.View.ExecuteScriptAsync(
                "(()=>{const r=mMic.getBoundingClientRect();return [r.x+r.width/2,r.y+r.height/2]})()"))!;
            async Task Pointer(bool down)=>await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",
                JsonSerializer.Serialize(new{type=down?"mousePressed":"mouseReleased",x=point[0],y=point[1],button="left",buttons=down?1:0,clickCount=1}));
            await Pointer(true);
            operation=(await ReadCommand("start"))[1].GetGuid();sequence=0;
            await Event("granted");await Event("audio");
            await Until("recording");
            await Check("Capture pointeur protégée","setFormat('mini');return recording&&format==='slim'&&miniEl('miniToast').textContent.includes('Relâche')");
            await Pointer(false);
            Require((await ReadCommand("stop"))[1].GetGuid()==operation,"Arrêt au relâchement du pointeur");
            await Event("released");await End();
            await Begin();
            await core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","""{"type":"rawKeyDown","key":"Escape","code":"Escape","windowsVirtualKeyCode":27}""");
            await ReadCommand("cancel");await Event("released");await End("aborted");
            await Task.Delay(120);
            await Begin();
            await main.View.ExecuteScriptAsync("voiceBlur()");
            await ReadCommand("cancel");await Event("released");await End("aborted");
            await Task.Delay(120);
        }
        Require(main.Trace.Recent.Where(f=>f.Action=="take").GroupBy(f=>f.Operation).All(g=>g.Count(f=>f.Step=="finish")==1),"Aucune double fin");
    }
}
