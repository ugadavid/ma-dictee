#if CLAVIER
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using MaDictee;

internal static partial class Checks
{
    // Page jetable et télémétrie de test uniquement. Aucun accès au Chrome personnel.
    sealed record State(string id,int version,string text,int start,int end,int pastes,bool focus);
    sealed class Site : IDisposable
    {
        readonly HttpListener server=new();
        readonly string url;
        readonly string tag="MD035-"+Guid.NewGuid().ToString("N");
        readonly Process browser;
        internal readonly Dictionary<string,State> pages=[];
        internal int version;
        string config="{}";
        internal Site(bool rich){
            using var socket=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);
            socket.Start();
            int port=((IPEndPoint)socket.LocalEndpoint).Port;
            socket.Stop();
            url=$"http://127.0.0.1:{port}/{tag}/";
            server.Prefixes.Add(url);
            server.Start();
            _=Serve(rich);
            var exe=StudioBrowser();
            var info=new ProcessStartInfo(exe){UseShellExecute=false};
            foreach(var arg in new[]{"--user-data-dir="+Path.Join(Output,"Navigateur"),"--no-first-run",
                "--no-default-browser-check","--force-renderer-accessibility","--new-window",url+"a",url+"b"})
                info.ArgumentList.Add(arg);
            browser=Process.Start(info)!;
        }
        static string StudioBrowser()=>new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,
          Environment.SpecialFolder.LocalApplicationData}.Select(f=>Path.Join(Environment.GetFolderPath(f),
          "Google","Chrome","Application","chrome.exe")).First(File.Exists);
        async Task Serve(bool rich){
            try{
                while(server.IsListening){
                    var ctx=await server.GetContextAsync();
                    using var response=ctx.Response;
                    var req=ctx.Request;
                    if(req.HttpMethod=="GET"&&req.Url?.Segments[^1] is "a" or "b"){
                        response.ContentType="text/html; charset=utf-8";
                        var html=Page.Replace("TAG",tag).Replace("RICH",rich?"true":"false");
                        response.OutputStream.Write(Encoding.UTF8.GetBytes(html));
                    }else if(req.HttpMethod=="POST"&&req.Url?.Segments[^1]=="state"&&req.ContentLength64 is >0 and <30000){
                        using var reader=new StreamReader(req.InputStream,Encoding.UTF8);
                        var state=JsonSerializer.Deserialize<State>(await reader.ReadToEndAsync())!;
                        if(state.id is "a" or "b")pages[state.id]=state;
                        response.ContentType="application/json";
                        response.OutputStream.Write(Encoding.UTF8.GetBytes(config));
                    }else response.StatusCode=404;
                }
            }catch(Exception) when(!server.IsListening){}
        }
        internal async Task WaitFor(Func<bool> done,int ms=6500){
            var timer=Stopwatch.StartNew();
            while(!done()&&timer.ElapsedMilliseconds<ms)await Task.Delay(20);
            if(!done())throw new TimeoutException("Page fictive");
        }
        internal async Task Reset(string id,string initial="",bool select=false,bool ignore=false,bool locked=false){
            config=JsonSerializer.Serialize(new{id,version=++version,initial,select,ignore,locked});
            await WaitFor(()=>pages[id].version==version&&pages[id].focus);
            await Task.Delay(180);
        }
        internal Keyboard.Focus Guard(){
            var t=Keyboard.Current()??throw new Exception("Premier plan absent");
            var title=new StringBuilder(160);
            Note.GetWindowText(t.Root,title,title.Capacity);
            if(t.Pid!=browser.Id||browser.HasExited||!title.ToString().Contains(tag)||Keyboard.Modifiers())
                throw new Exception("Chrome de test non confirmé");
            return t;
        }
        public void Dispose(){
            if(!browser.HasExited)browser.CloseMainWindow();
            browser.Dispose();server.Close();
        }
        const string Page="""
        <!doctype html><meta charset="utf-8"><title>TAG</title>
        <style>body{margin:8%;font:24px Segoe UI}textarea,div{display:block;width:90%;height:380px;white-space:pre-wrap;border:1px solid grey;padding:10px;font:18px Segoe UI}</style>
        <h1>Ma Dictée · brouillon fictif</h1>
        <script>
        const id=location.pathname.slice(-1),rich=RICH;
        const el=document.createElement(rich?'div':'textarea');
        if(rich){el.contentEditable='plaintext-only';el.setAttribute('role','textbox')}
        document.body.append(el);
        let version=0,pastes=0,ignore=false;
        el.onpaste=e=>{pastes++;if(ignore)e.preventDefault()};
        const send=async()=>{
          const s=getSelection(),text=rich?el.textContent:el.value;
          const state={id,version,text,pastes,focus:document.hasFocus()&&document.activeElement===el,
            start:rich?s.anchorOffset:el.selectionStart,end:rich?s.focusOffset:el.selectionEnd};
          const res=await fetch('state',{method:'POST',body:JSON.stringify(state)});
          const c=await res.json();
          if(c.id===id&&c.version!==version){
            version=c.version;ignore=c.ignore;pastes=0;el.focus();
            if(rich){
              el.textContent=c.initial;
              if(c.select)s.setBaseAndExtent(el.firstChild,20,el.firstChild,14);
              else s.collapse(el,el.childNodes.length);
            }else{
              el.readOnly=c.locked;el.value=c.initial;
              if(c.select)el.setSelectionRange(14,20,'backward');
            }
          }
          setTimeout(send,20);
        };
        el.focus();window.addEventListener('focus',()=>el.focus());send();
        </script>
        """;
    }

    static async Task BrowserCases(string scene){
        using var site=new Site(scene=="rich");
        await site.WaitFor(()=>site.pages.Count==2&&site.pages.Values.Count(v=>v.focus)==1,14000);
        string id=site.pages.Values.Single(v=>v.focus).id;
        string other=id=="a"?"b":"a";
        State Now()=>site.pages[id];
        await site.Reset(id);
        var t=site.Guard();
        if(scene=="fault"){
            await site.Reset(id,locked:true);
            Clipboard.SetText("Témoin");
            var stamp=GetClipboardSequenceNumber();
            site.Guard();
            await Click();
            await Wait("!!pip.document.querySelector('dialog[open]')");
            Check(stamp==GetClipboardSequenceNumber()&&Now().pastes==0&&await Js("!voiceTake&&externalMode&&feedback?.text==='Lecture seule'")=="true","Lecture seule refusée sans copie");
            await Js("pip.document.querySelector('dialog[open] button').click()");
            await Task.Delay(350);
            foreach(var test in new[]{"tab","conflict","ignored","storage","double"}){
                await site.Reset(id,ignore:test=="ignored");
                t=site.Guard();
                words="Les sapins brillent dans la neige.";
                Clipboard.SetText("Témoin");
                if(test=="conflict")main.CursorTarget.Copied=()=>Clipboard.SetText("Copie plus récente");
                if(test=="storage")await Js("window.backupStore=storeRow;storeRow=()=>{throw new Error()}");
                var total=int.Parse(await Js("listItems(takePrefix).length"));
                async Task Switch(){
                    WitnessKey(site.Guard(),9,true);
                    await site.WaitFor(()=>site.pages[other].focus);
                    WitnessKey(site.Guard(),9,true);
                    await site.WaitFor(()=>Now().focus);
                }
                await Take(t,test,change:test=="tab"?Switch:null);
                main.CursorTarget.Copied=null;
                if(test=="storage")await Js("storeRow=backupStore");
                await Task.Delay(250);
                var seen=Now();
                var result=await Feedback();
                var passed=test is "ignored" or "double";
                var clip=test=="conflict"?"Copie plus récente":passed?words:"Témoin";
                string hint=test switch{"ignored"=>"Résultat différent","double"=>"Inséré","storage"=>"Secours",
                    "tab"=>"Cible changée",_=>"Presse-papiers modifié"};
                Check(result.Contains(hint)&&seen.text==(test=="double"?words:"")&&
                    seen.pastes==calls&&calls==(passed?1:0)&&site.pages[other] is {text:"",pastes:0}&&Clipboard.GetText()==clip,
                    test+" · résultat, deux onglets et copie");
                if(test!="double"){
                    Check(await Js("pip.document.querySelector('dialog[open]').textContent.includes('Copier la prise')")=="true","Récupération");
                    await Js("pip.document.querySelector('dialog[open] button:last-child').click()");
                    await Task.Delay(400);
                }
                Check(await Latest()==words&&int.Parse(await Js("listItems(takePrefix).length"))==total+1,"Une seule archive complète");
            }
            return;
        }

        string paragraph="La marmotte a traversé la prairie ce matin. Elle a pris le chemin de Grenoble, puis elle a disparu derrière un sapin. Je crois qu’elle cherchait des pains au chocolat.";
        for(int i=1;i<=3;i++){
            await site.Reset(id);
            await Paste("paragraphe"+i,paragraph,"",false);
            await Paste("suite"+i,"La montagne est calme.",paragraph,true);
        }
        foreach(var (name,phrase) in corpus){
            await site.Reset(id,Note.Train,true);
            await Paste(name,phrase,Note.Train,true);
        }
        if(scene=="browser"){
            await Click("destChip.firstChild");
            await Wait("!externalMode");
            Check(await Js("editor.value==='Bonjour Grenoble.'")=="true","Retour au document interne intact");
        }

        async Task Paste(string name,string phrase,string initial,bool undoTest){
            var before=Now();
            words=phrase;
            bool select=initial==Note.Train;
            string fragment=initial==""||select?phrase:" "+phrase;
            var expected=select?initial.Replace("Annecy",phrase):initial+fragment;
            int pos=select?14+phrase.Length:expected.Length;
            t=site.Guard();
            Check(before.focus&&before.text==initial,"Brouillon fictif");
            long full=0;sent=0;
            using var poll=new System.Windows.Forms.Timer{Interval=10};
            poll.Tick+=(_,_)=>{if(full==0&&sent>0&&Now().text==expected)full=Environment.TickCount64;};
            poll.Start();
            await Take(t,name,name=="paragraphe1");
            poll.Stop();
            var done=Now();
            var result=await Feedback();
            bool exact=done.text==expected&&done.pastes==before.pastes+1&&await Latest()==words;
            bool caret=done.start==pos&&done.end==pos;
            bool clip=Clipboard.GetText()==fragment;
            bool next=false;int undo=0;
            if(undoTest&&exact&&caret){
                WitnessKey(site.Guard(),0x58);
                await Task.Delay(250);
                next=Now().text==expected.Insert(pos,"x");
                while(Now().text!=initial&&undo<3){
                    WitnessKey(site.Guard(),0x5a,true);
                    undo++;await Task.Delay(220);
                }
                if(Now().text!=initial)undo=-1;
            }
            Row(scene,name,fragment,full,exact,caret,clip,next,undo,result);
            Check(exact&&caret&&clip&&calls==1&&site.pages[other] is {text:"",pastes:0}&&
              result is "Inséré" or "Collage demandé · à vérifier"&&(!undoTest||next&&undo>0),"Collage exact et unique");
        }
    }
}
#endif
