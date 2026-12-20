internal static partial class Program
{
    static async Task VerifyPatch(string phase)
    {
        Console.WriteLine(phase);
        bool restart=phase.EndsWith("-restart");
        if (restart) phase=phase.Split('-')[0];
        if (phase=="settings") { await Settings(); return; }
        if (phase=="reopen")
        {
            await Task.Delay(350);
            Require(!main.Trace.Journal.Interrupted,"Aucun faux arrêt brutal");
            var history=Directory.GetFiles(main.Trace.Journal.Folder,"*.jsonl").SelectMany(File.ReadLines)
                .Select(s=>System.Text.Json.JsonSerializer.Deserialize<MaDictee.Fact>(s,MaDictee.Wire.Json)!).ToArray();
            var failure=history.Single(f=>f.Action=="erase"&&f.Error?.Type=="QuotaExceededError");
            var story=history.Where(f=>f.Operation==failure.Operation).ToArray();
            Require(failure.Error!.Code=="22" && failure.Error.Frames.Contains("flushDraft") &&
                story.Count(f=>f.Group!=null)==1 && story.Last().Observed=="kept_copy_available" &&
                history.Any(f=>f.Action=="close"&&f.Error?.Type=="QuotaExceededError") &&
                history.Any(f=>f.Action=="close"&&f.Observed=="cancelled"),
                "Cause + protection + réponse relues sur disque · "+failure.View);
            await Photo("reopen");
            Console.WriteLine(await main.View.ExecuteScriptAsync("byId('draftPreview').textContent"));
            await Check("Reprise exacte après effacement", """
                if(!byId('resumeBox').open)return false;
                byId('resumeLast').click();
                return editor.value==='Phrase A. Phrase B.' && mEditor.value===editor.value &&
                    listItems(draftPrefix).length===1 && !listItems(takePrefix).length
                """);
            return;
        }
        bool floating = phase=="floating";
        bool mini = floating || phase=="mini";
        await Check("Profil vierge", $"setFormat('{(mini?"mini":"studio")}');return !localStorage.length");
        if (floating)
        {
            await Check("Détacher", "byId('detach').click();return !!pip");
            await Task.Delay(450);
            main.WindowState=FormWindowState.Minimized;
            await Task.Delay(400);
            if (!main.Panel.Visible || !main.Panel.TopMost || main.WindowState!=FormWindowState.Minimized)
                throw new Exception("Flottant");
        }
        await Check("Préparation", """
            window.box=format==='studio'?editor:mEditor;
            window.eraseButton=format==='studio'?byId('erase'):miniEl('mErase');
            window.undoButton=format==='studio'?byId('undo'):miniEl('mUndo');
            window.copyButton=format==='studio'?byId('copy'):miniEl('mCopy');
            window.edit=t=>{box.value=t;box.dispatchEvent(new Event('input',{bubbles:true}))};
            window.drafts=()=>listItems(draftPrefix);
            window.failWrites=()=>{
              const write=Storage.prototype.setItem;
              window.repair=()=>{Storage.prototype.setItem=write};
              Storage.prototype.setItem=function(key,value){
                if(key.startsWith(draftPrefix))throw new DOMException('Test','QuotaExceededError');
                return write.call(this,key,value);
              };
            };
            return true
            """);
        if (phase=="early")
        {
            await Check("Première écriture en panne avant le délai", """
                failWrites();
                try {
                  edit('Sans brouillon.');if(!pendingDraft||drafts().length)return false;
                  eraseButton.click();
                  return box.value==='Sans brouillon.'&&dirty&&saveFault&&!copyButton.disabled&&
                     !prepareClose()&&!drafts().length&&!undoPoint
                } finally { repair() }
                """);
            return;
        }
        if (phase=="normal") { await Normal(); return; }
        await Check("Saisie A", "edit('Phrase A.');return pendingDraft");
        await Task.Delay(950);
        await Check("A lisible", """
            window.first=drafts()[0];
            if(first?.text!=='Phrase A.'||pendingDraft)return false;
            window.diskA=localStorage.getItem(draftPrefix+first.id);
            return true
            """);
        try
        {
            await Check("Panne persistante", """
                failWrites();edit('Phrase A. Phrase B.');box.setSelectionRange(2,7);
                return pendingDraft
                """);
            await Task.Delay(950);
            await Check("Alerte avant effacement", "return saveFault && pendingDraft");
            await Check("Clic sur Effacer", "eraseButton.click();return true");
            await Photo("erase-"+phase,floating);
            Console.WriteLine(await main.View.ExecuteScriptAsync("""
                ({texte:box.value,disque:drafts().map(d=>d.text),fermeture:prepareClose(),
                  alerte:saveFault,statut:byId('studioStatus').textContent,
                  mini:miniEl('miniToast').textContent})
                """));
            await Check("Refus sans perte", """
                window.intact=()=>box.value==='Phrase A. Phrase B.' && editor.value===box.value &&
                  !box.readOnly && !copyButton.disabled && dirty && saveFault && pendingDraft &&
                  box.selectionStart===2&&box.selectionEnd===7&&!undoPoint&&
                  drafts().length===1&&localStorage.getItem(draftPrefix+first.id)===diskA&&
                  !listItems(takePrefix).length&&!journal.some(e=>e.message.includes('Texte effacé'));
                const notice=format==='studio'?byId('toast'):miniEl('miniToast');
                return intact() && !prepareClose() && !notice.hidden && notice.textContent.includes('Effacement annulé')
                """);
            await TestDesktop.StayAfterClose(main);
            await Check("Après Non", "return intact()");
            await Check("Copier transmet le texte exact", """
                const clipboard=box.ownerDocument.defaultView.navigator.clipboard;
                let sent;
                // Intercepter uniquement la destination du bouton, jamais le presse-papiers de la VM.
                Object.defineProperty(clipboard,'writeText',{configurable:true,value:async text=>{sent=text}});
                try { copyButton.click();return sent===box.value && intact() }
                finally { delete clipboard.writeText }
                """);
        }
        finally
        {
            if (!main.IsDisposed) await main.View.ExecuteScriptAsync("window.repair?.()");
        }
        await Check("Réessai direct, secours A+B", """
            eraseButton.click();
            return !box.value&&!editor.value&&drafts().length===1&&drafts()[0].id===first.id&&
              drafts()[0].text==='Phrase A. Phrase B.'&&drafts()[0].start===2&&drafts()[0].end===7&&
              !saveFault&&!undoButton.disabled&&!listItems(takePrefix).length&&prepareClose()
            """);
        // La campagne de reprise s'arrête sur l'effacement. La campagne
        // historique exécute aussi Annuler, qui recrée un brouillon éditable.
        if (!floating && !restart) await Check("Annulation", """
            undoButton.click();return box.value==='Phrase A. Phrase B.' && box.selectionStart===2 && box.selectionEnd===7
            """);
    }

    static async Task Normal()
    {
        await Check("Session A intacte, un clic, annulation exacte", """
            edit('Phrase A.');byId('save').click();byId('title').value='Session A';
            byId('saveForm').requestSubmit();
            const key=storagePrefix+current.id, stored=localStorage.getItem(key);
            const text='Phrase A.\n'+'Une ligne.\n'.repeat(160)+'Phrase B.  ';
            edit(text);editor.setSelectionRange(610,620,'backward');editor.scrollTop=850;
            eraseButton.click();
            if(editor.value || drafts().length!==1 || drafts()[0].text!==text || !undoPoint)return false;
            undoButton.click();
            return editor.value===text && editor.selectionStart===610 && editor.selectionEnd===620 &&
              editor.selectionDirection==='backward' && editor.scrollTop===850 && dirty &&
              localStorage.getItem(key)===stored && loadRecords()[0].text==='Phrase A.' &&
              loadRecords().length===1 && !listItems(takePrefix).length
            """);
        await Check("Annulation précédente et lecture conservées en panne", """
            beginTake();takeStart-=2000;endTake();
            const old=undoPoint, value=editor.value;
            if(!old||listItems(takePrefix).length!==1)return false;
            editor.setSelectionRange(400,412,'backward');editor.scrollTop=760;
            byId('play').click();byId('play').click();
            const pos=position;
            failWrites();
            try{
              eraseButton.click();
              if(old!==undoPoint||value!==editor.value||!editor.hidden||position!==pos||!saveFault)return false;
              byId('stop').click();eraseButton.click();
              if(old!==undoPoint||editor.scrollTop!==760||editor.selectionStart!==400||
                 editor.selectionEnd!==412||editor.selectionDirection!=='backward')return false;
            }finally{repair()}
            undoButton.click();
            return editor.value===old.text && listItems(takePrefix).length===1
            """);
        await Check("Mini long, panne et restauration du contexte", """
            setFormat('mini');const text=editor.value;
            mEditor.setSelectionRange(635,640,'backward');mEditor.scrollTop=1520;
            const exact=()=>mEditor.value===text && mEditor.selectionStart===635 && mEditor.selectionEnd===640 &&
              mEditor.selectionDirection==='backward' && mEditor.scrollTop===1520;
            failWrites();
            try{miniEl('mErase').click();if(!exact()||!saveFault)return false}finally{repair()}
            miniEl('mErase').click();
            if(mEditor.value||!drafts().some(d=>d.text===text && d.miniScroll===1520))return false;
            miniEl('mUndo').click();return exact() && listItems(takePrefix).length===1
            """);
        await Check("Espaces seuls, refus puis réessai", """
            setFormat('studio');edit('   ');failWrites();
            try{eraseButton.click();if(editor.value!=='   '||prepareClose())return false}finally{repair()}
            eraseButton.click();return !editor.value&&drafts().some(d=>d.text==='   ')
            """);
        await Check("Secours supprimé explicitement, aucune recréation", """
            edit('Copie retirée.');flushDraft();openVault('drafts');
            byId('purge').click();byId('yes').click();byId('vault').close();
            if(!discarded||drafts().length)return false;
            eraseButton.click();
            return !drafts().length&&editor.value==='Copie retirée.'&&!prepareClose()
            """);
    }
}
