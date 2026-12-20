using System.Diagnostics;
using System.Runtime.InteropServices;
using MaDictee;

internal static partial class Program
{
    // Autre processus, deux fenêtres au même titre, aucun raccourci de clavier.
    sealed class Witness:TextBox
    {
        internal const string Before="Grenoble. Le train pour Lyon part demain.";
        internal const string After="Grenoble. Le train pour Grenoble part demain.";
        internal const int Command=0x8007;
        int scenario;
        bool unreadable;
        internal Form? Other;
        internal Witness(){
            Multiline=true;Text=Before;Dock=DockStyle.Fill;
            Font=new Font("Segoe UI",15);
            Select(24,4);
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==Command){
                scenario=(int)m.WParam;
                unreadable=false;
                if(scenario==10){Other!.Activate();return;}
                if(scenario==11){Select(5,2);return;}
                if(scenario==12){AppendText(" Maj");return;}
                if(scenario==13){FindForm()!.Close();return;}
                Text=Before;
                Select(24,4);
                return;
            }
            if(m.Msg==0xc4&&unreadable){m.Result=0;return;}
            if(m.Msg==0xc2){
                if(scenario==1){m.Result=1;return;}
                if(scenario==2){
                    nint original=m.LParam;
                    m.LParam=Marshal.StringToHGlobalUni("Chambéry");
                    try{base.WndProc(ref m);}
                    finally{Marshal.FreeHGlobal(m.LParam);m.LParam=original;}
                    return;
                }
                if(scenario==3)unreadable=true;
                if(scenario==4)Thread.Sleep(400);
            }
            base.WndProc(ref m);
        }
    }
    static int RunWitness(){
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        using Form a=new(){Text="Trajet fictif",Width=680,Height=240};
        using Form b=new(){Text=a.Text,Width=680,Height=240};
        a.Controls.Add(new Witness{Other=b});
        b.Controls.Add(new Witness{Other=a});
        a.Shown+=(_,_)=>{b.Show();a.Activate();Console.WriteLine($"{a.Handle} {a.Controls[0].Handle} {b.Handle} {b.Controls[0].Handle}");};
        Application.Run(a);
        return 0;
    }
    static async Task WitnessCases(){
        var info=new ProcessStartInfo(Environment.ProcessPath!,"--witness"){UseShellExecute=false,RedirectStandardOutput=true};
        using var proc=Process.Start(info)!;
        var line=await proc.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(6));
        var ids=Array.ConvertAll(line!.Split(' '),x=>(nint)long.Parse(x));
        nint a=ids[0],h=ids[1],b=ids[2],other=ids[3];
        void Mode(int n)=>Note.SendMessage(h,Witness.Command,n,0);
        try{
            await ActivateFixture(a);
            await Task.Delay(350);
            finalWords="Grenoble";
            wait=280;
            await Check("Brouillon distinct","editor.value='Cahier';editor.oninput();flushDraft();window.u3=undoPoint;return true");
            async Task Start(){
                await Task.Delay(240);
                Require(Note.GetForegroundWindow()==a&&Note.Focus(a)==h&&Note.Read(h)==Witness.Before,"Identité du banc");
                var t=NativeField.Current(0);
                Console.WriteLine(Note.Class(h)+" "+t?.Kind);
                if(t!=null)Console.WriteLine("Départ "+NativeField.Read(t).Start);
                await ClickPanel("mMic");
                await Task.Delay(150);
                Console.WriteLine(await main.View.ExecuteScriptAsync("[voiceTake?.state,feedback?.text,fieldName]"));
                await Until("voiceTake?.state==='listening'",3200);
            }
            async Task Stop(){
                await ClickPanel("mMic");
                await Until("voiceTake?.state==='processing'",2100);
            }
            foreach(int n in new[]{1,2,3,4,10,11,12,0,13}){
                Mode(n<10?n:0);
                if(n==0)await main.View.ExecuteScriptAsync("window.realStore=storeRow;storeRow=()=>{throw new Error()}");
                await Start();
                if(n==10){
                    Mode(10);await Task.Delay(180);
                    Require(Note.GetForegroundWindow()==b,"Seconde fenêtre");
                    Note.SendMessage(other,Witness.Command,10,0);
                    await Task.Delay(180);
                    Require(Note.GetForegroundWindow()==a,"Retour");
                }
                await Stop();
                if(n>10)Mode(n);
                await Until("!voiceTake");
                await Task.Delay(470);
                var facts=main.Trace.Recent.Where(f=>f.Action=="take").ToArray();
                var current=facts.Where(f=>f.Operation==facts.Last().Operation);
                Console.WriteLine(n+" "+string.Join(" ",current.Select(f=>f.Step+"/"+f.Observed+"="+f.DurationMs)));
                var issue=n switch{1 or 2=>"incorrecte",3 or 4=>"vérifier",0=>"panne",_=>"changée"};
                Console.WriteLine(await main.View.ExecuteScriptAsync("feedback?.text"));
                await Check("État "+n,"return feedback.issue&&feedback.text.includes('"+issue+"')&&editor.value==='Cahier'&&u3===undoPoint&&pip.document.querySelector('.recoverVoice').open");
                if(n!=13){
                    string expected=n switch{2=>Witness.After.Replace("pour Grenoble","pour Chambéry"),3 or 4=>Witness.After,12=>Witness.Before+" Maj",_=>Witness.Before};
                    Require(Note.Read(h)==expected&&Note.Read(other)==Witness.Before,"Deux documents entiers");
                }
                if(n==1||n==0)await Photo(n==1?"03-ecart":"03-secours",true);
                if(n==0)await main.View.ExecuteScriptAsync("storeRow=realStore");
                await Dismiss();
            }
            await Check("Presse-papiers au repos","return writes03===0&&clip03.getData('text/plain')==='Avant'&&clip03.getData('text/html')==='<b>Avant</b>'");
            await Check("Aucun doublon","return listItems(takePrefix).length===9&&!unsavedTake");
        }finally{
            if(!proc.HasExited)Mode(13);
        }
    }
}
