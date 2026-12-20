using MaDictee;
using System.Text.Json;
using System.Diagnostics;

internal static partial class Program
{
    static async Task Manual(Receiver receiver,string profile)
    {
        await Task.Delay(500);
        await Check("Préparer des témoins fictifs","""
          setFormat('studio');editor.value='FAUX_TEXTE_751';editor.oninput();flushDraft();
          byId('editAliases').click();aliasRow(['FAUX_ALIAS_751','Montagne']);byId('aliasForm').requestSubmit();
          byId('save').click();byId('title').value='FAUX_TITRE_751';byId('saveForm').requestSubmit();
          const ok=!!current;restore(null);showDiagnostic();return ok
          """);
        await Photo("manuel");
        await Check("Ouverture","byId('dxReport').click();return byId('diagnostic').open");
        await Task.Delay(200);
        await Check("Retirer les traces","""
          byId('dxInclude').click();
          const ok=!JSON.parse(byId('dxPreview').textContent).facts.length;
          byId('dxActual').value='Commentaire annulé';byId('dxBack').click();return ok
          """);
        await Task.Delay(450);
        Require(receiver.Unique==0 && !Directory.GetFiles(profile,"queue.json",SearchOption.AllDirectories).Any(),"Annulation sans file");
        await Check("Sans anomalie","byId('dxReport').click();return true");
        await Task.Delay(250);
        await Check("Rectification et aperçu","""
          const actual=byId('dxActual');if(actual.value)return false;
          byId('dxExpected').value='Je pensais retrouver le carnet.';
          actual.value='Premier essai';actual.dispatchEvent(new Event('input'));
          actual.value='Le bouton est resté sans effet.';actual.dispatchEvent(new Event('input'));
          const payload=byId('dxPreview').textContent,r=JSON.parse(payload);
          return !payload.includes('FAUX_')&&!payload.includes('Premier essai')&&
              r.facts.some(f=>f.observed==='verified')&&!r.facts.some(f=>f.level==='error')
          """);
        await Photo("apercu");
        string preview=JsonSerializer.Deserialize<string>(await main.View.ExecuteScriptAsync("byId('dxPreview').textContent"))!;
        receiver.Mode="stall";
        await Check("Double clic","byId('dxSend').click();byId('dxSend').click();return byId('dxSend').disabled");
        await Until(()=>receiver.Unique==1);
        await Task.Delay(600);
        await Photo("attente");
        Require(receiver.Requests.Count==1 && receiver.Requests.First()==preview,"HTTP identique à l’aperçu");
        await Check("Retour pendant l’attente","byId('diagnostic').close();return true");
        await Task.Delay(100);
        var times=new List<double>();
        for(int i=0;i<20;i++)
        {
            var sw=Stopwatch.StartNew();
            var value=await main.View.ExecuteScriptAsync("(()=>{setFormat('mini');setFormat('studio');return format})()");
            Require(value=="\"studio\"","Aller-retour UI",false);
            times.Add(sw.Elapsed.TotalMilliseconds);
        }
        Console.WriteLine($"20 allers-retours durant panne · médiane {times.Order().ElementAt(10):F2} ms · max {times.Max():F2} ms");
        receiver.Mode="";
        await Check("Suivi","showDiagnostic();return true");
        await Until(()=>receiver.Requests.Count>=2);
        await Task.Delay(900);
        await Check("Reçu","return byId('dxList').innerText.includes('Reçu par le banc de test')");
        await Photo("recu");
        Require(receiver.Unique==1 && receiver.Requests.All(x=>x==preview),"Rejeu unique");
        receiver.Mode="refuse";
        await Check("Deuxième envoi","byId('dxReport').click();return true");
        await Task.Delay(250);
        await Check("Sans traces","byId('dxInclude').click();byId('dxSend').click();return true");
        await Task.Delay(1300);
        await Photo("refus");
        Require(JsonDocument.Parse(receiver.Requests.Last()).RootElement.GetProperty("facts").GetArrayLength()==0,"Charge sans traces");
        await Check("Suppression","""
            const list=byId('dxList');if(!list.innerText.includes('refus définitif'))return false;
            list.querySelectorAll('button')[1].click();return true
            """);
        await Task.Delay(900);
        await Check("Suppression vérifiée","return !byId('dxList').querySelector('button')");
        foreach(string file in Directory.GetFiles(profile,"queue.json",SearchOption.AllDirectories).Concat(Directory.GetFiles(main.Trace.Journal.Folder,"*.jsonl")))
        {
            string body=File.ReadAllText(file);
            Require(!body.Contains("FAUX_")&&!body.Contains(profile)&&!body.Contains("bouton est resté"),"Confidentialité disque");
        }
    }

    static async Task Faults()
    {
        await Task.Delay(500);
        await Check("Écriture muette, erreur JS et promesse","""
          const write=Storage.prototype.setItem;
          try{
            Storage.prototype.setItem=()=>{};
            editor.value='FAUX_TEXTE_751';editor.oninput();
            if(flushDraft()||!saveFault)return false;
          }finally{Storage.prototype.setItem=write}
          Promise.reject(new TypeError('FAUX_SECRET_751'));
          setTimeout(()=>{throw Error('FAUX_CHEMIN_751')},10);
          return flushDraft()
          """);
        await Check("Presse-papiers sans réponse","""
          Object.defineProperty(navigator.clipboard,'writeText',{configurable:true,value:()=>new Promise(()=>{})});
          miniEl('mCopy').click();return true
          """);
        await Task.Delay(5800);
        var facts=main.Trace.Recent;
        Require(facts.Any(f=>f.Observed=="mismatch")&&facts.Any(f=>f.Observed=="timeout"&&f.LastStep=="clipboard"&&f.Cause=="unknown")
            &&facts.Any(f=>f.Observed=="uncaught")&&facts.Any(f=>f.Observed=="rejected"),"Incohérence, délai et erreurs JS");
        await Check("Journal","showDiagnostic();return true");
        await Task.Delay(200);
        await Check("Consultation","byId('dxRead').click();return true");
        await Photo("delai");
        await Check("Aucun témoin","return !byId('dxEvents').textContent.includes('FAUX_')");
        Require(!File.ReadAllText(Directory.GetFiles(main.Trace.Journal.Folder,"*.jsonl").First()).Contains("FAUX_"),"Log expurgé");
    }
}
