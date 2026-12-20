using MaDictee;
using System.Text.Json;

internal static partial class Program
{
    static readonly string[] TakePhases=["take-studio","take-mini","take-slim",
        "take-floating-mini","take-floating-slim","take-again"];

    static int TakeSuite()
    {
        int failed=0;
        foreach (var phase in TakePhases.Where(p=>p!="take-again"))
        {
            string profile=Guid.NewGuid().ToString();
            if (TestDesktop.Run(phase,profile,Output)!=0) failed++;
            Thread.Sleep(650);
            if (TestDesktop.Run("take-again",profile,Output)!=0) failed++;
        }
        Console.WriteLine($"MD-001c · {failed} phase(s) en échec");
        return failed==0?0:1;
    }

    static Fact[] TakeLog()=>Directory.GetFiles(main.Trace.Journal.Folder,"*.jsonl")
        .SelectMany(File.ReadLines).Select(s=>JsonSerializer.Deserialize<Fact>(s,Wire.Json)!)
        .Where(f=>f.Action=="take").ToArray();

    static async Task VerifyTake(string phase)
    {
        await Task.Delay(400);
        Console.WriteLine(phase);
        if (phase=="take-again")
        {
            var takes=TakeLog();
            await Check("Deux brouillons fidèles, aucune prise fantôme après relance","""
                const copies=listItems(draftPrefix);
                if(copies.length!==2||!copies.every(d=>d.text==='La nuit tombe sur Grenoble.'&&
                  d.start===d.text.length&&d.end===d.start)||listItems(takePrefix).length)return false;
                byId('resumeLast').click();
                return editor.value==='La nuit tombe sur Grenoble.' && mEditor.value===editor.value &&
                    editor.selectionStart===editor.value.length && editor.selectionEnd===editor.selectionStart
                """);
            var groups=takes.GroupBy(t=>t.Operation).ToArray();
            Require(groups.Length==3 && groups.All(g=>g.Count(f=>f.Step=="finish")==1 && g.First().Step=="request") &&
                groups[0].Last().Observed=="inserted" &&
                groups.Skip(1).All(g=>g.Last().Observed=="mismatch"&&g.Count(f=>f.Group!=null)==1) &&
                groups[2].Last().Group?.Occurrences==2,"Trois identifiants, trois fins, deux écarts regroupés");
            return;
        }

        string view=phase[5..];
        bool floating=view.StartsWith("floating-");
        var mode=view.Split('-').Last();
        await Check("Page Minuit", $"setFormat('{mode}');return themeIndex===4 && !localStorage.length");
        if(floating)
        {
            await Check("Détacher","detach();return !!pip");
            await Task.Delay(350);
            main.WindowState=FormWindowState.Minimized;
            await Task.Delay(400);
        }
        await Check("Jeu fictif","""
            window.seed='La nuit tombe sur Grenoble.';
            window.phraseTest='Un peu plus tard, la lumière a traversé les nuages.';
            window.expectedTest='La nuit tombe sur Grenoble. Un peu plus tard, la lumière a traversé les nuages.';
            window.target=format==='studio'?mic:mMic;
            window.resetTest=()=>{
              restore(null);orderNumber=0;
              for (const t of listItems(takePrefix))localStorage.removeItem(takePrefix+t.id);
              editor.value=seed;editor.oninput();editor.setSelectionRange(seed.length,seed.length);
              mEditor.setSelectionRange(seed.length,seed.length);
              if(!flushDraft())throw Error();
              remember();window.previousUndo=undoPoint;
              window.previousDraft=activeDraft;
              window.disk=localStorage.getItem(draftPrefix+activeDraft.id);
              window.startScroll=[editor.scrollTop,mEditor.scrollTop];
              journal.length=0;miniEl('miniToast').hidden=true;byId('toast').hidden=true;
              target.focus({preventScroll:true});
            };
            window.intact=()=>editor.value===seed&&mEditor.value===seed&&dirty&&undoPoint===previousUndo&&
              activeDraft===previousDraft&&!pendingDraft&&localStorage.getItem(draftPrefix+previousDraft.id)===disk&&
              [editor,mEditor].every((f,i)=>f.selectionStart===seed.length&&f.selectionEnd===seed.length&&
                f.scrollTop===startScroll[i])&&!listItems(takePrefix).length&&
              !journal.some(e=>e.category==='text')&&!byId('copy').disabled&&!miniEl('capCopy').disabled;
            return true
            """);

        int failed=0, count=0;
        foreach(var fault in new[]{"normal","absent","substitution"})
        {
            await Check("Secours de départ","resetTest();return intact()");
            if (fault=="normal") await Photo(phase+"-rest",floating);
            var outcome=await main.View.ExecuteScriptAsync("(()=>{const fault='"+fault+"';"+"""
                const original=editor.setRangeText;
                try {
                  if(fault!=='normal')editor.setRangeText=function(text,...args){
                    if(fault==='substitution')return original.call(this,text.replace('lumière','rivière'),...args);
                  };
                  target.click();takeStart-=2100;target.click();
                }finally{delete editor.setRangeText}
                const notice=format==='studio'?byId('toast'):miniEl('miniToast');
                const r=notice.getBoundingClientRect(),win=notice.ownerDocument.defaultView;
                const clear=format!=='slim'||(r.left>=mMic.getBoundingClientRect().right &&
                  r.right<=miniEl('capCopy').getBoundingClientRect().left);
                const visible=clear&&!notice.hidden&&notice.textContent.includes('Insertion impossible')&&
                  r.height>0&&r.top>=0&&r.bottom<=win.innerHeight&&r.left>=0&&r.right<=win.innerWidth;
                const takes=listItems(takePrefix),draft=listItems(draftPrefix)[0];
                const nominal=editor.value===expectedTest&&mEditor.value===expectedTest&&
                  editor.selectionStart===expectedTest.length&&editor.selectionEnd===expectedTest.length&&
                  takes.length===1&&takes[0].text===phraseTest&&draft.text===expectedTest;
                return {ok:fault==='normal'?nominal:intact()&&visible,
                  same:editor.value===mEditor.value,unchanged:editor.value===seed,correct:editor.value===expectedTest,
                  swapped:editor.value.includes('rivière'),draftSwapped:draft.text.includes('rivière'),
                  archived:takes.length,archiveOriginal:takes[0]?.text===phraseTest,visible,
                  focus:target.ownerDocument.activeElement===target};
                })()
                """);
            await Photo(phase+"-"+fault,floating);
            await Task.Delay(410);
            var finals=main.Trace.Recent.Where(f=>f.Action=="take"&&f.Step=="finish").ToArray();
            count++;
            var observed=finals.LastOrDefault()?.Observed;
            using var json=JsonDocument.Parse(outcome);
            var after=await main.View.ExecuteScriptAsync("prepareClose() && "+(fault=="normal"?"editor.value===expectedTest":"intact()"));
            bool ok=json.RootElement.GetProperty("ok").GetBoolean()&&json.RootElement.GetProperty("focus").GetBoolean()&&
                after=="true"&&finals.Length==count&&finals.Last().View==view&&observed==(fault=="normal"?"inserted":"mismatch");
            if(floating)ok&=main.Panel.Visible&&main.Panel.TopMost&&main.WindowState==FormWindowState.Minimized&&
                main.Panel.Size==new System.Drawing.Size(mode=="slim"?375:408,mode=="slim"?76:352);
            Console.WriteLine($"{(ok?"OK":"ECHEC")} {view} {fault} {observed} après délai et fermeture={after} {outcome}");
            if(!ok)failed++;
            if(fault=="normal")await Check("Retirer seulement les données du témoin","""
              restore(null);
              for(const x of listItems(draftPrefix))localStorage.removeItem(draftPrefix+x.id);
              return true
              """);
        }
        Require(failed==0,"Témoin et deux défauts");
    }
}
