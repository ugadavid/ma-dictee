using MaDictee;
using System.Diagnostics;
using System.Text.Json;

internal static partial class Program
{
    static Process? browser;
    static int launches;
    static bool reading;
    static async Task CompareReading()
    {
        reading=true;
        await Task.Delay(350);
        Sound("lecture");
        Console.WriteLine($"Durée {pcm.Length/16} ms");
        await Check("Document comparatif","""
            setFormat('studio');window.target=mic;editor.value='Chrome\n';editor.oninput();return true
            """);
        await SelectChrome();await ChromeReady();
        var clock=Stopwatch.StartNew();
        await main.View.ExecuteScriptAsync("target.click()");
        await Until("voiceTake?.state==='listening'");
        long start=clock.ElapsedMilliseconds;
        await Until("!liveStudio.hidden && liveStudio.textContent.length>0");
        Console.WriteLine($"Ouverture {start} ms · premiers mots {clock.ElapsedMilliseconds} ms");
        await Task.Delay((int)Math.Max(0,pcm.Length/32-clock.ElapsedMilliseconds));
        await Photo("phrase-en-cours");
        await Task.Delay((int)Math.Max(0,pcm.Length/16+900-clock.ElapsedMilliseconds));
        clock.Restart();
        await main.View.ExecuteScriptAsync("target.click()");
        await Until("!voiceTake");
        Console.WriteLine($"Arrêt → DOM {clock.ElapsedMilliseconds} ms");
        await Check("Chrome validé une fois","""
            const text=listItems(takePrefix)[0]?.text;
            if(!text||text.length<35||editor.value!=='Chrome\n'+text||editor.value!==mEditor.value||
              listItems(takePrefix).length!==1||listItems(draftPrefix)[0].text!==editor.value)return false;
            editor.value+='\n\nWhisper\n';editor.oninput();selectEngine('whisper');return true
            """);
        await Until("engineName==='whisper'");
        await Say("");
        await Check("Deux résultats relus","""
            const rows=listItems(takePrefix);
            return rows.length===2&&editor.value==='Chrome\n'+rows[1].text+'\n\nWhisper\n'+rows[0].text&&
              editor.value===mEditor.value&&listItems(draftPrefix)[0].text===editor.value
            """);
        await Photo("phrase-comparee");
    }
    static async Task LaunchOnly()
    {
        await Task.Delay(350);
        await Check("Studio Minuit","setFormat('studio');return themeIndex===4");
        await SelectChrome();
        await Until("chromeState==='permission'",16000);
        await Photo("permission");
        await WindowState(false,"attente");
        await Check("Pas d’écoute","selectEngine('whisper');return !voiceTake&&!recording");
        await Until("chromeState==='off'");
        await Task.Delay(1000);
        Require(opened==0,"Compagnon installé lancé et déconnecté sans autorisation");
    }
    static async Task LiveViews()
    {
        await Task.Delay(350);
        await Check("Minuit","setFormat('studio');return themeIndex===4");
        await SelectChrome();
        await ChromeReady();
        int count=0;
        foreach(var mode in new[]{"studio","mini","slim","floating-mini"}){
            bool floating=mode.StartsWith("floating-");
            bool hold=mode is "studio" or "mini";
            await Check(mode,$"setFormat('{mode.Split('-').Last()}');toggleSetting('mode','{(hold?"hold":"switch")}');render();return !recording");
            if(floating){
                await Check("Détacher","detach();return !!pip");
                await Task.Delay(350);
                main.WindowState=FormWindowState.Minimized;
                main.Panel.Activate();main.Panel.View.Focus();
            }else {main.Activate();main.View.Focus();}
            var timer=Stopwatch.StartNew();
            await main.View.ExecuteScriptAsync(hold?"format==='studio'?beginTake():miniStart()":"mMic.click()");
            await Until("voiceTake?.state==='listening'");
            long openedAt=timer.ElapsedMilliseconds;
            await Until("recording && voiceTake.preview?.length && (format==='studio'?!liveStudio.hidden:format==='mini'?!liveMini.hidden:!takeCount.hidden&&liveMini.hidden)");
            Console.WriteLine($"écoute={openedAt} aperçu={timer.ElapsedMilliseconds}");
            await Photo("direct-"+mode,floating);
            await Task.Delay((int)Math.Max(0,4600-timer.ElapsedMilliseconds));
            timer.Restart();
            await main.View.ExecuteScriptAsync(hold?"endTake()":"mMic.click()");
            await Until("!voiceTake");
            Console.WriteLine("Arrêt → DOM "+timer.ElapsedMilliseconds+" ms");
            count++;
            await Check("Texte et sauvegardes",$"return listItems(takePrefix).length==={count}&&editor.value===mEditor.value&&listItems(draftPrefix)[0].text===editor.value&&/les montagnes de grenoble sont couvertes de neige/i.test(listItems(takePrefix)[0].text)");
        }
        Require(opened==0&&launches==1,"Un seul compagnon, aucune ouverture locale");
    }
    static void LaunchTest(string address)
    {
        launches++;
        var start=new ProcessStartInfo("node"){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
            RedirectStandardOutput=true,RedirectStandardError=true
        };
        start.ArgumentList.Add(Path.GetFullPath("../../../tests/Live.cjs"));
        if(reading)start.ArgumentList.Add("--lecture");
        browser=Process.Start(start)!;
        browser.StandardInput.WriteLine(address);
    }

    static async Task SelectChrome()
    {
        await Check("Avertissement avant liaison","""
            selectEngine('chrome');
            const dialog=(pip||window).document.querySelector('.engineOptions');
            if(!dialog?.open||!dialog.textContent.includes('distance'))return false;
            dialog.querySelector('button:last-child').click();
            return true
            """);
    }

    static async Task ChromeReady()
    {
        try{await Until("chromeState==='ready'",17500);}
        catch{
            Console.WriteLine(await main.View.ExecuteScriptAsync("chromeState"));
            if(browser?.HasExited==true)Console.WriteLine("Fin navigateur "+browser.ExitCode);
            throw;
        }
    }

    static async Task Live()
    {
        await Task.Delay(350);
        Require(launches==0&&opened==0,"Aucun compagnon ni capture au départ");
        await Check("Choix initial","setFormat('studio');return engineName==='whisper'&&themeIndex===4");
        await Photo("whisper");
        await SelectChrome();
        await ChromeReady();
        await Check("Flottant","setFormat('slim');detach();window.target=mMic;return !!pip");
        await Task.Delay(450);
        main.WindowState=FormWindowState.Minimized;
        main.Panel.Activate();main.Panel.View.Focus();
        await Task.Delay(300);
        await Photo("chrome-ready",true);
        async Task Pointer(string type)
        {
            var center=JsonSerializer.Deserialize<double[]>(await main.View.ExecuteScriptAsync("""
                (()=>{const r=mMic.getBoundingClientRect();return [r.x+r.width/2,r.y+r.height/2]})()
                """))!;
            await main.Panel.View.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",
                JsonSerializer.Serialize(new{type,x=center[0],y=center[1],button="left",clickCount=1}));
        }
        async Task Speak(string name,bool hold,int count)
        {
            await main.View.ExecuteScriptAsync(hold?"mode='hold';render()":"mode='switch';render()");
            bool focus=main.Panel.ContainsFocus;
            var clock=Stopwatch.StartNew();
            await Pointer("mousePressed");
            if(!hold)await Pointer("mouseReleased");
            await Until("voiceTake?.state==='listening'");
            long audio=clock.ElapsedMilliseconds;
            await Until("voiceTake.preview?.length&&liveMini.hidden&&!takeCount.hidden&&miniEl('meter').getBoundingClientRect().height>0");
            Console.WriteLine($"{name} écoute={audio} aperçu={clock.ElapsedMilliseconds}");
            await Check("Rien de publié pendant l’aperçu",$"return listItems(takePrefix).length==={count} && recording");
            await Photo(name+"-live",true);
            await Task.Delay((int)Math.Max(0,4400-clock.ElapsedMilliseconds));
            await Photo(name+"-stable",true);
            clock.Restart();
            if(!hold)await Pointer("mousePressed");
            await Pointer("mouseReleased");
            await Until("!voiceTake");
            Console.WriteLine("Arrêt → DOM "+clock.ElapsedMilliseconds+" ms");
            await Check("Mots réellement reconnus",$"return listItems(takePrefix).length==={count+1} && /les montagnes de grenoble sont couvertes de neige/i.test(listItems(takePrefix)[0].text)&&editor.value===mEditor.value&&listItems(draftPrefix)[0].text===editor.value");
            Require(main.WindowState==FormWindowState.Minimized&&main.Panel.Visible,"Studio réduit");
            Console.WriteLine($"Focus avant={focus} après={main.Panel.ContainsFocus}");
        }
        await Speak("fond",false,0);
        browser!.StandardInput.WriteLine("minimize");
        Require(await browser.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(4))=="minimized","Chrome réduit");
        await Speak("reduit",true,1);
        Require(opened==0,"Aucun appel à Whisper");
        await main.View.ExecuteScriptAsync("selectEngine('whisper')");
        await Until("engineName==='whisper'");
        Sound("train");
        await Say("","miniStart()","miniFinish()");
        await Check("Complément Whisper","return editor.value.endsWith('Demain matin, le train pour Lyon partira à 8h.')&&listItems(takePrefix).length===3");
        Require(opened==1&&closed==1,"Une prise locale");
        await SelectChrome();
        await ChromeReady();
        main.Panel.Activate();main.Panel.View.Focus();
        await Speak("retour",false,3);
        await Check("Retour Studio","redock();setFormat('studio');return listItems(draftPrefix)[0].text===editor.value");
        await Photo("mixte");
        foreach(var g in main.Trace.Recent.Where(f=>f.Action=="take").GroupBy(f=>f.Operation)){
            Console.WriteLine(string.Join(" ",g.Select(f=>f.Step+"/"+f.Observed+"="+f.DurationMs)));
            Require(g.Count(f=>f.Step=="finish")==1 && g.Last().Observed=="inserted","Une fin vérifiée");
        }
    }
}
