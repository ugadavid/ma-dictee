using System.Text.Json;

internal static partial class Program
{
    static async Task Settings()
    {
        bool fits = true;
        await Check("Minuit, Studio", "setFormat('studio');setSize(20);return themeIndex===4");
        foreach (var (w,h,zoom) in new[] { (929,973,1.0), (640,660,1.0), (1200,850,1.25) })
        {
            main.ClientSize = new Size(w,h);
            main.View.ZoomFactor = zoom;
            await Task.Delay(350);
            await Check("Confort de lecture", """
                setSize(20);byId('openSettings').click();
                return byId('settings').open && byId('size').value==='20'
                """);
            await Photo("settings-"+w);
            var measures = await main.View.ExecuteScriptAsync("""
                (()=>{
                  const box=byId('settings').querySelector('.scroll'), range=byId('size');
                  const css=getComputedStyle(range), style=getComputedStyle(box);
                  const children=Array.from(box.children,e=>[e.id||e.tagName,e.offsetWidth,e.scrollWidth,e.clientWidth]);
                  box.scrollLeft=100;const dx=box.scrollLeft;box.scrollLeft=0;
                  const b=range.getBoundingClientRect();
                  return {viewport:[innerWidth,innerHeight],scale:devicePixelRatio,
                    client:box.clientWidth,scroll:box.scrollWidth,dx,children,
                    padding:[style.paddingLeft,style.paddingRight],margins:[css.marginLeft,css.marginRight],
                    left:b.left+2,right:b.right-2,y:b.top+b.height/2};
                })()
                """);
            Console.WriteLine(measures);
            using var json = JsonDocument.Parse(measures);
            double Read(string key) => json.RootElement.GetProperty(key).GetDouble();
            fits &= Read("client")==Read("scroll") && Read("dx")==0;
            var web = main.View.CoreWebView2;
            async Task Key(string key, int vk)
            {
                foreach (var type in new[] { "rawKeyDown", "keyUp" })
                    await web.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",
                        JsonSerializer.Serialize(new { type, key, code=key, windowsVirtualKeyCode=vk }));
            }
            async Task PointAt(string edge)
            {
                foreach (var type in new[] { "mousePressed", "mouseReleased" })
                    await web.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",
                        JsonSerializer.Serialize(new { type, x=Read(edge), y=Read("y"), button="left", clickCount=1 }));
            }
            async Task Value(int value) => await Check($"Taille {value}",
                $"return byId('size').value==='{value}' && byId('sizeValue').textContent==='{value} px' && getComputedStyle(editor).fontSize==='{value}px'");
            await Key("Tab",9);
            await Check("Focus clavier", """
                const el=byId('size'),b=el.getBoundingClientRect(),box=el.parentNode.getBoundingClientRect();
                return el.matches(':focus-visible') && parseFloat(getComputedStyle(el).outlineWidth)>0 &&
                    b.left-5>=box.left && b.right+5<=box.right
                """);
            await Key("End",35); await Value(38);
            await Photo("focus-"+w);
            await Key("Home",36); await Value(16);
            await PointAt("right"); await Value(38);
            await PointAt("left"); await Value(16);
            await Check("Croix", "byId('settings').querySelector('[data-close]').click();return !byId('settings').open");
        }
        await Check("Exemple long", """
            byId('openSettings').click();byId('longSample').click();
            return !byId('settings').open && editor.value.includes('Grenoble · 18') && editor.scrollHeight>editor.clientHeight
            """);
        if (!fits) throw new Exception("Défilement horizontal du panneau");
    }
}
