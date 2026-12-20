using MaDictee;
using Microsoft.Web.WebView2.Core;
using System.Diagnostics;

internal static partial class Program
{
    static readonly string Output = Path.GetFullPath("obj/recette");
    static Studio main = null!;
    static int result = 1;

    [STAThread]
    static int Main(string[] args)
    {
        if(args is ["--registration"])return Registration();
        if(args is ["--pipe-test",var chromeId]&&int.TryParse(chromeId,out int pid)){
            try{return ChatLink.Forward(pid).GetAwaiter().GetResult();}catch{return 2;}
        }
        if(args is ["--mesure","base" or "small-q5_1"])return Measure(args[1]).GetAwaiter().GetResult();
        string[] original = ["interrupt", "resume"];
        string[] patch = ["settings", "studio", "mini", "floating", "reopen", "early", "normal"];
        if (args is ["--recepteur"]) return Receiver.Listen();
        if (args is ["--manual"]) return TestDesktop.Run("manual",Guid.NewGuid().ToString(),Output);
        if (args is ["--checks"]) return Checks().GetAwaiter().GetResult();
        string[] diagnostic = ["studio-restart","reopen","mini-restart","reopen","floating","reopen",
            "manual","fault","access","degraded","burst"];
        Directory.CreateDirectory(Output);
        if(args is ["--chat"]){
            var id=Guid.NewGuid().ToString();
            var stdout=Console.Out;
            var stderr=Console.Error;
            try{if(Main(["chat",id])!=0)return 1;}
            finally{Console.SetOut(stdout);Console.SetError(stderr);}
            Thread.Sleep(900);
            // Le parent Node ne consomme que les ordres du banc interactif.
            Console.SetOut(TextWriter.Null);
            return TestDesktop.Run("afterchat",id,Output);
        }
        if(args is ["--restart003"]){
            var id=Guid.NewGuid().ToString();
            var stdout=Console.Out;
            var stderr=Console.Error;
            try{if(Main(["edges003",id])!=0)return 1;}
            finally{Console.SetOut(stdout);Console.SetError(stderr);}
            Thread.Sleep(900);
            return TestDesktop.Run("again003",id,Output);
        }
        if(args is ["--witness"])return RunWitness();
        if(args is ["--compare-a"])return RunDual(["compare-a"]);
        if(args is ["--units"])return RunDual(["units"]);
        if(args is ["--direct" or "--guard" or "--web" or "--liveweb" or "--edges003" or "--code" or "--chatguest" or "--chatlive"])return Main([args[0][2..],Guid.NewGuid().ToString()]);
        if(args is ["--probe003"]){
            try{Note.Fixed().GetAwaiter().GetResult();return 0;}
            catch(Exception e){Console.WriteLine(e.Message);return 1;}
        }
        if(args is ["--sonde"])return TestDesktop.Run("probe",Guid.NewGuid().ToString(),Output);
        if(args is ["--md002b"])return RunDual(["remote","remote-again","remote-deny","remote-read","remote-local","remote-keys"]);
        if(args is ["--remote"])return RunDual(["remote","remote-again","remote-deny"]);
        if(args is ["--views"])return RunDual(["remote-read","remote-local","remote-keys"]);
        if(args is ["--compagnon"])return TestDesktop.Run("companion",Guid.NewGuid().ToString(),Output);
        if(args is ["--chrome"])return RunDual(["chrome-live","chrome-views"]);
        if(args is ["--lecture"])return RunDual(["chrome-reading"]);
        if(args is ["--md002a"])return RunDual(["duo","duo-again","segments","interruptions","proof"]);
        if(args is ["--md002"])return SpeechSuite();
        if (args is ["--md001c"]) return TakeSuite();
        if (args is ["--take-edges"]) return TakeEdges();
        if (args.Length == 0 || args is ["--md001a"] or ["--md001b"])
        {
            string name = "";
            string[] phases = args.Length == 0 ? original : args[0]=="--md001a"?patch:diagnostic;
            int failed = 0;
            foreach (string phase in phases)
            {
                if (phase is not ("resume" or "reopen")) name = Guid.NewGuid().ToString();
                int code = TestDesktop.Run(phase, name, Output);
                if (phase == "interrupt" && !File.Exists(Path.Combine(Output, name, "ready"))) return 1;
                if (phase != "interrupt" && code != 0) failed++;
                if (phase is "interrupt" or "floating" or "studio-restart" or "mini-restart") Thread.Sleep(1000);
            }
            return failed == 0 ? 0 : 1;
        }
        if (args.Length != 2 || !Guid.TryParseExact(args[1], "D", out var profileId) ||
            !(args[0] is "chat" or "chatguest" or "chatlive" or "afterchat" or "probe" or "companion" or "direct" or "guard" or "web" or "liveweb" or "edges003" or "code" or "again003" || DualPhases.Contains(args[0]) || original.Contains(args[0]) || patch.Contains(args[0]) || diagnostic.Contains(args[0]) ||
              TakePhases.Contains(args[0]) || SpeechPhases.Contains(args[0]) || EdgePhases.Contains(args[0]))) return 2;
        using var log = new StreamWriter(Path.Combine(Output, $"{profileId}-{args[0]}.txt")) { AutoFlush = true };
        pipeWriter=Console.Out;
        Console.SetOut(log);
        Console.SetError(log);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        if(args[0]=="probe")return Probe(args[1]);
        string profile=Path.Combine(Output, profileId.ToString());
        if (args[0]=="degraded")
        {
            Directory.CreateDirectory(profile);
            File.WriteAllText(Path.Join(profile,"Logs"),"");
        }
        using var receiver=args[0] is "manual" or "privacy-take"?new Receiver(Path.Join(profile,"receipts")):null;
        main = args[0] is "chat" or "chatguest" or "chatlive" or "afterchat"?
            new Studio(profile,speech:Fixture(args[0]=="chat"?"chat":"direct"),chromePort:48937,configureTestBrowser:start=>SyntheticBrowser(start,"direct")):
            args[0] is "direct" or "guard" or "web" or "liveweb" or "edges003" or "code" or "again003"?
            new Studio(profile,speech:Fixture(args[0]),chromePort:48935,configureTestBrowser:start=>SyntheticBrowser(start,"direct")):
            args[0] is "remote" or "remote-again" or "remote-deny"?
            new Studio(profile,speech:Fixture("remote"),chromePort:48933,configureTestBrowser:start=>SyntheticBrowser(start,args[0])):
            args[0].StartsWith("chrome-")?new Studio(profile,speech:Fixture(args[0]),chromeLauncher:LaunchTest,chromePort:48930):
            args[0]=="companion"?new Studio(profile,speech:Fixture("local-view"),chromePort:48932):
            DualPhases.Contains(args[0])?new Studio(profile,speech:Fixture(args[0]),chromeLauncher:a=>pair=a,chromePort:48931):
            new Studio(profile,port:receiver?.Port??0,speech:SpeechPhases.Contains(args[0])?Fixture(args[0]):null);
        if (args[0] != "resume") main.ClientSize = new Size(929, 973);
        Process? webProcess=null;
        main.Shown += async (_, _) =>
        {
            try
            {
                for (int i = 0; i < 150 && (main.View.CoreWebView2 == null ||
                    await main.View.ExecuteScriptAsync("typeof prepareClose") != "\"function\""); i++)
                    await Task.Delay(100);
                var core=main.View.CoreWebView2??throw new InvalidOperationException("Initialisation de WebView2 non confirmée");
                if(args[0] is "pending-take" or "duo" or "audio" or "remote" or "remote-again" || args[0].StartsWith("take-"))
                    webProcess=Process.GetProcessById((int)core.BrowserProcessId);
                Console.WriteLine($"{Screen.AllScreens.Length} écran(s), {main.DeviceDpi} dpi, {core.Environment.BrowserVersionString}");
                if (args[0] == "interrupt")
                {
                    await Seed();
                    File.WriteAllText(Path.Combine(Output, args[1], "ready"), "OK");
                    Console.Out.Flush();
                    Process.GetCurrentProcess().Kill();
                }
                else if(args[0] is "chat" or "chatguest" or "chatlive" or "afterchat")await ChatCases(args[0]);
                else if (args[0] == "resume") await Verify();
                else if(args[0] is "direct" or "guard" or "web" or "liveweb" or "edges003" or "code" or "again003")await TestDirect(args[0]);
                else if(args[0].StartsWith("remote"))await Remote(args[0]);
                else if (args[0]=="chrome-live") await Live();
                else if (args[0]=="companion")await LaunchOnly();
                else if (args[0]=="chrome-views") await LiveViews();
                else if (args[0]=="chrome-reading")await CompareReading();
                else if (DualPhases.Contains(args[0]))await CheckDual(args[0]);
                else if (SpeechPhases.Contains(args[0])) await CheckSpeech(args[0]);
                else if (TakePhases.Contains(args[0])) await VerifyTake(args[0]);
                else if (EdgePhases.Contains(args[0])) await VerifyEdges(args[0],receiver,profile);
                else if (args[0]=="burst") await Burst();
                else if (receiver!=null) await Manual(receiver,profile);
                else if (args[0]=="fault") await Faults();
                else if (args[0] is "access" or "degraded") await DiagnosticUI(args[0]);
                else await VerifyPatch(args[0]);
                result = 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); }
            finally { main.Dispose(); Application.ExitThread(); }
        };
        Application.Run(main);
        // Le prochain processus de recette réutilise le profil sur un AUTRE bureau.
        // Laisser WebView2 libérer ce profil avant de quitter le bureau de test.
        if(webProcess!=null){
            using(webProcess)webProcess.WaitForExit(4500);
        }
        return result;
    }

    static async Task Check(string label, string code)
    {
        var answer = await main.View.ExecuteScriptAsync("(()=>{try{" + code +
            "}catch(e){return e.stack}})()");
        if (answer != "true") throw new Exception($"{label} : {answer}");
        Console.WriteLine("OK " + label);
    }

    static async Task Photo(string name, bool floating = false)
    {
        await Task.Delay(300);
        using var file = File.Create(Path.Combine(Output, name + ".png"));
        var view = floating ? main.Panel.View : main.View;
        await view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file);
    }

    static async Task Seed()
    {
        await Task.Delay(500);
        await Check("Mini, Minuit, profil vide", """
            mMic.blur();
            return themeIndex===4 && format==='mini' && !localStorage.length &&
              innerWidth===929 && innerHeight===973 && mini.offsetWidth===408 && mini.offsetHeight===352
            """);
        await Photo("mini");
        await Check("Capsule intégrée", "byId('goSlim').click();return format==='slim' && mini.offsetWidth===375 && mini.offsetHeight===76");
        await Photo("slim");
        await Check("Studio", "byId('goStudio').click();return format==='studio' && byId('counts').textContent==='13 mots · 53 lettres'");
        await Photo("studio");

        await Check("Six paysages", "setFormat('mini');place(true);return new Set(mountains).size===6");
        for (int i = 0; i < 6; i++)
        {
            await Check("Thème " + i, $"setTheme({i});return document.documentElement.dataset.tint==='{i}'");
            await Photo("theme" + i);
        }
        await Check("Carnet au curseur, annulation", """
            setTheme(4);const t=pad.value, a=editor.value;pad.setSelectionRange(2,2);
            miniEl('toNote').click();const ok=pad.value===t.slice(0,2)+' '+a+t.slice(2);
            byId('undoNote').click();setFormat('studio');return ok&&pad.value===t&&editor.value===a
            """);
        await Task.Delay(3300);
        foreach (var (button, dialog) in new[] { ("editAliases","aliases"), ("openLog","journal"),
            ("openSettings","settings"), ("openHelp","help"), ("save","saveBox"), ("open","book"),
            ("studioTakes","vault"), ("studioStatus","vault") })
        {
            await Check(button, $"byId('{button}').click();return byId('{dialog}').open");
            await Photo(button);
            await Check("Fermeture", $"byId('{dialog}').close();return true");
        }
        await Check("Alias, doublon refusé et sauvegarde", """
            byId('editAliases').click();aliasRow(['test','Alpes']);aliasRow([' TEST ','Alpes']);
            byId('aliasForm').requestSubmit();if(!byId('aliasMsg').textContent)return false;
            byId('aliasRows').lastChild.querySelector('button').click();byId('aliasForm').requestSubmit();
            return readAliases().at(-1)[1]==='Alpes'
            """);
        await Check("Session A, modification", """
            setTheme(2);editor.value='Source Grenoble';editor.oninput();editor.setSelectionRange(2,6);
            byId('save').click();byId('title').value='Session A';byId('saveForm').requestSubmit();
            editor.value+=' en attente';editor.oninput();return dirty&&pendingDraft&&listItems(draftPrefix).length===0
            """);
        await Task.Delay(1100);
        await Check("Secours après inactivité", "return !pendingDraft && listItems(draftPrefix).length===1 && byId('studioStatus').textContent.includes('Secours ·')");
        await Photo("avant");
    }

    static async Task Verify()
    {
        await Until(()=>main.Trace.Journal.Interrupted);
        await Photo("reprise");
        await Check("Après interruption, thème, alias, session et brouillon distincts", """
            if(!byId('resumeBox').open)return false;byId('resumeLast').click();
            return themeIndex===2 && readAliases().at(-1)[1]==='Alpes' && !current &&
              editor.value==='Source Grenoble en attente' && loadRecords()[0].text==='Source Grenoble'
            """);
        await Check("Effacement et restauration", """
            byId('erase').click();const ok=!editor.value&&listItems(draftPrefix)[0].text==='Source Grenoble en attente';
            byId('undo').click();return ok&&editor.value==='Source Grenoble en attente'
            """);
        await Check("Contexte et recherche des sessions", """
            restore(loadRecords()[0]);byId('open').click();byId('search').value='grenoble';drawRecords();
            const ok=byId('records').children.length===1 && editor.selectionStart===2&&editor.selectionEnd===6;
            byId('search').value='session a';drawRecords();byId('book').close();
            return ok&&byId('records').children.length===1
            """);
        await Check("Copie de session et suppression confirmée", """
            byId('save').click();byId('title').value='Session B';byId('duplicate').click();
            if(loadRecords().length!==2)return false;
            byId('open').click();removeRecord(current);
            if(!byId('confirm').open||loadRecords().length!==2)return false;
            byId('yes').click();byId('book').close();
            return loadRecords().length===1&&loadRecords()[0].name==='Session A'&&editor.value==='Source Grenoble'
            """);
        await Check("Maintenir, perte de capture et Échap", """
            toggleSetting('mode','hold');editor.focus();
            const send=()=>document.activeElement.dispatchEvent(new KeyboardEvent('keydown',
               {key:' ',code:'Space',bubbles:true,cancelable:true}));
            if(!send()||recording)return false;
            editor.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true}));
            if(document.activeElement!==mic||send()||!recording)return false;
            mic.dispatchEvent(new PointerEvent('lostpointercapture'));
            toggleSetting('mode','switch');return !recording
            """);
        await Check("Texte long, prise courte ignorée, sélection", """
            window.original=('La neige fond sur les toits.\n').repeat(400);
            editor.value=original;editor.oninput();editor.setSelectionRange(5803,5808);editor.scrollTop=6500;
            beginTake();endTake();setFormat('mini');
            return !recording&&editor.value===original&&!listItems(takePrefix).length&&mEditor.selectionStart===5803
            """);
        await Check("Détachement", "detach();return !!pip && mEditor.ownerDocument===pip.document");
        await Task.Delay(500);
        var panel = main.Panel;
        if (!panel.TopMost || !panel.Visible || panel.Width != panel.LogicalToDeviceUnits(408)) throw new Exception("Mini natif");
        await Check("Perte de focus du flottant", """
            miniStart();pip.dispatchEvent(new pip.Event('blur'));return !recording
            """);
        await Check("Prise, texte unique et secours immédiat", """
            setTheme(5);miniStart();takeStart-=2100;miniFinish();setFormat('slim');
            const t=listItems(takePrefix)[0]; window.afterTake=editor.value;
            return pip.document.documentElement.dataset.tint==='5' && !pendingDraft &&
              t.duration===2 && editor.value===original.slice(0,5803)+t.text+original.slice(5808) &&
              editor.value===mEditor.value && listItems(draftPrefix).filter(r=>r.text===editor.value).length===1
            """);
        await Task.Delay(300);
        main.WindowState = FormWindowState.Minimized;
        await Task.Delay(400);
        if (!panel.Visible || !panel.TopMost || panel.Height != panel.LogicalToDeviceUnits(76)
            || panel.Region!.IsVisible(5, 5) || !panel.Region.IsVisible(30, 30))
            throw new Exception("Capsule et masque");
        panel.Close();
        await Task.Delay(600);
        if (panel.Visible || main.WindowState == FormWindowState.Minimized) throw new Exception("Rattachement");
        await Check("Retour, annulation et historique", """
            if(pip||format!=='slim'||editor.value!==afterTake)return false;
            setFormat('mini');setFormat('studio');byId('undo').click();
            return editor.value===original&&editor.selectionStart===5803&&editor.selectionEnd===5808&&
                editor.scrollTop===6500&&listItems(takePrefix).length===1&&byId('counts').textContent.startsWith('2400 mots')
            """);
        await Check("Réinsertion annulable et lecture", """
            openVault('takes');reinsert(listItems(takePrefix)[0]);if(editor.value===original)return false;
            byId('undo').click();byId('play').click();const ok=playing&&view.querySelector('.spoken');byId('stop').click();
            return !!ok&&editor.value===original
            """);
        await Check("Deuxième détachement", "setFormat('mini');detach();return !!pip && mEditor.value===original");
        await Task.Delay(300);
        await Check("Retour direct Studio", "miniEl('full').click();return !pip && format==='studio' && editor.value===original");
        await Task.Delay(300);
        if (panel.Visible) throw new Exception("Studio");
        await Check("Plafonds et suppressions indépendantes", """
            for(let i=0;i<105;i++)archiveTake('Essai '+i);
            for(let i=0;i<12;i++){restore(null);editor.value='Essai '+i;editor.oninput();flushDraft()}
            if(listItems(takePrefix).length!==100||listItems(draftPrefix).length!==10)return false;
            openVault('takes');byId('timeline').querySelector('.danger').click();byId('yes').click();
            if(listItems(takePrefix).length!==99)return false;
            byId('purge').click();byId('yes').click();byId('vault').close();byId('wipe').click();
            return !journal.length&&!listItems(takePrefix).length&&listItems(draftPrefix).length===10&&loadRecords().length===1
            """);
        await Check("Stockage indisponible", """
            const write=Storage.prototype.setItem;
            try{Storage.prototype.setItem=()=>{throw Error('quota')};editor.value+=' !';editor.oninput();
              return !flushDraft()&&saveFault&&!!byId('studioStatus').dataset.fail
            }finally{Storage.prototype.setItem=write;flushDraft()}
            """);
        main.ClientSize = new Size(640, 660);
        await Task.Delay(3200);
        await Check("Le bandeau laisse le lecteur accessible","""
            const notice=byId('dxStudioBadge').getBoundingClientRect();
            return notice.height>0 && notice.bottom<=byId('play').getBoundingClientRect().top
            """);
        await Photo("compact");
        main.ClientSize = new Size(1200, 850);
        main.View.ZoomFactor = 1.25;
        await Check("Échelle WebView2", "setFormat('mini');place(true);return true");
        await Photo("zoom");
        Console.WriteLine(await main.View.ExecuteScriptAsync("[innerWidth,innerHeight,devicePixelRatio]"));
    }
}
