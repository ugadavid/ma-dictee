#if CLAVIER
using System.Diagnostics;
using System.Text.Json;
using MaDictee;

internal static partial class Checks
{
    static async Task Help(string scene)
    {
        if(scene=="seed"){
            await Js("setTheme(2);selectEngine('whisper');destination('external')");
            await Wait("themeIndex===2&&engineName==='whisper'&&externalMode");
            await Js("localStorage.setItem('test.marmotte','flocon')");
            return;
        }
        if(scene=="upgrade"){
            await Wait("themeIndex===2&&engineName==='whisper'&&externalMode");
            Check(await Js("localStorage.getItem('test.marmotte')==='flocon'&&!voiceTake&&directKey.value==='off'")=="true",
                "Témoin, thème, moteur et destination conservés");
            return;
        }
        Console.WriteLine(await Js("mdEdition"));
        string version=main.Trace.Product.Version;
        var assembly=typeof(Studio).Assembly;
        Check(FileVersionInfo.GetVersionInfo(assembly.Location).ProductName=="Ma Dictée "+version,
            "Produit et diagnostic cohérents");
        var stamp=GetClipboardSequenceNumber();
        await Js("""
            setFormat('studio');
            window.testKey=(key,ctrlKey=false,doc=document)=>doc.activeElement.dispatchEvent(
              new KeyboardEvent('keydown',{key,ctrlKey,bubbles:true,cancelable:true}));
            window.tab=()=>document.querySelector('#help [aria-selected=true]')?.id;
            window.fits=()=>[byId('help'),...document.querySelectorAll('#help .scroll,#help [role=tab],#help [role=tablist]')]
                .every(b=>b.scrollWidth<=b.clientWidth+1);
            """);
        await Wait("document.querySelector('.brand img').naturalWidth===96");
        await Shot("studio",false);
        await Js("editor.focus();editor.value='Été ? 1234';editor.setSelectionRange(1,4,'backward')");
        Check(await Js("['?','1','2','3','4'].every(k=>testKey(k))&&!byId('help').open")=="true","Saisie libre");
        await Js("testKey('F1')");
        await Wait("byId('help').open&&tab()==='introTab'");
        foreach(var (digit,id) in new[]{(1,"intro"),(2,"keys"),(3,"version"),(4,"tools")}){
            await Js($"testKey('{digit}')");
            await Wait($"tab()==='{id}Tab'&&document.activeElement.id===tab()&&fits()");
            await Shot(id,false);
        }
        Check(await Js("byId('version').textContent.includes("+JsonSerializer.Serialize(version)+")&&mdEdition.numeric==="+
            JsonSerializer.Serialize(assembly.GetName().Version!.ToString()))=="true","Version exacte");
        await Js("document.querySelectorAll('#tools details:not([hidden])').forEach(d=>d.open=true)");
        await Wait("[...document.querySelectorAll('#tools details[open]')].every(d=>d.querySelector('pre')?.textContent.length>400)");
        await Js("testKey('ArrowRight');testKey('ArrowRight')");
        await Wait("tab()==='keysTab'&&byId('sessionKey').textContent==='Désactivé'");
        await Js("testKey('Escape')");
        await Wait("!byId('help').open&&document.activeElement===editor&&editor.selectionStart===1&&editor.selectionEnd===4&&editor.selectionDirection==='backward'");
        Console.WriteLine("OK focus et sélection");
        Check(await Js("editor.value='';byId('openHelp').focus();!testKey('?')&&tab()==='introTab'&&!testKey('d',true)")=="true","Présentation et diagnostic");
        await Wait("byId('diagnostic').open");
        Check(await Js("byId('dxMeta').textContent.includes(mdEdition.label)&&byId('dxTarget').textContent.includes('non connecté')")=="true","Ctrl+D et My Tickets");
        // Le booléen open change avant l’événement close qui rend la main au pont natif.
        await Js("byId('diagnostic').addEventListener('close',()=>window.dxReturned=true,{once:true});byId('dxClose').click()");
        await Wait("window.dxReturned===true&&byId('help').open");
        await Js("document.querySelector('#help footer button').click()");
        await Wait("!byId('help').open&&document.activeElement===byId('openHelp')");
        await Js("destination('external')");
        await Wait("externalMode");
        foreach(string key in new[]{"F8","F9","F10"}){
            await Js($"host(['shortcut','{key}'])");
            await Wait($"directKey.value==='{key}'");
            await Js("byId('shortcuts').click()");
            await Wait($"tab()==='keysTab'&&byId('sessionKey').textContent==='Ctrl + Alt + {key}'");
            await Js("byId('help').close()");
            await Task.Delay(100);
        }
        await Js("destination('internal')");
        await Wait("!externalMode");
        main.ClientSize=new Size(540,600);
        await Js("byId('openHelp').click()");
        for(int i=0;i<6;i++){
            await Js($"setTheme({i},false)");
            for(int j=1;j<=4;j++){
                await Js($"testKey('{j}')");
                await Wait("fits()");
            }
            await Js("testKey('1')");
            await Shot("theme"+i,false);
        }
        main.View.ZoomFactor=1.5;
        await Task.Delay(350);
        await Wait("fits()");
        await Shot("zoom",false);
        main.View.ZoomFactor=1;
        await Js("testKey('Escape')");
        await Task.Delay(200);
        await Js("setFormat('mini');detach()");
        await Wait("!!pip");
        await Task.Delay(400);
        await Js("mEditor.focus();testKey('F1',false,pip.document)");
        await Wait("byId('help').open");
        await Task.Delay(350);
        Check(!main.Panel.Visible,"Aide depuis le Mini");
        await Js("testKey('Escape')");
        await Wait("pip.document.activeElement===mEditor");
        await Task.Delay(350);
        Check(main.Panel.Visible&&stamp==GetClipboardSequenceNumber()&&!main.Trace.Recent.Any(f=>f.Action=="take")
            &&!Directory.Exists(Path.Join(Output,"Chrome")),"Retour au Mini sans prise, copie ni lancement Chrome");
    }
}
#endif
