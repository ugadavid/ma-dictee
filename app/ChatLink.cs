using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace MaDictee;

// Chrome lance une seconde copie de l'exécutable en relais stdio. Le serveur
// n'accepte qu'une copie du même fichier, dans la même session utilisateur.
internal sealed class ChatLink:IDisposable
{
    internal const string Origin="chrome-extension://lmkghllhebagjhcbpgekpipeodagkpof/";
    static readonly string Name="MaDictee.Chat.032."+Convert.ToHexString(
        System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(Environment.ProcessPath!)))[..24];
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out int pid);
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out int pid);
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(SafeProcessHandle process,int kind,out Info info,int size,out int count);
    [StructLayout(LayoutKind.Sequential)] struct Info{public nint a,b,c,d,pid,parent;}
    static bool Peer(int pid){
        using var process=Process.GetProcessById(pid);
        using var self=Process.GetCurrentProcess();
        return pid!=Environment.ProcessId&&self.SessionId==process.SessionId&&
            string.Equals(process.MainModule?.FileName,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase);
    }
    static int ChromeParent(){
        using var self=Process.GetCurrentProcess();
        int parent(Process p)=>NtQueryInformationProcess(p.SafeHandle,0,out var info,Marshal.SizeOf<Info>(),out _)==0?(int)info.parent:0;
        using var first=Process.GetProcessById(parent(self));
        using var browser=Process.GetProcessById(first.ProcessName.Equals("cmd",StringComparison.OrdinalIgnoreCase)?parent(first):first.Id);
        string? path=browser.MainModule?.FileName;
        return new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.LocalApplicationData}
            .Any(dir=>string.Equals(path,Path.Join(Environment.GetFolderPath(dir),"Google","Chrome","Application","chrome.exe"),
                StringComparison.OrdinalIgnoreCase))?browser.Id:0;
    }
    internal static int Relay(string[] args){
        if(args is not ([Origin] or [Origin,"--parent-window=0"]))return 2;
        try{
            if(!Console.IsInputRedirected||!Console.IsOutputRedirected)return 2;
            int pid=ChromeParent();
            if(pid<=0)return 2;
            try{return Forward(pid).GetAwaiter().GetResult();}
            finally{ChatHost.AfterRelay();}
        }catch{return 2;}
    }
    internal static async Task<int> Forward(int browserPid){
        using var client=new NamedPipeClientStream(".",Name,PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        await client.ConnectAsync(1600);
        if(!GetNamedPipeServerProcessId(client.SafePipeHandle,out int pid)||!Peer(pid))return 2;
        await client.WriteAsync(BitConverter.GetBytes(browserPid));
        using var stdin=Console.OpenStandardInput();
        using var stdout=Console.OpenStandardOutput();
        // L'EOF dans un sens ferme la liaison, y compris à l'arrêt du worker.
        var a=Task.Run(()=>stdin.CopyToAsync(client));
        var b=client.CopyToAsync(stdout);
        await await Task.WhenAny(a,b);
        return 0;
    }

    sealed class Session(NamedPipeServerStream stream){
        readonly string token=Guid.NewGuid().ToString("N");
        int seq;
        readonly SemaphoreSlim mutex=new(1,1);
        internal async Task<JsonElement> Request(string op,Guid id,string? fragment,long? since=null){
            using var timeout=new CancellationTokenSource(2200);
            var ct=timeout.Token;
            await mutex.WaitAsync(ct);
            try{
                long until=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+1200;
                var body=JsonSerializer.SerializeToUtf8Bytes(new{op,id,session=token,seq=++seq,until,fragment,since},Wire.Json);
                await stream.WriteAsync(BitConverter.GetBytes(body.Length),ct);
                await stream.WriteAsync(body,ct);
                var header=new byte[4];
                await stream.ReadExactlyAsync(header,ct);
                int size=BinaryPrimitives.ReadInt32LittleEndian(header);
                if(size is <=0 or >512)throw new InvalidDataException();
                var bytes=new byte[size];
                await stream.ReadExactlyAsync(bytes,ct);
                var r=JsonSerializer.Deserialize<JsonElement>(bytes);
                if(r.GetProperty("session").GetString()!=token||r.GetProperty("seq").GetInt32()!=seq)
                    throw new InvalidDataException();
                string? state=r.GetProperty("state").GetString();
                bool valid=op switch{
                    "hello"=>state=="hello","forget"=>state=="idle",
                    "apply"=>state is "verified" or "mismatch" or "unknown" or "lost" or "refused",
                    "aim"=>state is "armed" or "click" or "lost",
                    _=>state is "ready" or "click" or "other" or "lost"
                };
                if(!valid||r.EnumerateObject().Count()!=(state=="armed"?6:3))throw new InvalidDataException();
                if(state=="armed"){
                    _=r.GetProperty("selected").GetBoolean();
                    foreach(var key in new[]{"left","right"})
                        if(r.GetProperty(key).GetString() is not ("" or " " or "x" or "(" or "." or ";" or "«"))
                            throw new InvalidDataException();
                }
                return r;
            }finally{mutex.Release();}
        }
    }

    readonly CancellationTokenSource stop=new();
    NamedPipeServerStream? listener;
    Session? session;
    TaskCompletionSource? ended;
    internal int Pid{get;private set;}
    internal event Action? Disconnected,Connected;
    internal async Task Listen(){
        while(!stop.IsCancellationRequested){
            try{
                using var pipe=listener=new NamedPipeServerStream(Name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly|PipeOptions.FirstPipeInstance);
                await pipe.WaitForConnectionAsync(stop.Token);
                if(!GetNamedPipeClientProcessId(pipe.SafePipeHandle,out int client)||!Peer(client))continue;
                var request=new byte[4];
                await pipe.ReadExactlyAsync(request).AsTask().WaitAsync(TimeSpan.FromSeconds(2));
                int browser=BitConverter.ToInt32(request);
                using var chrome=Process.GetProcessById(browser);
                if(!chrome.ProcessName.Equals("chrome",StringComparison.OrdinalIgnoreCase))continue;
                var active=new Session(pipe);
                await active.Request("hello",Guid.Empty,null);
                session=active;
                Pid=browser;
                ended=new(TaskCreationOptions.RunContinuationsAsynchronously);
                Connected?.Invoke();
                while(!stop.IsCancellationRequested&&!ended.Task.IsCompleted&&!chrome.HasExited){
                    await Task.WhenAny(ended.Task,Task.Delay(2000,stop.Token));
                    if(!ended.Task.IsCompleted&&!stop.IsCancellationRequested)await active.Request("ping",Guid.Empty,null);
                }
            }catch(Exception e) when(e is not OutOfMemoryException){ }
            finally{
                listener=null;
                if(session!=null){session=null;Pid=0;Disconnected?.Invoke();}
            }
            if(!stop.IsCancellationRequested)await Task.Delay(250);
        }
    }
    async Task<JsonElement> Ask(string op,Guid id,string? text=null,long? since=null){
        var s=session??throw new IOException();
        try{
            var answer=await s.Request(op,id,text,since);
            if(session!=s)throw new IOException();
            return answer;
        }catch{if(s==session)ended?.TrySetResult();throw;}
    }
    internal async Task<string> Probe(Guid id){
        try{return (await Ask(id==Guid.Empty?"probe":"check",id)).GetProperty("state").GetString()!;}
        catch(Exception e) when(e is not OutOfMemoryException){return "lost";}
    }
    internal async Task<NativeField.Slice?> Aim(Guid id,long since){
        var r=await Ask("aim",id,since:since);
        if(r.GetProperty("state").GetString()!="armed")return null;
        return new(0,r.GetProperty("selected").GetBoolean()?1:0,0,r.GetProperty("left").GetString()!,"",r.GetProperty("right").GetString()!);
    }
    internal async Task<string> Apply(Guid id,string fragment)=>(await Ask("apply",id,fragment)).GetProperty("state").GetString()!;
    internal async Task Forget(Guid id){
        try{await Ask("forget",id);}
        catch(Exception e) when(e is not OutOfMemoryException){ /* La session est déjà invalidée. */ }
    }
    public void Dispose(){
        stop.Cancel();
        ended?.TrySetResult();
        listener?.Dispose();
    }
}
