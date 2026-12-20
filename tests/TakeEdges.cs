using MaDictee;
using System.Text.Json;

internal static partial class Program
{
    static readonly string[] EdgePhases=["pending-take","resume-take","edges","privacy-take"];

    static int TakeEdges()
    {
        int failed=0;
        string profile="";
        foreach(var phase in EdgePhases)
        {
            if(phase!="resume-take")profile=Guid.NewGuid().ToString();
            if(TestDesktop.Run(phase,profile,Output)!=0)failed++;
            if(phase=="pending-take")Thread.Sleep(800);
        }
        return failed==0?0:1;
    }

    static async Task VerifyEdges(string phase,Receiver? receiver,string profile)
    {
        await Task.Delay(500);
        Console.WriteLine(phase);
        if(phase=="resume-take")
        {
            await Check("Retour au brouillon légitime, sélection et défilement","""
                if(!byId('resumeBox').open)return false;
                byId('resumeLast').click();
                const head='Été à vélo 🏔️\n'.repeat(90);
                return editor.value===head+'ici\nFin' && mEditor.value===editor.value &&
                  editor.selectionStart===head.length && editor.selectionEnd===head.length+3 &&
                  editor.selectionDirection==='backward' && editor.scrollTop===740 && !undoPoint &&
                  listItems(draftPrefix).length===1 && !listItems(takePrefix).length
                """);
            return;
        }

        await Check("Préparer les écritures fictives","""
            setFormat('studio');
            window.example='Un peu plus tard, la lumière a traversé les nuages.';
            window.editTest=(text,start=text.length,end=start)=>{
              editor.value=text;editor.oninput();editor.setSelectionRange(start,end,'backward');
              mEditor.setSelectionRange(start,end,'backward');
            };
            window.takeTest=(write,short=false)=>{
              const button=format==='studio'?mic:mMic;
              const real=editor.setRangeText;
              try {
                if(write)editor.setRangeText=(...args)=>write(real.bind(editor),...args);
                button.click();
                if(!recording)throw Error('Prise inactive');
                if(!short)takeStart-=2100;
                button.click();
              }finally{delete editor.setRangeText}
            };
            window.wrong=(real,text,...args)=>real(text.replace('lumière','rivière'),...args);
            window.historyTest=()=>listItems(takePrefix);
            window.backups=()=>listItems(draftPrefix);
            return mode==='switch'
            """);
        if(phase=="privacy-take") { await TakePrivacy(receiver!,profile);return; }
        if(phase=="pending-take")
        {
            await Check("Échec avec ancienne annulation et brouillon en attente","""
                window.head='Été à vélo 🏔️\n'.repeat(90);
                editTest('Brouillon initial');flushDraft();
                editTest(head+'ici\nFin',head.length,head.length+3);
                editor.scrollTop=740;
                remember();window.prev=undoPoint;prev.text='Révision antérieure';
                window.checkOld=()=>editor.value===head+'ici\nFin' && mEditor.value===editor.value &&
                  editor.selectionStart===head.length && editor.selectionEnd===head.length+3 &&
                  editor.selectionDirection==='backward' && editor.scrollTop===740 &&
                  dirty && undoPoint===prev && !historyTest().length;
                takeTest(wrong);
                return pendingDraft && checkOld() && backups()[0].text==='Brouillon initial'
                """);
            await Task.Delay(800);
            await Check("Après 800 ms et à la fermeture","""
                return checkOld() && !pendingDraft && backups().length===1 &&
                  backups()[0].text===head+'ici\nFin' && prepareClose()
                """);
            return;
        }

        await Check("Mauvais emplacement, même longueur et curseur trompeur","""
            editTest('Été🙂\navantXYZaprès','Été🙂\navant'.length,'Été🙂\navantXYZ'.length);flushDraft();
            window.old=editor.value;
            takeTest((real,t,a,b,s)=>{real(t,a-1,b-1,s);editor.setSelectionRange(a+t.length,a+t.length)});
            return editor.value===old && mEditor.value===old && backups()[0].text===old &&
              editor.selectionDirection==='backward' && orderNumber===0 && !historyTest().length
            """);
        await Check("Bonne phrase mais curseur incorrect","""
            takeTest((real,t,a,b)=>real(t,a,b,'start'));
            return editor.value===old && orderNumber===0 && !historyTest().length
            """);
        await Check("Exception après écriture","""
            takeTest((real,...args)=>{real(...args);throw new DOMException('FAUX_ERREUR_951','InvalidStateError')});
            return editor.value===old && mEditor.value===old && orderNumber===0 && !historyTest().length
            """);
        await Check("Divergence du Mini pendant la synchronisation","""
            const value=Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype,'value');
            try{
              Object.defineProperty(mEditor,'value',{get:value.get,
                set(text){value.set.call(this,text.replace('lumière','rivière'))},configurable:true});
              takeTest();
            }finally{delete mEditor.value}
            return editor.value===old && mEditor.value===old && orderNumber===0 && !historyTest().length
            """);
        await Check("Nouvel essai et annulation de la sélection inversée","""
            takeTest();
            const wanted='Été🙂\navant Un peu plus tard, la lumière a traversé les nuages. après';
            const pos=wanted.indexOf('après');
            if(editor.value!==wanted||mEditor.value!==wanted||editor.selectionStart!==pos||
                editor.selectionEnd!==pos||historyTest().length!==1||backups()[0].text!==wanted)return false;
            byId('undo').click();
            return editor.value===old && editor.selectionDirection==='backward' &&
              old.slice(editor.selectionStart,editor.selectionEnd)==='XYZ' && historyTest().length===1
            """);
        await Check("Identique, espace initial et saut de ligne final","""
            orderNumber=0;
            const original=' Un peu plus tard, la lumière a traversé les nuages.\n🙂';
            editTest(original,1,1+example.length);
            takeTest();
            return editor.value===original && mEditor.value===original &&
              editor.selectionStart===original.indexOf('\n')&&editor.selectionEnd===editor.selectionStart &&
              mEditor.selectionStart===editor.selectionStart && historyTest().length===2
            """);
        await Check("Début de texte, espace existant et prise courte","""
            orderNumber=0;editTest('  déjà là.',0);
            takeTest(null,true);if(editor.value!=='  déjà là.' || orderNumber!==0)return false;
            takeTest();return editor.value==='Un peu plus tard, la lumière a traversé les nuages.  déjà là.' &&
              historyTest().length===3
            """);
        await Check("Maintenir dans le Mini, sélection et défilement","""
            setFormat('mini');toggleSetting('mode','hold');
            window.lines='En été sur les quais.\n'.repeat(90);
            editTest(lines+'ici\nFin',lines.length,lines.length+3);mEditor.scrollTop=912;
            window.hold=()=>{
              mMic.focus();mMic.dispatchEvent(new KeyboardEvent('keydown',{code:'Space',key:' ',bubbles:true}));
              if(!recording)throw Error('Maintenir');takeStart-=1600;
              mMic.dispatchEvent(new KeyboardEvent('keyup',{code:'Space',key:' ',bubbles:true}));
            };
            orderNumber=0;
            try{editor.setRangeText=()=>{};hold()}finally{delete editor.setRangeText}
            return !recording && mEditor.selectionDirection==='backward' && mEditor.scrollTop===912 &&
              mEditor.value===lines+'ici\nFin' && historyTest().length===3
            """);
        await Check("Maintenir, réessayer puis annuler","""
            hold();
            if(mEditor.value!==lines+'Un peu plus tard, la lumière a traversé les nuages.\nFin')return false;
            miniEl('mUndo').click();
            return mEditor.value===lines+'ici\nFin' && mEditor.selectionDirection==='backward' &&
              mEditor.scrollTop===912 && historyTest().length===4
            """);
        await Check("Pas d’écrasement d’une édition ultérieure","""
            setFormat('studio');toggleSetting('mode','switch');orderNumber=0;
            editTest('Premier état');flushDraft();
            takeTest(()=>editTest('Édition plus récente.'));
            return editor.value==='Édition plus récente.' && mEditor.value===editor.value &&
              flushDraft()&&backups()[0].text===editor.value && historyTest().length===4
            """);
        await Check("Restauration invérifiable, dernière copie fiable protégée","""
            editTest('Révision fiable');flushDraft();
            const value=Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype,'value');
            try {
              Object.defineProperty(editor,'value',{get:value.get,set:()=>{},configurable:true});
              takeTest(wrong);
              if(!byId('toast').textContent.includes('non vérifiée')||!editor.readOnly||!mEditor.readOnly||
                flushDraft(true)||prepareClose()||
                backups()[0].text!=='Révision fiable'||historyTest().length!==4)return false;
            }finally{delete editor.value}
            takeTest(null,true);
            return editor.value==='Révision fiable'&&prepareClose()&&!recording&&!editor.readOnly&&!mEditor.readOnly
            """);
        await Check("Insertion correcte, panne du secours et protection MD-001a","""
            editTest('Alpes');flushDraft();orderNumber=0;
            const write=Storage.prototype.setItem;
            try{
              Storage.prototype.setItem=function(k,v){
                if(k.startsWith(draftPrefix))throw new DOMException('Essai','QuotaExceededError');
                write.call(this,k,v);
              };
              takeTest();byId('erase').click();
              if(!saveFault||prepareClose()||backups()[0].text!=='Alpes'||historyTest().length!==5||
                editor.value!=='Alpes Un peu plus tard, la lumière a traversé les nuages.')return false;
            }finally{Storage.prototype.setItem=write}
            return flushDraft() && backups()[0].text===editor.value
            """);
        await Task.Delay(500);
        var finals=TakeLog().Where(f=>f.Step=="finish").ToArray();
        Console.WriteLine(string.Join(" ",finals.Select(f=>f.Observed)));
        Require(finals.Select(f=>f.Observed).SequenceEqual(["mismatch","mismatch","failed","mismatch","inserted","inserted",
            "short","inserted","mismatch","inserted","mismatch","mismatch","short","inserted"]) &&
            finals[2].Error is {Type:"InvalidStateError",Code:"11"} &&
            main.Trace.Recent.Any(f=>f.Action=="draft"&&f.Error?.Type=="QuotaExceededError"),
            "Fins de prise, exception filtrée, panne du secours séparée");
        await Check("Pont de diagnostic en panne","""
            const post=chrome.webview.postMessage;
            try{
              chrome.webview.postMessage=()=>{throw new Error('Banc')};
              editTest('Avant');flushDraft();orderNumber=0;takeTest(wrong);
              return editor.value==='Avant'&&backups()[0].text==='Avant'&&historyTest().length===5;
            }finally{chrome.webview.postMessage=post}
            """);
    }

    static async Task TakePrivacy(Receiver receiver,string profile)
    {
        receiver.Mode="refuse";
        await Check("Capsule détachée","setFormat('slim');detach();return !!pip");
        await Task.Delay(400);
        main.WindowState=FormWindowState.Minimized;
        await Task.Delay(450);
        await Check("Trois écarts regroupés","""
            editTest('FAUX_TEXTE_951 FAUX_SELECTION_951',15,33);flushDraft();
            for(let i=0;i<3;i++)takeTest(wrong);
            return !historyTest().length && orderNumber===0 && !miniEl('miniToast').hidden
            """);
        await Until(()=>receiver.Requests.Count==1);
        foreach (var type in new[] {"rawKeyDown","keyUp"})
            await main.Panel.View.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",
                JsonSerializer.Serialize(new{type,key="d",code="KeyD",windowsVirtualKeyCode=68,modifiers=2}));
        await Task.Delay(500);
        await Check("Ctrl+D depuis la Capsule après refus","byId('dxRead').click();return byId('diagnostic').open");
        await Photo("take-log");
        await Check("Signalement depuis le panneau","byId('dxBack').click();byId('dxReport').click();return true");
        await Task.Delay(300);
        var preview=JsonSerializer.Deserialize<string>(await main.View.ExecuteScriptAsync("byId('dxPreview').textContent"))!;
        var report=JsonSerializer.Deserialize<Report>(preview,Wire.Json)!;
        var manual=report.Facts.Where(f=>f.Action=="take"&&f.Step=="finish").ToArray();
        Require(manual.Length==3 && manual.All(f=>f.Observed=="mismatch"&&f.Cause=="inconsistent") &&
            manual.Last().Group?.Occurrences==3,"Aperçu fidèle");
        await Check("Signalement fictif","byId('dxSend').click();return true");
        await Until(()=>receiver.Requests.Count==2);
        await Task.Delay(700);
        var contents=Directory.GetFiles(main.Trace.Journal.Folder,"*.jsonl")
            .Concat(Directory.GetFiles(Path.Join(profile,"Queue"),"queue.json",SearchOption.AllDirectories))
            .Select(File.ReadAllText).Concat(receiver.Requests).Append(preview);
        Require(contents.All(body=>!new[]{"FAUX_","lumière","rivière","nuages","traversé"}.Any(body.Contains)) &&
            receiver.Requests.Last()==preview && TakeLog().Count(f=>f.Step=="finish")==3,
            "Journal, aperçu, file et deux requêtes sans contenu privé");
    }
}
