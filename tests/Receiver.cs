using MaDictee;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Collections.Concurrent;

internal sealed class Receiver : IDisposable
{
    private readonly TcpListener listener;
    private readonly string folder;
    private readonly CancellationTokenSource stop=new();
    private readonly Task loop;
    internal int Port => ((IPEndPoint)listener.LocalEndpoint).Port;
    internal volatile string Mode="";
    internal readonly ConcurrentQueue<string> Requests=new();
    internal int Unique=>Directory.GetFiles(folder,"*.received").Length;

    internal Receiver(string folder,int port=0)
    {
        this.folder=folder;
        Directory.CreateDirectory(folder);
        listener=new(IPAddress.Loopback,port);
        listener.Start();
        loop=Task.Run(Run);
    }

    private async Task Run()
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var client=await listener.AcceptTcpClientAsync(stop.Token);
                using var timer=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                timer.CancelAfter(5000);
                await Handle(client.GetStream(),timer.Token);
            }
            catch(Exception e) when (e is IOException or SocketException or OperationCanceledException or JsonException) {}
        }
    }

    // Sous-ensemble HTTP/1.1 réservé au banc, une requête bornée par connexion.
    private async Task Handle(NetworkStream stream,CancellationToken cancel)
    {
        byte[] buffer=new byte[8192];
        int n=0, split=-1;
        while (split<0 && n<buffer.Length)
        {
            int read=await stream.ReadAsync(buffer.AsMemory(n),cancel);
            if (read==0)return;
            n+=read;
            split=buffer.AsSpan(0,n).IndexOf("\r\n\r\n"u8);
        }
        if (split<0)return;
        var lines=Encoding.ASCII.GetString(buffer,0,split).Split("\r\n");
        var length=lines.FirstOrDefault(l=>l.StartsWith("Content-Length: ",StringComparison.OrdinalIgnoreCase));
        if (lines[0]!="POST /reports HTTP/1.1" || !lines.Contains($"Host: 127.0.0.1:{Port}") ||
            !lines.Any(s=>s.StartsWith("Content-Type: application/json")) ||
            length==null || !int.TryParse(length[16..],out int count) || count is <1 or >1000000)return;
        byte[] data=new byte[count];
        int got=n-split-4;
        if(got>count)return;
        Array.Copy(buffer,split+4,data,0,got);
        await stream.ReadExactlyAsync(data.AsMemory(got),cancel);
        var report=JsonSerializer.Deserialize<Report>(data,Wire.Json);
        if (report is not { Schema:1,Product.Environment:"test" or "bench",Origin:"human" or "automatic" } ||
            report.ReportId==Guid.Empty)return;
        if (report.Product.Environment=="test") Requests.Enqueue(Encoding.UTF8.GetString(data));
        string status="200 OK", body="";
        if (Mode=="refuse") status="422 Unprocessable Content";
        else
        {
            Guid id=report.ReportId;
            body=JsonSerializer.Serialize(new Receipt(id,BenchAdapter.ReceiptId(id)),Wire.Json);
            string file=Path.Join(folder,id+".received");
            if (!File.Exists(file))
            {
                File.WriteAllText(file+".tmp",body);
                File.Move(file+".tmp",file);
            }
            body=File.ReadAllText(file);
            Console.WriteLine("Banc local · "+id+" · reçus uniques "+Unique);
            if(Mode=="lose") { Mode="";return; }
            if(Mode=="stall")await Task.Delay(3200,cancel);
        }
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nConnection: close\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\n\r\n"+body),cancel);
    }

    internal static int Listen()
    {
        var folder=Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MaDictee","MD-001b","Receipts");
        using var receiver=new Receiver(folder,BenchAdapter.Port);
        Console.WriteLine($"Ma Dictée · Banc fictif sur 127.0.0.1:{receiver.Port} · Entrée pour arrêter");
        Console.ReadLine();
        return 0;
    }

    public void Dispose()
    {
        stop.Cancel();
        listener.Stop();
        loop.Wait(1500);
    }
}
