#if CLAVIER
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using MaDictee;

internal static partial class Checks
{
    static readonly Dictionary<string,string> corpus=new(){
        ["long"]=string.Concat(Enumerable.Repeat("Été à Grenoble ! ",54))+"Été à Grenoble !!",
        ["alias"]="Coucou mon GPTouille<3",["prix"]="12,50 €",["coeur"]="❤️",["emoji"]="👩🏽‍💻",
        ["selection"]="Grenoble"
    };
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nuint extra);
    // Uniquement dans les témoins identifiés. Le produit ne connaît que Ctrl+V.
    static void WitnessKey(Keyboard.Focus t,byte key,bool ctrl=false){
        if(t!=Keyboard.Current()||Keyboard.Modifiers())throw new Exception("Témoin inactif");
        if(ctrl)keybd_event(17,0,0,0);
        keybd_event(key,0,0,0);keybd_event(key,0,2,0);
        if(ctrl)keybd_event(17,0,2,0);
    }
    static string Csv=>Path.Join(Output,"resultats.csv");
    static void Row(string target,string test,string fragment,long full,bool exact,bool caret,bool clip,bool next,int undo,string feedback){
        if(!File.Exists(Csv))File.WriteAllText(Csv,"cible,cas,utf16,appels,exact,curseur,copie,suivante,annulations,arret_demande_ms,demande_complet_ms,arret_verdict_ms,verdict\n");
        var row=string.Join(",",target,test,fragment.Length,calls,exact,caret,clip,undo==0?"NA":next.ToString(),undo==0?"NA":undo.ToString(),
            sent==0?-1:sent-stopTick,full==0?-1:full-sent,verdict-stopTick,feedback);
        Console.WriteLine(row);File.AppendAllText(Csv,row+"\n");
    }
    static async Task<string> Feedback()=>JsonSerializer.Deserialize<string>(await Js("feedback?.text||''"))!;
    static async Task<string> Latest()=>JsonSerializer.Deserialize<string>(await Js("listItems(takePrefix)[0].text"))!;
    static async Task Notepad(string scene){
        var (root,h)=await Note.Launch();
        await Task.Delay(750);
        var t=Keyboard.Current()??throw new Exception("Premier plan");
        void Guard(){
            var title=new StringBuilder(256);
            Note.GetWindowText(root,title,title.Capacity);
            if(t.Root!=root||t.Field!=h||Keyboard.Current()!=t||Keyboard.Modifiers()||
               !Directory.GetFiles(Output,"MD003-*.txt").Any(f=>title.ToString().Contains(Path.GetFileNameWithoutExtension(f))))
                throw new Exception("Document du banc non confirmé");
        }
        foreach(var (name,value) in scene=="note"?corpus:new Dictionary<string,string>{{scene,""}}){
            Guard();
            words=value;
            Check(Note.Read(h)==Note.Train,"Document fictif intact");
            Note.SendMessage(h,0xb1,20,14);
            await Task.Delay(180);
            Check(Note.SendMessage(h,0xb0,0,0)==0x14000e,"Sélection de test");
            long full=0;
            sent=0;
            using var poll=new System.Windows.Forms.Timer{Interval=10};
            poll.Tick+=(_,_)=>{
                if(sent==0||Keyboard.Current()!=t)return;
                var text=Note.Read(h);
                if(scene=="note"?text==Note.Train.Replace("Annecy",value):text!=Note.Train)full=full==0?Environment.TickCount64:full;
            };
            poll.Start();
            await Take(t,name,live:scene=="chrome");
            poll.Stop();Guard();
            var archive=await Latest();
            var raw=JsonSerializer.Deserialize<string>(await Js("window.rawTest"));
            if(scene!="note")Console.WriteLine($"Synthèse · reconnu {raw} · archivé {archive}");
            var fragment=scene=="note"?value:archive;
            var expected=Note.Train.Replace("Annecy",fragment);
            var pos=14+fragment.Length;
            bool exact=Note.Read(h)==expected&&archive==fragment&&fragment.Length>0;
            bool caret=Note.SendMessage(h,0xb0,0,0)==pos*65537;
            bool clip=Clipboard.GetText()==fragment;
            string feedback=await Feedback();
            bool next=false;
            if(exact&&caret){
                Guard();WitnessKey(t,0x58);
                await Task.Delay(200);
                Guard();next=Note.Read(h)==expected.Insert(pos,"x");
            }
            int undo=0;
            while(Note.Read(h)!=Note.Train&&undo<5){
                Guard();
                if(Note.SendMessage(h,0xc7,0,0)==0)break;
                undo++;await Task.Delay(90);
            }
            if(Note.Read(h)!=Note.Train)undo=-1;
            Row("Bloc-notes",name,fragment,full,exact,caret,clip,next,undo,feedback);
            Check(exact&&caret&&clip&&next&&undo>0&&calls==1&&feedback is "Inséré" or "Collage demandé · à vérifier","Document entier et copie");
        }
    }
}
#endif
