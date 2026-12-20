using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Channels;

namespace MaDictee;

// Un port stable pour la permission du site. Une clé à usage unique par lancement.
internal sealed class ChromeLink(int port,Action<JsonElement> receive,Action disconnected) : IDisposable
{
    internal const int Port=48928;
    readonly string origin="http://127.0.0.1:"+port;
    readonly string key="md."+Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
    readonly Channel<byte[]> output=Channel.CreateBounded<byte[]>(16);
    WebApplication? server;
    int paired,closed;
    internal string Address=>origin+"/#"+key;

    internal async Task Listen()
    {
        var builder=WebApplication.CreateSlimBuilder(new WebApplicationOptions{ContentRootPath=AppContext.BaseDirectory,Args=[]});
        builder.Configuration.Sources.Clear();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k=>{
            k.AddServerHeader=false;
            k.Listen(IPAddress.Loopback,port);
            k.Limits.MaxRequestBodySize=0;
            k.Limits.MaxConcurrentConnections=12;
            k.Limits.MaxRequestHeadersTotalSize=8192;
            k.Limits.RequestHeadersTimeout=TimeSpan.FromSeconds(5);
        });
        var app=server=builder.Build();
        app.UseWebSockets();
        app.Run(Handle);
        await app.StartAsync();
    }

    async Task Handle(HttpContext c)
    {
        var r=c.Request;
        var response=c.Response;
        if(r.Method!="GET"||r.Host.Value!="127.0.0.1:"+port||r.QueryString.HasValue||
            r.Headers.Origin.Count>0 && r.Headers.Origin.ToString()!=origin||
            Volatile.Read(ref closed)!=0){response.StatusCode=403;return;}
        string path=r.Path.Value??"";
        if(path is "/" or "/speech.js"){
            response.Headers.CacheControl="no-store";
            response.Headers["Referrer-Policy"]="no-referrer";
            response.Headers["X-Content-Type-Options"]="nosniff";
            response.Headers.ContentSecurityPolicy="default-src 'none'; script-src 'self'; style-src 'unsafe-inline'; connect-src ws://127.0.0.1:"+port+"; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            response.ContentType=path=="/"?"text/html; charset=utf-8":"text/javascript; charset=utf-8";
            using var resource=typeof(ChromeLink).Assembly.GetManifestResourceStream("MaDictee.companion."+(path=="/"?"html":"js"))!;
            await resource.CopyToAsync(response.Body,c.RequestAborted);
            return;
        }
        if(path!="/speech"||!c.WebSockets.IsWebSocketRequest||r.Headers.Origin.ToString()!=origin||
            r.Headers.SecWebSocketProtocol.ToString()!=key||Interlocked.CompareExchange(ref paired,1,0)!=0){
            response.StatusCode=403;
            return;
        }
        try
        {
            using var ws=await c.WebSockets.AcceptWebSocketAsync(key);
            using var cancel=CancellationTokenSource.CreateLinkedTokenSource(c.RequestAborted);
            var writer=Write(ws,cancel);
            try
            {
                var buffer=new byte[49152];
                var stamp=Environment.TickCount64;
                int count=0;
                while(ws.State==WebSocketState.Open&&!cancel.IsCancellationRequested)
                {
                    int length=0;
                    ValueWebSocketReceiveResult part;
                    do{
                        if(length==buffer.Length)return;
                        part=await ws.ReceiveAsync(buffer.AsMemory(length),cancel.Token);
                        if(part.MessageType!=WebSocketMessageType.Text)return;
                        length+=part.Count;
                    }while(!part.EndOfMessage);
                    if(Environment.TickCount64-stamp>=1000){count=0;stamp=Environment.TickCount64;}
                    if(++count>80)return;
                    using var data=JsonDocument.Parse(buffer.AsMemory(0,length),new(){MaxDepth=4});
                    if(data.RootElement.ValueKind!=JsonValueKind.Array)return;
                    receive(data.RootElement.Clone());
                }
            }
            finally{cancel.Cancel();await writer;}
        }
        catch(Exception e) when(e is WebSocketException or IOException or OperationCanceledException or JsonException){}
        finally{disconnected();}
    }

    async Task Write(WebSocket ws,CancellationTokenSource cancel)
    {
        try
        {
            await foreach(var data in output.Reader.ReadAllAsync(cancel.Token))
                await ws.SendAsync(data.AsMemory(),WebSocketMessageType.Text,true,cancel.Token);
            // Laisser ReceiveAsync recevoir l'accusé de fermeture. Annuler sa lecture
            // immédiatement ici réinitialiserait TCP avant la livraison de « bye ».
            await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,null,cancel.Token);
            cancel.CancelAfter(1200);
        }
        catch(Exception e) when(e is WebSocketException or IOException or OperationCanceledException){cancel.Cancel();}
    }

    internal bool Send(params object[] command)=>output.Writer.TryWrite(JsonSerializer.SerializeToUtf8Bytes(command));

    public void Dispose()
    {
        if(Interlocked.Exchange(ref closed,1)!=0)return;
        Send("bye");
        output.Writer.TryComplete();
        if(server!=null)_=Shutdown(server);
    }

    static async Task Shutdown(WebApplication app)
    {
        using var limit=new CancellationTokenSource(1500);
        try{await app.StopAsync(limit.Token);}
        catch(OperationCanceledException){}
        finally{await app.DisposeAsync();}
    }
}
