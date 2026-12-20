using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using MaDictee;

internal static partial class Program
{
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint order,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Rectangle rect);
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point pt);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint h,int kind);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint x,uint y,int data,nuint extra);
    // Uniquement sur le profil jetable du banc. Le produit ne produit aucun clic.
    static async Task TestClick(nint root,Point pt){
        var old=Cursor.Position;
        Require(GetAncestor(WindowFromPoint(pt),2)==root,"Fenêtre du banc au point de clic");
        Cursor.Position=pt;
        await Task.Delay(60);
        if(Cursor.Position!=pt||GetAncestor(WindowFromPoint(pt),2)!=root)throw new Exception("Abandon du clic de test");
        mouse_event(2,0,0,0,0);
        mouse_event(4,0,0,0,0);
        await Task.Delay(120);
        if(Cursor.Position==pt)Cursor.Position=old;
    }
    static async Task ActivateFixture(nint root){
        if(Note.SetForegroundWindow(root))return;
        SetWindowPos(root,-1,0,0,0,0,3);
        try{
            await Task.Delay(350);
            if(!GetWindowRect(root,out var r))throw new Exception("Fenêtre absente");
            await TestClick(root,new((r.X+r.Width)/2,r.Y+23));
        }finally{SetWindowPos(root,-2,0,0,0,0,3);}
    }
    const string Arrival="Le train pour Grenoble part demain.";
    static async Task TestDirect(string phase){
        bool web=phase is "web" or "liveweb",live=phase is "direct" or "liveweb";
        await Task.Delay(350);
        if(phase=="again003"){
            await Check("Relance sans réinjection","return !externalMode&&!voiceTake&&directKey.value==='off'&&listItems(takePrefix).length===9&&listItems(takePrefix).every(r=>r.text==='Grenoble')");
            Require(opened==0&&!main.CursorTarget.Enabled,"Micro et envoi au repos");
            return;
        }
        Sound("grenoble");
        await Check("Repos interne","setFormat('studio');return !externalMode&&!voiceTake");
        await Photo("03-studio");
        if(phase=="guard"){
            main.ClientSize=new Size(540,630);
            await Photo("03-etroit");
            main.ClientSize=new Size(929,973);
        }
        if(live){await SelectChrome();await ChromeReady();await Task.Delay(550);}
        await Check("Bascule","setFormat('slim');toggleSetting('mode','switch');detach();return !!pip");
        await Task.Delay(500);
        await Photo("03-interne",true);
        await Check("Presse-papiers fictif", """
            window.clip03=new DataTransfer();
            clip03.setData('text/plain','Avant');
            clip03.setData('text/html','<b>Avant</b>');
            window.writes03=0;
            for(const view of [window,pip])Object.defineProperty(view.navigator,'clipboard',{value:{writeText:async t=>{
              writes03++;clip03.setData('text/plain',t);
            }}});
            return clip03.getData('text/plain')==='Avant'
            """);
        if(phase=="guard"){
            for(int i=0;i<6;i++)await Check("Thème "+i,"setTheme("+i+",false);return destChip.offsetWidth>50&&destChip.scrollWidth<=destChip.offsetWidth+1&&mMic.offsetWidth>=44&&pip.innerWidth===375&&pip.innerHeight===76");
            await main.View.ExecuteScriptAsync("setTheme(4,false)");
        }
        await ClickPanel("destChip");
        await Until("!!pip.document.querySelector('.engineOptions')");
        await ClickPanel("pip.document.querySelector('.engineOptions button')");
        await Until("externalMode");
        await Task.Delay(300);
        nint h=0,root=0;
        if(phase=="code"){
            main.WindowState=FormWindowState.Minimized;
            await IsolatedCode();return;
        }
        if(phase=="edges003"){
            main.WindowState=FormWindowState.Minimized;
            await WitnessCases();return;
        }
        var browser=main.CursorTarget.Browser;
        async Task<JsonElement> Web(string action,string id="")=>await browser.Exchange(new{op="test",action,id,path=Path.Join(Output,"03-formulaire.png")},4500);
        if(web){
            browser.TestPage=true;
            Require(await browser.Open(),"Chrome dédié");
            using var proc=Process.GetProcessById(browser.Pid);
            root=proc.MainWindowHandle;
            Require(root!=0,"Fenêtre du profil jetable");
            await ActivateFixture(root);
            await Task.Delay(350);
            Console.WriteLine(await Web("focus","trip"));
        }else{
            (root,h)=await Note.Launch();
            // Laisser finir l’ouverture du nouvel onglet avant la sélection de test.
            await Task.Delay(1100);
            Require(Note.GetForegroundWindow()==root&&Note.Focus(root)==h&&Note.Read(h)==Note.Train,"Document jetable toujours actif");
            Note.SendMessage(h,0xb1,18,14);
        }
        Console.WriteLine("Cible avant réduction "+NativeField.Current(browser.Pid)?.Kind);
        main.WindowState=FormWindowState.Minimized;
        await Task.Delay(450);
        Console.WriteLine("Cible "+NativeField.Current(browser.Pid)?.Kind);
        await Photo("03-cible",true);
        uint clip=GetClipboardSequenceNumber();
        async Task Describe(){
            Console.WriteLine(await main.View.ExecuteScriptAsync("[voiceTake?.state,feedback?.text,fieldName,voiceTake?.lost,listItems(takePrefix).map(r=>r.text)]"));
            var facts=main.Trace.Recent.Where(f=>f.Action=="take").TakeLast(22);
            Console.WriteLine(string.Join(" ",facts.Select(f=>f.Step+"/"+f.Observed+"="+f.DurationMs)));
        }
        async Task Take(string phrase,Func<Task>? change=null,bool tour=false,bool key=false){
            var target=NativeField.Current(browser.Pid);
            Require(target!=null&&target.Root==root&&(web?target.Kind=="web":target.Field==h),"Avant clic · cible du banc");
            finalWords=phrase;
            async Task Click(){
                if(key)Note.SendMessage(main.Handle,0x312,303,0);
                else if(!web&&tour)await TestClick(main.Panel.Handle,main.Panel.PointToScreen(new Point(61,38)));
                else await ClickPanel("mMic");
            }
            var timer=Stopwatch.StartNew();
            await Click();
            try{await Until("voiceTake?.state==='listening'",5500);}catch{await Describe();await Photo("03-depart",true);throw;}
            Console.WriteLine("Écoute "+timer.ElapsedMilliseconds);
            if(tour){
                await Check("Destination figée","window.key03=voiceTake.op.id;destination('internal');return externalMode&&destChip.disabled");
                if(live){
                    await Until("voiceTake?.preview?.length>0||!voiceTake",6500);
                    Console.WriteLine("Aperçu "+timer.ElapsedMilliseconds);
                }
                for(int i=0;i<2;i++){
                    await ClickPanel("miniEl('unfold')");
                    await Until("format==='mini'&&pip.innerHeight===352");
                    if(i==0)await Photo("03-mini",true);
                    await ClickPanel("miniEl('shrink')");
                    await Until("format==='slim'&&pip.innerHeight===76");
                }
                await Check("Même prise","return voiceTake?.op.id===key03&&recording&&!editor.value");
                Require(web?(await Web("read")).GetProperty("trip").GetString()==Note.Train:Note.Read(h)==Note.Train,"Aucune hypothèse dans la cible");
                if(live)Require(CompanionWindow.IsIconic(main.Companion.Handle)&&main.WindowState==FormWindowState.Minimized,"Deux fenêtres réduites");
            }
            if(change!=null)await change();
            if(tour)await Check("Copie concurrente simulée","clip03.setData('text/plain','Après');return !writes03");
            if(key)await Task.Delay(350);
            timer.Restart();
            await Click();
            await Until("!voiceTake",22000);
            Console.WriteLine("Fin "+timer.ElapsedMilliseconds);
            await Describe();
        }
        await Take("Grenoble",tour:true);
        await Photo("03-succes",true);
        if(web){
            var page=await Web("read");
            Console.WriteLine(page);
            Require(page.GetProperty("trip").GetString()==Arrival&&page.GetProperty("caret").GetInt32()==22,"Trajet et curseur");
            if(!live){
                await Web("focus","first");await Task.Delay(250);
                await Take("Brest",async()=>{await Web("focus","second");});
                await Check("Autre champ","return feedback.text.includes('changée')");await Dismiss();
                await Take("Nice",async()=>{Require((await Web("tab")).TryGetProperty("trip",out _),"Aller-retour confirmé");});
                await Check("Autre onglet","return feedback.text.includes('changée')");await Dismiss();
                await Web("focus","first");await Task.Delay(220);
                await Take("Paris");
                await Web("focus","rich");await Task.Delay(220);
                await Take("Grenoble");
                page=await Web("photo");
                Console.WriteLine(page);
                Require(page.GetProperty("first").GetString()=="Paris"&&page.GetProperty("second").GetString()=="Annecy"&&
                    page.GetProperty("rich").GetString()=="<b>Étape</b> à Grenoble demain."&&page.GetProperty("unchanged").GetBoolean()&&
                    page.GetProperty("submits").GetString()=="0"&&page.GetProperty("trip").GetString()==Arrival,"Tous les champs et zéro soumission");
                await Web("focus","second");await Task.Delay(250);
                await Take("12,50 €");
                Require((await Web("read")).GetProperty("second").GetString()=="Annecy 12,50 €","Prix web");
                await Take("Stop efface mot");
                Require((await Web("read")).GetProperty("second").GetString()=="Annecy","Préfixe web");
                await Take("12,50 €");
                await Web("focus","first");await Task.Delay(160);
                await Take("Stop efface mot");
                page=await Web("read");
                Require(page.GetProperty("first").GetString()=="Paris"&&page.GetProperty("second").GetString()=="Annecy 12,50 €","Correction refusée après changement de champ");
                await Check("Refus explicite","return feedback.text.includes('identifiable')");
                foreach(var field in new[]{"secret","fixed"}){
                    await Web("focus",field);await Task.Delay(200);
                    int before=opened;
                    await ClickPanel("mMic");
                    await Until("!!pip.document.querySelector('.engineOptions')");
                    Require(opened==before,"Champ refusé avant écoute");
                    await Photo("03-refus",true);
                    await Dismiss();
                }
            }
        }else{
            Console.WriteLine(Note.Read(h));
            Require(Note.Read(h)==Arrival&&Note.SendMessage(h,0xb0,0,0)==0x160016&&Note.Focus(root)==h&&Note.GetForegroundWindow()==root,"Document, curseur et focus");
            if(GetWindowRect(h,out var box)){
                using var bmp=new Bitmap(Math.Min(680,box.Width-box.X),Math.Min(110,box.Height-box.Y));
                using(var g=Graphics.FromImage(bmp)){
                    var dc=g.GetHdc();try{PrintWindow(h,dc,3);}finally{g.ReleaseHdc(dc);}
                }
                bmp.Save(Path.Join(Output,"03-document.png"));
            }
            await Check("Insertion vérifiée","return feedback.text.includes('remplacée')&&listItems(takePrefix).length===1&&!editor.value");
            Note.SendMessage(h,0xc7,0,0);
            Require(Note.Read(h)==Note.Train,"Annulation native");
            if(live){
                await main.View.ExecuteScriptAsync("selectEngine('whisper')");
                await Until("engineName==='whisper'");
                Note.SendMessage(h,0xb1,Note.Train.Length,Note.Train.Length);
                await Task.Delay(400);
                await Take("");
                Require(Note.Read(h)==Note.Train+" Les montagnes de Grenoble sont couvertes de neige.","Whisper dans Bloc-notes");
                Note.SendMessage(h,0xc7,0,0);
            }else{
                Note.SendMessage(h,0xb1,Note.Train.Length,Note.Train.Length);
                await Task.Delay(200);
                await Take("12,50 €");
                Require(Note.Read(h)==Note.Train+" 12,50 €","Prix");
                await Take("Stop, efface le dernier mot");
                Require(Note.Read(h)==Note.Train,"Prix effacé seul");
                await Take("12,50 €");
                Note.SendMessage(h,0xc2,1,"x");
                await Task.Delay(250);
                await Take("Stop efface mot");
                Require(Note.Read(h)==Note.Train+" 12,50 €x","Édition manuelle protégée");
                Note.SendMessage(h,0xc7,0,0);
                if(Note.Read(h)==Note.Train+" 12,50 €")Note.SendMessage(h,0xc7,0,0);
                Require(Note.Read(h)==Note.Train,"Annulations natives");
                Note.SendMessage(h,0xb1,Note.Train.Length,Note.Train.Length);
                await Task.Delay(200);
                await Take("Départ\nArrivée");
                Require(Note.Read(h)==Note.Train+" Départ\nArrivée","Plusieurs lignes");
                await Check("Relecture des lignes","return feedback.text.includes('Inséré')");
                Note.SendMessage(h,0xc7,0,0);
                await Task.Delay(150);
                await Take("Grenoble",async()=>{Note.SendMessage(h,0xb1,2,2);await Task.Delay(250);});
                await Photo("03-reprise",true);
                Require(Note.Read(h)==Note.Train,"Déplacement");
                await Dismiss();
                await Check("Maintenir","toggleSetting('mode','hold');return mode==='hold'");
                finalWords="Essai";
                async Task Press(bool down)=>await main.Panel.View.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",
                    JsonSerializer.Serialize(new{type=down?"mousePressed":"mouseReleased",x=60,y=38,button="left",buttons=down?1:0,clickCount=1}));
                await Press(true);
                await Until("voiceTake?.state==='listening'");
                await Check("Capture de pointeur","setFormat('mini');return recording&&format==='slim'");
                await Press(false);
                await Until("!voiceTake");
                Require(Note.Read(h)=="Le Essai train pour Lyon part demain.","Relâchement");
                Note.SendMessage(h,0xc7,0,0);
                Note.SendMessage(h,0xb1,2,2);
                await Task.Delay(180);
                await Check("Bascule","toggleSetting('mode','switch');return mode==='switch'");
                using(var second=new Form{Text="Témoin MD-003",StartPosition=FormStartPosition.Manual,Location=new Point(80,100)}){
                    var control=new TextBox{Text="Deuxième fenêtre",Dock=DockStyle.Fill};
                    second.Controls.Add(control);
                    await Take("Témoin",async()=>{
                        second.Show();await ActivateFixture(second.Handle);control.Focus();await Task.Delay(200);
                        Require(Note.GetForegroundWindow()==second.Handle,"Changement réel de fenêtre");
                    });
                    Require(Note.Read(h)==Note.Train&&control.Text=="Deuxième fenêtre","Les deux documents restent intacts");
                    await Check("Récupération","return feedback.text.includes('changée')&&listItems(takePrefix)[0].text==='Témoin'");
                    await Dismiss();second.Close();
                }
                Require(Note.GetForegroundWindow()==root,"Retour du banc après fermeture du témoin");
                await Task.Delay(200);
                await Check("Raccourci","directKey.value='F9';directKey.onchange();return true");
                await Until("directKey.value==='F9'&&directKey.nextSibling.textContent.includes('actif')");
                await Take("Essai",key:true);
                Require(Note.Read(h)=="Le Essai train pour Lyon part demain.","Milieu");
                Note.SendMessage(h,0xc7,0,0);
            }
        }
        await Check("Texte et HTML témoins","return !writes03&&clip03.getData('text/plain')==='Après'&&clip03.getData('text/html')==='<b>Avant</b>'");
        Require(GetClipboardSequenceNumber()==clip,"Numéro du presse-papiers Windows inchangé");
        await Check("Retour","destChip.click();return true");
        await Until("!externalMode");
        if(phase=="guard"){
            await Task.Delay(250);
            Require(Note.Read(h)==Note.Train,"Témoin intact avant prise interne");
            await Take("Seulement dans Ma Dictée");
            await Check("Repli interne","return editor.value==='Seulement dans Ma Dictée'");
            Require(Note.Read(h)==Note.Train,"Témoin intact après prise interne");
        }
    }
    static async Task IsolatedCode(){
        var folder=Directory.CreateDirectory(Path.Join(Output,Guid.NewGuid().ToString())).FullName;
        var file=Path.Join(folder,"Exemple-MD003.txt");
        File.WriteAllText(file,"");
        var psi=new ProcessStartInfo(Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Microsoft VS Code","Code.exe")){UseShellExecute=false};
        foreach(var arg in new[]{"--user-data-dir",folder,"--extensions-dir",Path.Join(folder,"extensions"),"--disable-extensions","--disable-telemetry","--skip-welcome","--new-window",file})psi.ArgumentList.Add(arg);
        using var proc=Process.Start(psi)!;
        for(int i=0;i<80&&proc.MainWindowHandle==0;i++){await Task.Delay(150);proc.Refresh();}
        var root=proc.MainWindowHandle;
        Require(root!=0&&Note.Class(root)=="Chrome_WidgetWin_1","Fenêtre Code isolée");
        try{
            await Task.Delay(2400);
            await ActivateFixture(root);
            await Task.Delay(450);
            Require(Note.GetForegroundWindow()==root&&NativeField.Current(0)==null,"Code non compatible");
            await ClickPanel("mMic");
            await Until("!!pip.document.querySelector('.engineOptions')");
            Require(opened==0&&File.ReadAllText(file)=="","Aucune capture ou écriture");
        }finally{proc.CloseMainWindow();}
    }
    static async Task Dismiss(){
        await Check("Fermer","const d=pip.document.querySelector('.recoverVoice');d.querySelector('button:last-child').click();return !d.open");
        await Task.Delay(180);
    }
}
