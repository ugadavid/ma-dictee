using System.Net;
using System.Text;
using System.Text.Json;

namespace MaDictee;

internal record Receipt(Guid ReportId, string ReceiptId);
internal record Delivery(Guid Id,string Origin,string State,string? Receipt);

// Aucun URI fourni par la page, aucun proxy ni redirection, aucune identité Windows.
internal sealed class BenchAdapter(int port) : IDisposable
{
    internal const int Port = 48731;
    internal static string ReceiptId(Guid id) => "LOCAL-"+id.ToString("N");
    private readonly HttpClient client = new(new HttpClientHandler
    {
        UseProxy=false, AllowAutoRedirect=false, UseCookies=false, UseDefaultCredentials=false
    }) { Timeout=TimeSpan.FromSeconds(2), MaxResponseContentBufferSize=4096 };

    internal async Task<string?> Send(Guid id,string payload,CancellationToken cancel)
    {
        try
        {
            using var data=new StringContent(payload,Encoding.UTF8,"application/json");
            using var response=await client.PostAsync($"http://127.0.0.1:{port}/reports",data,cancel);
            if ((int)response.StatusCode is >=400 and <500 and not (408 or 429)) return "refused";
            if (response.StatusCode!=HttpStatusCode.OK) return null;
            var receipt=JsonSerializer.Deserialize<Receipt>(await response.Content.ReadAsStringAsync(cancel),Wire.Json);
            return receipt?.ReportId==id && receipt.ReceiptId==ReceiptId(id) ? receipt.ReceiptId : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        { return null; }
    }

    public void Dispose()=>client.Dispose();
}

internal sealed class LocalTransport : IDisposable
{
    private record Entry(Guid Id,string Origin,string Payload,DateTimeOffset Created,
        int Attempts,DateTimeOffset Next,string? Result=null);
    private readonly string folder, file;
    private readonly BenchAdapter adapter;
    private readonly CancellationTokenSource stop = new();
    private readonly Task worker;
    private readonly TimeProvider clock;
    internal volatile Delivery[] Items=[];
    internal volatile string Warning="";
    private readonly SemaphoreSlim mutex=new(1,1);
    private static bool Received(Entry e)=>e.Result==BenchAdapter.ReceiptId(e.Id);

    internal LocalTransport(string profile,string environment,int port,TimeProvider? clock=null)
    {
        if (environment is not ("bench" or "test") || port is <1 or >65535) throw new ArgumentException();
        this.clock=clock??TimeProvider.System;
        folder=Path.Join(profile,"Queue",environment,"loopback-"+port);
        file=Path.Join(folder,"queue.json");
        adapter=new(port);
        worker=Task.Run(Run);
    }

    // Écrire tout l'état par remplacement atomique, y compris le compteur avant le POST.
    private bool Update(Func<List<Entry>,bool> change)
    {
        mutex.Wait();
        try
        {
            Directory.CreateDirectory(folder);
            using var gate=new FileStream(file+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
            if (File.Exists(file) && new FileInfo(file).Length>4*1024*1024) throw new IOException();
            var list=File.Exists(file)?JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(file),Wire.Json)??throw new JsonException():[];
            if (list.Count>24 || list.Any(e=>e==null || e.Id==Guid.Empty || e.Payload==null ||
                e.Origin is not ("human" or "automatic") || e.Attempts is <0 or >4)) throw new JsonException();
            var now=clock.GetUtcNow();
            bool expired=list.RemoveAll(e=>now-e.Created>=TimeSpan.FromDays(2))>0;
            if (expired) Warning="Éléments expirés après 48 h. Vérifie les réceptions.";
            if (change(list) || expired)
            {
                foreach(var old in list.Where(Received).OrderByDescending(e=>e.Created).Skip(8).ToList()) list.Remove(old);
                byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(list,Wire.Json);
                if (bytes.Length>4*1024*1024) { Warning="File pleine. Copie ton signalement."; return false; }
                using (var stream=File.Create(file+".tmp"))
                {
                    stream.Write(bytes);
                    stream.Flush(true);
                }
                File.Move(file+".tmp",file,true);
            }
            Items=list.OrderByDescending(e=>e.Created).Select(e=>new Delivery(e.Id,e.Origin,
                Received(e)?"Reçu par le banc de test":e.Result=="refused"?"À vérifier · refus définitif":
                e.Attempts>=4?"À vérifier · essais épuisés":"En attente",Received(e)?e.Result:null)).ToArray();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Warning="File inaccessible ou occupée. Vérifie les envois.";
            return false;
        }
        finally { mutex.Release(); }
    }

    internal Task<bool> Enqueue(Report report,string? exact=null)=>Task.Run(()=>
    {
        bool accepted=false;
        return Update(list=>
        {
            if (list.Any(e=>e.Id==report.ReportId)) { accepted=true;return false; }
            if (list.Count(e=>!Received(e))>=16)
            {
                Warning="File pleine. Copie ton signalement.";
                return false;
            }
            var now=clock.GetUtcNow();
            list.Add(new(report.ReportId,report.Origin,exact??JsonSerializer.Serialize(report,Wire.Json),now,0,now));
            Warning="";
            return accepted=true;
        }) && accepted;
    });

    internal Task Change(Guid id,bool remove)=>Task.Run(()=>Update(list=>
    {
        int i=list.FindIndex(e=>e.Id==id&&!Received(e));
        if (i<0) return false;
        if (remove) list.RemoveAt(i);
        else list[i]=list[i] with { Attempts=0,Next=clock.GetUtcNow(),Result=null };
        Warning="";
        return true;
    }));

    private async Task Run()
    {
        while (!stop.IsCancellationRequested)
        {
            Entry? selected=null;
            bool ok=Update(list=>
            {
                var now=clock.GetUtcNow();
                int i=list.FindIndex(e=>e.Result==null && e.Attempts<4 && e.Next<=now);
                if(i<0)return false;
                var e=list[i];
                selected=list[i]=e with { Attempts=e.Attempts+1,Next=now.AddSeconds(3*Math.Pow(3,e.Attempts)) };
                return true;
            });
            if (ok && selected!=null)
            {
                var result=await adapter.Send(selected.Id,selected.Payload,stop.Token);
                if (result!=null) Update(list=>
                {
                    int i=list.FindIndex(e=>e.Id==selected.Id&&!Received(e));
                    if(i<0)return false;
                    list[i]=selected with { Result=result,Payload=result=="refused"?selected.Payload:"" };
                    return true;
                });
            }
            else await Task.Delay(350);
        }
    }

    public void Dispose()
    {
        stop.Cancel();
        worker.Wait(1000);
        adapter.Dispose();
    }
}
