using MaDictee;
using System.Text.Json;

internal static partial class Program
{
    static async Task DiagnosticUI(string phase)
    {
        await Task.Delay(600);
        if (phase=="degraded")
        {
            await Check("Secours et prise sans journal disque","""
                beginTake();takeStart-=2000;endTake();
                if(!editor.value||pendingDraft||!listItems(draftPrefix).length)return false;
                const clipboard=navigator.clipboard;window.sent='';
                Object.defineProperty(clipboard,'writeText',{configurable:true,value:async text=>{sent=text}});
                miniEl('mCopy').click();return sent===editor.value && !byId('dxBadge').hidden
                """);
            await Check("Accès dégradé","byId('dxBadge').click();return true");
            await Photo("degrade");
            await Check("Mode dégradé","byId('dxRead').click();return byId('dxWarning').textContent.includes('dégradé')");
            await Task.Delay(250);
            await Check("Copie du diagnostic","byId('dxCopy').click();return sent.includes('draft')&&!sent.includes(editor.value)");
            return;
        }
        await Check("Journal et sélection","""
            setFormat('studio');editor.focus();editor.setSelectionRange(2,7,'backward');
            byId('openLog').click();byId('journal').querySelector('.dxEntry').click();return true
            """);
        await Photo("hors-banc");
        await Check("Hors banc","""
            const ok=byId('diagnostic').open && byId('dxChannel').textContent==='My Tickets non connecté';
            byId('dxReport').click();return ok
            """);
        await Task.Delay(200);
        await Check("Sans erreur, sans dépôt","""
            const r=JSON.parse(byId('dxPreview').textContent);
            byId('dxBack').click();byId('diagnostic').close();byId('journal').close();
            return r.facts.some(f=>f.observed==='interactive')&&!r.facts.some(f=>f.level==='error')&&byId('dxSend').hidden
            """);
        await Task.Delay(250);
        await Check("Sélection intacte, détachement","""
            if(editor.selectionStart!==2||editor.selectionEnd!==7||editor.selectionDirection!=='backward')return false;
            setFormat('mini');detach();mEditor.focus();mEditor.setSelectionRange(3,8);return !!pip
            """);
        await Task.Delay(400);
        foreach (bool slim in new[]{false,true})
        {
            if(slim) await Check("Capsule","setFormat('slim');return !!pip");
            main.WindowState=FormWindowState.Minimized;
            await Task.Delay(450);
            await Photo(slim?"capsule":"flottant",true);
            var web=main.Panel.View.CoreWebView2;
            if (slim)
            {
                foreach (var type in new[] {"mousePressed","mouseReleased"})
                    await web.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",
                        JsonSerializer.Serialize(new{type,x=18,y=38,button="left",clickCount=1}));
            }
            else foreach (var type in new[] {"rawKeyDown","keyUp"})
                await web.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",
                    JsonSerializer.Serialize(new{type,key="d",code="KeyD",windowsVirtualKeyCode=68,modifiers=2}));
            await Task.Delay(700);
            await Check("Depuis le flottant","return byId('diagnostic').open && document.activeElement===byId('dxReport')");
            await Photo(slim?"depuis-capsule":"depuis-mini");
            await Check("Retour","byId('dxClose').click();return true");
            await Task.Delay(450);
            if(!main.Panel.Visible || main.WindowState!=FormWindowState.Minimized)throw new Exception("Retour natif");
            await Check("Retour flottant intact","return !!pip && mEditor.selectionStart===3 && mEditor.selectionEnd===8");
        }
        await Check("Studio","setFormat('studio');return !pip");
        await Task.Delay(300);
        foreach (var (w,h,zoom) in new[]{(929,973,1.0),(640,660,1.0),(1200,850,1.25)})
        {
            main.ClientSize=new Size(w,h);
            main.View.ZoomFactor=zoom;
            await Task.Delay(250);
            await Check("Ctrl+D","editor.focus();editor.dispatchEvent(new KeyboardEvent('keydown',{key:'d',ctrlKey:true,bubbles:true}));return true");
            await Task.Delay(200);
            await Check("Préparer","byId('dxReport').click();return byId('diagnostic').open");
            await Task.Delay(200);
            for (int i=0;i<6;i++)
            {
                await Check($"Thème {i} à {w}","setTheme("+i+");"+"""
                    const box=byId('dxBody'); box.scrollTop=1000;
                    return !byId('dxForm').hidden && box.scrollWidth===box.clientWidth &&
                      (box.scrollHeight===box.clientHeight||box.scrollTop>0) && !byId('dxCopy').hidden
                    """);
                if (w==929) await Photo("diagnostic-"+i);
            }
            await Check("Minuit","setTheme(4);byId('dxBody').scrollTop=0;return true");
            await Photo("form-"+w);
            await Check("Annuler","byId('diagnostic').close();return true");
            await Task.Delay(250);
            await Check("Focus","return document.activeElement===editor");
        }
    }
}
