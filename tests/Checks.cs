using MaDictee;
using System.Text.Json;
using System.Diagnostics;

internal static partial class Program
{
    static void Require(bool ok,string label,bool print=true)
    {
        if(!ok)throw new Exception(label);
        if(print) Console.WriteLine("OK "+label);
    }

    static async Task Until(Func<bool> done,int ms=8000)
    {
        var timer=Stopwatch.StartNew();
        while(!done())
        {
            if(timer.ElapsedMilliseconds>ms)throw new TimeoutException();
            await Task.Delay(50);
        }
    }

    sealed class Clock : TimeProvider
    {
        private long ticks;
        private readonly DateTimeOffset start=DateTimeOffset.UtcNow;
        public override long TimestampFrequency=>TimeSpan.TicksPerSecond;
        public override long GetTimestamp()=>ticks;
        public override DateTimeOffset GetUtcNow()=>start+TimeSpan.FromTicks(ticks);
        internal void Advance(double seconds)=>ticks+=TimeSpan.FromSeconds(seconds).Ticks;
    }

    static void CheckUnicode()
    {
        string[] elements=["C","o","u","c","o","u"," ","e\u0301","é","🐺","❤️","👩🏽‍💻","’","1","2",",","5","0","\u00a0","€"];
        string text=string.Concat(elements);
        foreach(int width in new[]{1,2,3,4,5,7,20}){
            var actual=Keyboard.Batches(text,width);
            var expected=elements.Chunk(width).Select(group=>Keyboard.Prepare(string.Concat(group))!).ToArray();
            Require(actual.Length==expected.Length&&actual.Zip(expected).All(pair=>
                pair.First.Length%2==0&&pair.First.SequenceEqual(pair.Second)),"Graphèmes et paires Unicode, largeur "+width);
        }
        Require(new[]{"","\ud800","\udc00","\udc00\ud800","a\n","b\t","c\r","d\u2028","e\u2029",new string('x',4097)}
            .All(value=>Keyboard.Prepare(value)==null),"Aucun lot invalide ou caractère de commande");
    }

    static async Task<int> Checks()
    {
        CheckUnicode();
        string profile=Path.Combine(Output,Guid.NewGuid().ToString(),"FAUX_CHEMIN_751");
        string folder=Path.Join(profile,"Logs");
        var clock=new Clock();
        Report frozen;
        using(var d=new Diagnostics(folder,"test",clock))
        {
            Require(d.Freeze("studio").Facts.Length==0,"Sans historique");
            var old=d.Start("open");
            d.Record(old,"finish","restored");
            clock.Advance(0.001);
            var included=d.Start("copy");
            d.Record(included,"finish","accepted");
            clock.Advance(120);
            frozen=d.Freeze("studio");
            clock.Advance(301);
            d.Record(d.Start("format"),"finish","rendered");
            Require(frozen.Facts.Length==2&&frozen.Facts.All(f=>f.Operation==included),"120,001 s exclu, 120 s inclus, +301 s figé");
            var manual=frozen with {Expected="",Actual="Volontaire"};
            Require(Studio.Matches(frozen,JsonSerializer.Serialize(manual,Wire.Json)) &&
                !Studio.Matches(frozen,JsonSerializer.Serialize(manual with {Reason="FAUX_"},Wire.Json)),"Charge altérée refusée");
            Require(!d.Accept(["trace",Guid.NewGuid().ToString(),"studio","copy","request","requested","Error","0","FAUX_"]),"Cadre interdit");
            var slow=d.Start("save");clock.Advance(2.5);d.Record(slow,"finish","verified");
            Require(d.Recent.Last().Level=="slow","Lenteur");
            d.Start("erase");
        }
        var log=Directory.GetFiles(folder,"*.jsonl").Single();
        File.AppendAllText(log,"{\"cassé\"");
        using(var d=new Diagnostics(folder,"test",clock))
        {
            d.Start("startup");
            await Until(()=>d.Journal.Interrupted);
            Require(d.Journal.Gap && d.Journal.Previous.Contains("erase"),"Fin coupée réparée et opération non terminée");
            d.Shutdown();
        }
        Require(File.ReadAllLines(log).All(s=>JsonDocument.Parse(s)!=null),"JSONL relu");
        string shared=Path.Join(profile,"Shared");
        var limits=new Limits(7,3000,15000);
        using(var a=new Diagnostics(shared,"test",clock,limits))
        using(var b=new Diagnostics(shared,"test",clock,limits))
        {
            await Task.WhenAll(new[]{a,b}.Select(d=>Task.Run(()=>
            {
                for(int i=0;i<30;i++)d.Record(d.Start("open"),"finish","restored");
                d.Shutdown();
            })));
        }
        var files=new DirectoryInfo(shared).GetFiles("*.jsonl");
        Require(files.Length>1 && files.All(f=>f.Length<=3000) && files.Sum(f=>f.Length)<=15000 &&
            files.SelectMany(f=>File.ReadLines(f.FullName)).All(line=>JsonDocument.Parse(line)!=null),"Rotation, volume et concurrence");
        clock.Advance(86400);
        using(var d=new Diagnostics(shared,"test",clock,limits)) {d.Shutdown();}
        Require(Directory.GetFiles(shared,"*.jsonl").Select(Path.GetFileName).Select(x=>x![..11]).Distinct().Count()==2,"Rotation quotidienne");
        clock.Advance(86400*8);
        using(var d=new Diagnostics(shared,"test",clock,limits)) {d.Shutdown();}
        Require(Directory.GetFiles(shared,"*.jsonl").Length==1,"Purge par âge");
        await Bench(profile,frozen);
        return 0;
    }

    static async Task Bench(string profile,Report report)
    {
        string folder=Path.Join(profile,"Receiver");
        int port;
        using(var offline=new Receiver(folder))port=offline.Port;
        using(var queue=new LocalTransport(profile,"test",port))
        {
            Require(await queue.Enqueue(report),"En attente durable");
            await Task.Delay(850);
            Require(queue.Items.Single().State=="En attente","Récepteur coupé");
        }
        using var receiver=new Receiver(folder,port);
        receiver.Mode="lose";
        using(var queue=new LocalTransport(profile,"test",port))
        {
            await Until(()=>queue.Items.FirstOrDefault()?.Receipt!=null,13000);
            Require(receiver.Unique==1 && receiver.Requests.Count==2 && receiver.Requests.Distinct().Count()==1,"Reprise et accusé perdu, un seul reçu");
            using var d=new Diagnostics(Path.Join(profile,"Auto"),"test");
            d.Signal=r=>_=queue.Enqueue(r);
            for (int i=0;i<10;i++)
            {
                d.Record(d.Start("copy"),"finish","failed");
                d.Record(d.Start("erase"),"finish","kept_copy_available");
            }
            d.Native(d.Start("runtime"),new IOException("FAUX_SECRET_751"),true);
            await Until(()=>receiver.Unique==3);
            Require(d.Recent.Last(f=>f.Action=="copy").Group?.Occurrences==10&&
                receiver.Requests.Count==4 && !string.Concat(receiver.Requests).Contains("FAUX_"),"Dix erreurs, un groupe et une critique, aucun refus protecteur signalé");
            receiver.Mode="refuse";
            var refused=report with {ReportId=Guid.NewGuid()};
            await queue.Enqueue(refused);
            await Until(()=>queue.Items.Any(x=>x.State.Contains("refus")));
            await Task.Delay(750);
            Require(receiver.Requests.Count==5,"Refus définitif sans récursion");
            receiver.Mode="";
            await queue.Change(refused.ReportId,false);
            await Until(()=>receiver.Unique==4);
        }
        var clock=new Clock();
        using var queue2=new LocalTransport(profile,"test",port,clock);
        receiver.Mode="refuse";
        var burst=await Task.WhenAll(Enumerable.Range(0,17).Select(_=>queue2.Enqueue(report with {ReportId=Guid.NewGuid()})));
        Require(burst.Count(ok=>ok)==16,"Saturation à 16");
        clock.Advance(48*3600+1);
        await Until(()=>queue2.Items.Length==0);
        Console.WriteLine("OK expiration");
    }
}
