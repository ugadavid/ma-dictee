using MaDictee;
using System.Diagnostics;

internal static partial class Program
{
    static TextWriter pipeWriter=null!;
    static async Task TestPage(string action){
        await pipeWriter.WriteLineAsync(action);
        await pipeWriter.FlushAsync();
        if(await Console.In.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(8))!="ok")throw new Exception(action);
        Console.WriteLine("OK "+action);
    }

    static async Task ChatCases(string phase){
        if(phase=="afterchat"){
            await Check("Relance interne","return !externalMode&&!voiceTake&&listItems(takePrefix).length===10&&!editor.value");
            Require(opened==0&&main.CursorTarget.Chat.Pid==0,"Aucune relance du micro ou de la liaison");
            return;
        }
        bool live=phase!="chat";
        Sound("grenoble");
        await Task.Delay(350);
        await Check("Interne, sans écoute","return !externalMode&&!voiceTake");
        if(live){await SelectChrome();await ChromeReady();await Task.Delay(550);}
        await Check("Capsule","setFormat('slim');toggleSetting('mode','switch');detach();return !!pip");
        await Task.Delay(450);
        await Check("Choix explicite","destination('external');return true");
        await Until("externalMode");
        await TestPage("connect");
        for(int i=0;i<80&&main.CursorTarget.Chat.Pid==0;i++)await Task.Delay(50);
        using var chrome=Process.GetProcessById(main.CursorTarget.Chat.Pid);
        var root=chrome.MainWindowHandle;
        Require(root!=0&&Note.Class(root)=="Chrome_WidgetWin_1","Chrome cible identifié");
        main.WindowState=FormWindowState.Minimized;
        await ActivateFixture(root);
        await TestPage("focus");
        await Until("fieldName==='chat'",6000);
        await Photo("chat-repos",true);
        uint clip=GetClipboardSequenceNumber();
        async Task Take(string phrase,string? change=null,bool key=false,bool tour=false){
            await Until("fieldName==='chat'",5000);
            Require(Note.GetForegroundWindow()==root,"Focus du navigateur attendu");
            finalWords=phrase;
            async Task Click(){
                if(key)Note.SendMessage(main.Handle,0x312,303,0);
                else if(tour)await TestClick(main.Panel.Handle,main.Panel.PointToScreen(new Point(61,38)));
                else await ClickPanel("mMic");
            }
            await Click();
            await Until("voiceTake?.state==='listening'",9000);
            if(tour){
                if(live)await Until("voiceTake?.preview?.length>0",6200);
                await ClickPanel("miniEl('unfold')");
                await Until("format==='mini'&&pip.innerHeight===352");
                await Photo("chat-mini",true);
                await ClickPanel("miniEl('shrink')");
                await Until("format==='slim'&&pip.innerHeight===76");
                if(live)Require(CompanionWindow.IsIconic(main.Companion.Handle),"Compagnon vocal réduit");
            }
            if(change!=null)await TestPage(change);
            if(key)await Task.Delay(350);
            var timer=Stopwatch.StartNew();
            await Click();
            await Until("!voiceTake",16000);
            Console.WriteLine("Arrêt → retour "+timer.ElapsedMilliseconds);
            await Task.Delay(80);
            Console.WriteLine(await main.View.ExecuteScriptAsync("[feedback?.text,listItems(takePrefix).length,fieldName]"));
            var facts=main.Trace.Recent.Where(f=>f.Action=="take").ToArray();
            Console.WriteLine(string.Join(" ",facts.Where(f=>f.Operation==facts.Last().Operation).Select(f=>f.Step+"/"+f.Observed+"="+f.DurationMs)));
        }
        await Take("Grenoble",tour:true);
        await Check("Succès relu, feuille intacte","return feedback?.text==='Inséré · ChatGPT'&&!editor.value&&!mEditor.value&&listItems(takePrefix).length===1");
        await Photo("chat-succes",true);
        await TestPage("next");
        if(live){
            await main.View.ExecuteScriptAsync("selectEngine('whisper')");
            await Until("engineName==='whisper'");
            await Task.Delay(350);
            await TestPage("focus");
            await Take("");
            await TestPage("localVoice");
            await Check("Whisper","return feedback.text==='Inséré · ChatGPT'&&listItems(takePrefix).length===2");
            if(phase=="chatlive"){
                await TestPage("closebrowser");
                for(int i=0;i<80&&main.CursorTarget.Chat.Pid!=0;i++)await Task.Delay(50);
                Require(main.CursorTarget.Chat.Pid==0,"Fermeture de Chrome isolé détectée");
                await Check("Aucune reprise","return !voiceTake&&listItems(takePrefix).length===2&&!editor.value");
            }
        }else{
            await Check("Touche","directKey.value='F8';directKey.onchange();return true");
            await Until("directKey.nextSibling.textContent.includes('actif')");
            await TestPage("reset");
            await Take("L’été à Grenoble ❤️ <3\nenvoyer, appuie sur Entrée <b>",key:true);
            await Check("Deux lignes","return feedback.text==='Inséré · ChatGPT'");
            await TestPage("lines");
            await Take("Stop efface mot");
            await Check("Correction refusée","return feedback.issue&&feedback.text.includes('indisponible')&&listItems(takePrefix).length===2");
            await TestPage("lines");
            await TestPage("search");
            await Until("fieldName==='click'");
            int opening=opened;
            await ClickPanel("mMic");
            await Until("!!pip.document.querySelector('.engineOptions')");
            Require(opened==opening,"Recherche refusée avant écoute");
            await Photo("chat-search",true);
            await Dismiss();
            int count=2;
            foreach(string issue in new[]{"tabs","conversation","manual","caret","silent","rollback","recreated","cut"}){
                await TestPage("reset");
                await Take("Grenoble",issue);
                string expected=issue is "silent" or "rollback"?"incorrecte":"changée";
                await Check("Prise unique "+issue,$"return feedback.issue&&feedback.text.includes('{expected}')&&pip.document.querySelector('.recoverVoice').open&&listItems(takePrefix).length==={++count}&&!editor.value");
                await TestPage(issue=="manual"?"intact":"unchanged");
                if(issue is "tabs" or "rollback")await Photo("chat-"+issue,true);
                await Dismiss();
            }
        }
        Require(GetClipboardSequenceNumber()==clip,"Presse-papiers Windows inchangé");
        await Check("Diagnostic","showDiagnostic();return true");
        await Until("byId('diagnostic').open");
        await Check("Destination","return !byId('dxWhere').hidden&&byId('dxLink').textContent.includes('Extension')");
        await Photo("chat-diagnostic");
    }
}
